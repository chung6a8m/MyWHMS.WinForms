using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace MyWHMS.WinForms.Integration;

internal sealed class NativeTransport : IDisposable
{
    internal const string LoginPath = "Account/Login";
    internal const string ExcelType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string WordType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    private const int MaximumResponseBytes = 32 * 1024 * 1024;
    private const int MaximumJsonBytes = 4 * 1024 * 1024;
    private readonly CookieContainer cookies = new();
    private readonly HttpClient client;

    internal NativeTransport(Uri? server)
    {
        if (server is null || (server.Scheme != Uri.UriSchemeHttps && !(server.Scheme == Uri.UriSchemeHttp && server.IsLoopback)))
            throw new BackendException(BackendFailure.Configuration);

        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            CookieContainer = cookies,
            UseCookies = true,
            UseDefaultCredentials = false,
            UseProxy = !server.IsLoopback,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        };
        client = new HttpClient(handler)
        {
            BaseAddress = new Uri(server.AbsoluteUri.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(20),
            MaxResponseContentBufferSize = MaximumResponseBytes
        };
    }

    internal async Task BeginLoginAsync(CancellationToken token)
    {
        using var response = await SendAsync(LoginPath, null, null, "text/html", token).ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.OK || MediaType(response) != "text/html")
            throw Failure(response);
        _ = CsrfToken(LoginPath);
    }

    internal async Task<T> JsonAsync<T>(string path, string? account, object? body, Func<T, bool> valid,
        CancellationToken token, Func<T, bool>? requiresCsrfCookie = null, Action? onDispatch = null)
        where T : class
    {
        using var response = await SendAsync(path, account, body, "application/json", token, onDispatch).ConfigureAwait(false);
        if (MediaType(response) != "application/json")
            throw Failure(response);
        using var json = await ReadJsonAsync(response).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        CheckError(response, json.RootElement);
        try
        {
            var result = json.RootElement.Deserialize<T>();
            if (result != null && valid(result))
            {
                if (requiresCsrfCookie?.Invoke(result) == true) RequireRefreshedToken(response);
                token.ThrowIfCancellationRequested();
                return result;
            }
        }
        catch (JsonException)
        {
            // JsonException can carry response data. Keep only the protocol result.
        }
        throw new BackendException(BackendFailure.Protocol, response.StatusCode);
    }

    internal async Task<BackendFile> FileAsync(string path, string account, object? body, bool excel, CancellationToken token)
    {
        using var response = await SendAsync(path, account, body, excel ? ExcelType : null, token).ConfigureAwait(false);
        string? type = MediaType(response);
        if (type == "application/json")
        {
            using var json = await ReadJsonAsync(response).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            CheckError(response, json.RootElement);
            throw new BackendException(BackendFailure.Protocol, response.StatusCode);
        }
        if (response.StatusCode != HttpStatusCode.OK)
            throw Failure(response);

        var disposition = response.Content.Headers.ContentDisposition;
        var name = (disposition?.FileNameStar ?? disposition?.FileName)?.Trim('"');
        bool validType = excel ? type == ExcelType : type is "application/pdf" or "image/png" or "image/jpeg" or WordType or ExcelType;
        if (!validType || !string.Equals(disposition?.DispositionType, "attachment", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(name) || name!.Length > 255 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            name is "." or ".." || name.EndsWith(".", StringComparison.Ordinal) || name.EndsWith(" ", StringComparison.Ordinal))
            throw new BackendException(BackendFailure.Protocol, response.StatusCode);

        var bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
        if (bytes.Length == 0 || (!excel && bytes.Length > 10 * 1024 * 1024) ||
            (excel && (bytes.Length < 4 || bytes[0] != 'P' || bytes[1] != 'K' || bytes[2] != 3 || bytes[3] != 4)))
            throw new BackendException(BackendFailure.Protocol, response.StatusCode);
        token.ThrowIfCancellationRequested();
        return new BackendFile(name!, type!, bytes);
    }

    internal async Task<BackendFile> AvatarAsync(string path, string account, int maximum, CancellationToken token)
    {
        using var response = await SendAsync(path, account, null, "image/png, image/jpeg", token).ConfigureAwait(false);
        if (MediaType(response) == "application/json")
        {
            using var json = await ReadJsonAsync(response).ConfigureAwait(false);
            CheckError(response, json.RootElement);
            throw new BackendException(BackendFailure.Protocol);
        }
        if (response.StatusCode != HttpStatusCode.OK) throw Failure(response);
        var bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
        var type = MediaType(response);
        if (type is not ("image/png" or "image/jpeg") || bytes.Length == 0 || bytes.Length > maximum ||
            response.Headers.Contains("X-MyWHMS-Session-Error"))
            throw new BackendException(BackendFailure.Protocol);
        token.ThrowIfCancellationRequested();
        return new BackendFile(type == "image/png" ? "avatar.png" : "avatar.jpg", type, bytes);
    }

    internal void RequireAuthenticatedCookies()
    {
        if (cookies.GetCookies(new Uri(client.BaseAddress!, "Services/"))[".AspNetAuth"] is not { Value.Length: > 0 })
            throw new BackendException(BackendFailure.Protocol);
    }

    private void RequireRefreshedToken(HttpResponseMessage response)
    {
        var token = CsrfToken("Services/");
        const string prefix = "CSRF-TOKEN=";
        if (!response.Headers.TryGetValues("Set-Cookie", out var values) ||
            !values.Any(value => value.StartsWith(prefix, StringComparison.Ordinal) &&
                Uri.UnescapeDataString(value.Split(';')[0].Substring(prefix.Length)) == token))
            throw new BackendException(BackendFailure.Antiforgery);
    }

    private string CsrfToken(string path)
    {
        var cookie = cookies.GetCookies(new Uri(client.BaseAddress!, path))["CSRF-TOKEN"];
        if (cookie is not { Value.Length: > 0 })
            throw new BackendException(BackendFailure.Antiforgery);
        var token = Uri.UnescapeDataString(cookie.Value);
        if (token.Any(c => c <= ' ' || c >= 127))
            throw new BackendException(BackendFailure.Protocol);
        return token;
    }

    private async Task<HttpResponseMessage> SendAsync(string path, string? account, object? body, string? accept,
        CancellationToken token, Action? onDispatch = null)
    {
        using var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, path);
        request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
        if (accept != null) request.Headers.Accept.ParseAdd(accept);
        if (account != null) request.Headers.Add("X-MyWHMS-Account", account);
        if (body != null)
        {
            request.Headers.Add("X-CSRF-TOKEN", CsrfToken(path));
            request.Content = body is MultipartFormDataContent form
                ? form
                : new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        }
        try
        {
            token.ThrowIfCancellationRequested();
            onDispatch?.Invoke();
            return await client.SendAsync(request, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new BackendException(BackendFailure.Timeout);
        }
        catch (HttpRequestException)
        {
            token.ThrowIfCancellationRequested();
            throw new BackendException(BackendFailure.Connection);
        }
    }

    private static string? MediaType(HttpResponseMessage response) =>
        response.Content?.Headers.ContentType?.MediaType?.ToLowerInvariant();

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response)
    {
        var bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
        if (bytes.Length <= MaximumJsonBytes)
        {
            try { return JsonDocument.Parse(bytes); }
            catch (JsonException) { }
        }
        throw new BackendException(BackendFailure.Protocol, response.StatusCode);
    }

    private static void CheckError(HttpResponseMessage response, JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
            throw new BackendException(BackendFailure.Protocol, response.StatusCode);
        if (root.TryGetProperty("Error", out var error) && error.ValueKind != JsonValueKind.Null)
        {
            if (error.ValueKind != JsonValueKind.Object || !error.TryGetProperty("Code", out var value) ||
                value.ValueKind != JsonValueKind.String || value.GetString() is not { } code ||
                !Regex.IsMatch(code, @"\A[A-Za-z0-9_.-]{1,64}\z", RegexOptions.CultureInvariant))
                throw new BackendException(BackendFailure.Protocol, response.StatusCode);
            bool stockRejected = response.StatusCode == HttpStatusCode.BadRequest &&
                error.TryGetProperty("Arguments", out var args) && args.ValueKind == JsonValueKind.String &&
                args.GetString() == "MyWHMS.StockOperationRejected.v1";
            throw Failure(response, code, stockRejected);
        }
        if (response.StatusCode != HttpStatusCode.OK || response.Headers.Contains("X-MyWHMS-Session-Error"))
            throw Failure(response);
    }

    private static BackendException Failure(HttpResponseMessage response, string? code = null, bool stockRejected = false)
    {
        var status = response.StatusCode;
        var header = response.Headers.TryGetValues("X-MyWHMS-Session-Error", out var markers)
            ? string.Join(",", markers) : null;
        BackendFailure outcome = (status, code, header) switch
        {
            (HttpStatusCode.Unauthorized, "NotLoggedIn", "AccountInactive") => BackendFailure.Inactive,
            (HttpStatusCode.Unauthorized, "NotLoggedIn", null or "NotLoggedIn") => BackendFailure.Expired,
            (HttpStatusCode.Conflict, "AccountChanged", null or "AccountChanged") => BackendFailure.AccountChanged,
            (HttpStatusCode.BadRequest, "AntiforgeryRejected", null or "AntiforgeryRejected") => BackendFailure.Antiforgery,
            (HttpStatusCode.BadRequest, "AccountChanged", null) => BackendFailure.AccountChanged, // native login
            (HttpStatusCode.BadRequest, "AuthenticationError", null) => BackendFailure.Credentials,
            (HttpStatusCode.BadRequest, "InactivatedAccount", null) => BackendFailure.Inactive,
            (HttpStatusCode.BadRequest or HttpStatusCode.Forbidden, "AccessDenied" or "WarehouseScopeDenied", null) =>
                BackendFailure.Denied,
            (HttpStatusCode.Forbidden, null, null) => BackendFailure.Denied,
            (HttpStatusCode.NotFound, null, null) or
                (HttpStatusCode.BadRequest, "DocumentUnavailable" or "EntityNotFound" or "AttachmentUnavailable" or "TodoUnavailable", null) =>
                BackendFailure.Unavailable,
            (HttpStatusCode.BadRequest, "PurchaseOrderRevisionConflict" or "SalesOrderRevisionConflict" or
                "InventoryDocumentRevisionConflict" or "TodoRevisionConflict", null) =>
                BackendFailure.Conflict,
            ((HttpStatusCode)429, _, null) or (HttpStatusCode.ServiceUnavailable, "AttachmentValidationBusy", null) =>
                BackendFailure.Busy,
            (HttpStatusCode.BadRequest, not null, null) when code is not ("NotLoggedIn" or "AccountInactive") =>
                BackendFailure.Validation,
            _ => BackendFailure.Protocol
        };
        var retry = response.Headers.RetryAfter;
        return new BackendException(outcome, status, code,
            retry?.Delta ?? (retry?.Date is { } later ? later - DateTimeOffset.UtcNow : null), stockRejected);
    }

    public void Dispose() => client.Dispose();
}

internal sealed class BackendFile(string fileName, string mediaType, byte[] content)
{
    internal string FileName { get; } = fileName;
    internal string MediaType { get; } = mediaType;
    internal byte[] Content { get; } = content;
}
