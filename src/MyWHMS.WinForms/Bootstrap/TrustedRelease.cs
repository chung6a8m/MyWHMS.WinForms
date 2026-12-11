using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MyWHMS.WinForms.ViewModels;
using Onova.Services;

namespace MyWHMS.WinForms.Bootstrap;

internal sealed class TrustedRelease(ClientRelease display, Uri uri, string sha256) : IPackageResolver
{
    internal ClientRelease Display { get; } = display;
    internal string Sha256 { get; } = sha256;

    internal static TrustedRelease? Load(string userDataDirectory)
    {
        var path = Path.Combine(userDataDirectory, "update-feed.json");
        UpdateInstallation.CheckPath(path);
        if (!File.Exists(path)) return null;
        using var document = JsonDocument.Parse(UpdateInstallation.ReadText(path, 16 * 1024));
        var root = document.RootElement;
        string? Text(string name) => root.GetProperty(name).GetString();
        var hash = Text("Sha256") ?? "";
        if (root.GetProperty("SchemaVersion").GetInt32() != 1 || Text("Product") != UpdateInstallation.Product
            || Text("Architecture") != "x64" || Text("BackendRevision") != UpdateInstallation.BackendRevision
            || !Version.TryParse(Text("Version"), out var version) || version.Revision < 0
            || version.ToString() != Text("Version") || !Regex.IsMatch(hash, @"\A[0-9a-fA-F]{64}\z")
            || !Uri.TryCreate(Text("PackageUri"), UriKind.Absolute, out var address) || !address.IsWellFormedOriginalString()
            || address.UserInfo.Length != 0 || address.Query.Length != 0 || address.Fragment.Length != 0
            || !(address.Scheme == Uri.UriSchemeHttps && !string.IsNullOrEmpty(address.Host)
                || address.IsFile && !address.IsUnc && address.Host.Length == 0))
            throw new InvalidDataException("Invalid or incompatible trusted release catalog.");
        return new TrustedRelease(new ClientRelease(version, UpdateInstallation.BackendRevision), address, hash.ToLowerInvariant());
    }

    public Task<IReadOnlyList<Version>> GetPackageVersionsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<Version>>([Display.Version]);
    }

    public async Task DownloadPackageAsync(Version version, string destFilePath, IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (version != Display.Version) throw new InvalidDataException("The approved release version changed.");
        UpdateInstallation.CheckPath(destFilePath);
        using var output = new FileStream(destFilePath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(3));
        try
        {
            await TransferAsync(output, deadline.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && deadline.IsCancellationRequested)
        {
            throw new TimeoutException("The approved package download timed out.");
        }
        progress?.Report(1);
    }

    private async Task TransferAsync(Stream output, CancellationToken token)
    {
        if (uri.IsFile)
        {
            UpdateInstallation.CheckPath(uri.LocalPath);
            using var source = new FileStream(uri.LocalPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true);
            await VerifiedUpdatePackage.CopyBoundedAsync(source, output, VerifiedUpdatePackage.MaximumArchiveBytes, token)
                .ConfigureAwait(false);
        }
        else
        {
            using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            {
                Timeout = Timeout.InfiniteTimeSpan
            };
            using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            using var source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            await VerifiedUpdatePackage.CopyBoundedAsync(source, output, VerifiedUpdatePackage.MaximumArchiveBytes, token)
                .ConfigureAwait(false);
        }
    }
}
