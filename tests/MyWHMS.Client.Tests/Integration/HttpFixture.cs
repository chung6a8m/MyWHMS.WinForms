using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace MyWHMS.Client.Tests.Integration;

internal sealed class HttpFixture : IDisposable
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly ConcurrentQueue<Step> steps = new();

    internal HttpFixture()
    {
        listener.Start();
        Address = new Uri($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/client/");
        _ = ServeAsync();
    }

    internal Uri Address { get; }

    internal sealed class Request(string line, Dictionary<string, string> headers, string body)
    {
        internal string Line { get; } = line;
        internal Dictionary<string, string> Headers { get; } = headers;
        internal string Body { get; } = body;
    }

    internal sealed class Response(int status, string type, string body, string headers)
    {
        internal int Status { get; } = status;
        internal string Type { get; } = type;
        internal string Body { get; } = body;
        internal string Headers { get; } = headers;
    }

    private sealed class Step(Response response, Task? hold, TaskCompletionSource<Request> captured)
    {
        internal Response Response { get; } = response;
        internal Task? Hold { get; } = hold;
        internal TaskCompletionSource<Request> Captured { get; } = captured;
    }

    internal static Response LoginPage { get; } = new(200, "text/html", "<html>Login</html>",
        "Set-Cookie: CSRF-TOKEN=anon%2Ftoken; Path=/client\r\nSet-Cookie: .AspNetCore.Antiforgery.fixture=pair; Path=/client; HttpOnly\r\n");

    internal static Response Json(string body, int status = 200, string headers = "") =>
        new(status, "application/json; charset=utf-8", body, headers);

    internal static Response File(string mediaType, string name, string body) =>
        new(200, mediaType, body, $"Content-Disposition: attachment; filename={name}\r\n");

    internal Task<Request> Reply(Response reply, Task? hold = null)
    {
        var captured = new TaskCompletionSource<Request>(TaskCreationOptions.RunContinuationsAsynchronously);
        steps.Enqueue(new Step(reply, hold, captured));
        return captured.Task;
    }

    private async Task ServeAsync()
    {
        while (true)
        {
            TcpClient client;
            try { client = await listener.AcceptTcpClientAsync().ConfigureAwait(false); }
            catch (Exception error) when (error is ObjectDisposedException or SocketException or InvalidOperationException) { return; }
            _ = RespondAsync(client);
        }
    }

    private async Task RespondAsync(TcpClient client)
    {
        using (client)
        {
            if (!steps.TryDequeue(out var step)) return;
            try
            {
                using var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.UTF8, false, 1024, leaveOpen: true);
                string line = await reader.ReadLineAsync().ConfigureAwait(false) ?? throw new EndOfStreamException();
                var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                while (await reader.ReadLineAsync().ConfigureAwait(false) is { Length: > 0 } header)
                {
                    int colon = header.IndexOf(':');
                    headers[header.Substring(0, colon)] = header.Substring(colon + 1).Trim();
                }
                if (headers.ContainsKey("Expect")) await WriteAsync(stream, "HTTP/1.1 100 Continue\r\n\r\n").ConfigureAwait(false);
                var body = new char[headers.TryGetValue("Content-Length", out var length)
                    ? int.Parse(length, CultureInfo.InvariantCulture) : 0];
                // The client's JSON encoder escapes non-ASCII characters on this wire.
                if (body.Length > 0 &&
                    await reader.ReadBlockAsync(body, 0, body.Length).ConfigureAwait(false) != body.Length)
                    throw new EndOfStreamException();
                step.Captured.TrySetResult(new Request(line.Substring(0, line.LastIndexOf(' ')), headers, new string(body)));
                if (step.Hold != null) await step.Hold.ConfigureAwait(false);
                var response = step.Response;
                await WriteAsync(stream, $"HTTP/1.1 {response.Status} Fixture\r\nConnection: close\r\n" +
                    $"Content-Type: {response.Type}\r\nContent-Length: {Encoding.UTF8.GetByteCount(response.Body)}\r\n" +
                    response.Headers + "\r\n" + response.Body).ConfigureAwait(false);
            }
            catch (Exception error)
            {
                step.Captured.TrySetException(error);
            }
        }
    }

    private static Task WriteAsync(Stream stream, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        return stream.WriteAsync(bytes, 0, bytes.Length);
    }

    public void Dispose() => listener.Stop();
}
