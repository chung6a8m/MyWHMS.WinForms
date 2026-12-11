using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Onova.Services;

namespace MyWHMS.WinForms.Bootstrap;

internal sealed class VerifiedUpdatePackage(TrustedRelease release) : IPackageExtractor
{
    internal const int MaximumArchiveBytes = 128 * 1024 * 1024;
    private const long MaximumExpandedBytes = 256 * 1024 * 1024;
    private const int MaximumFiles = 512;
    private static readonly Regex Name = new(
        @"\A(?:[A-Za-z0-9-]{2,16}/)?[A-Za-z0-9_-]+(?:\.[A-Za-z0-9_-]+)*\z", RegexOptions.CultureInvariant);
    private static readonly Regex DeviceName = new(
        @"\A(?:CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|\z)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly string[] RequiredFiles =
        [UpdateInstallation.Executable, UpdateInstallation.Executable + ".config", "appsettings.json", "release.json",
            .. DependencyProbe.RequiredAssemblies.Select(name => name + ".dll")];

    internal Dictionary<string, string>? Files { get; private set; }

    public async Task ExtractPackageAsync(string sourceFilePath, string destDirPath,
        IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        UpdateInstallation.CheckPath(sourceFilePath);
        UpdateInstallation.CheckPath(destDirPath);
        using var input = new FileStream(sourceFilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (input.Length > MaximumArchiveBytes || UpdateInstallation.Digest(input) != release.Sha256)
            throw new InvalidDataException("Release archive digest does not match the trusted catalog.");
        cancellationToken.ThrowIfCancellationRequested();
        input.Position = 0;
        using var archive = new ZipArchive(input, ZipArchiveMode.Read);
        if (archive.Entries.Count > MaximumFiles) throw new InvalidDataException("Too many release files.");

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long size = 0;
        foreach (var entry in archive.Entries)
        {
            var name = entry.FullName;
            if (!IsFileName(name) || !seen.Add(name) || entry.Length < 0 || entry.Length > MaximumExpandedBytes - size)
                throw new InvalidDataException("Invalid release archive entry.");
            size += entry.Length;
        }
        foreach (var required in RequiredFiles)
            if (!seen.Contains(required)) throw new InvalidDataException("Release archive is incomplete.");

        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.Entries)
        {
            var path = Path.Combine(destDirPath, entry.FullName);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var content = entry.Open())
            {
                await CopyBoundedAsync(content, output, entry.Length, cancellationToken).ConfigureAwait(false);
                if (output.Length != entry.Length) throw new InvalidDataException("Incorrect expanded file length.");
            }
            using var file = File.OpenRead(path);
            files.Add(entry.FullName, UpdateInstallation.Digest(file));
        }
        var metadata = System.Text.Json.JsonSerializer.Deserialize<ReleaseMetadata>(
            UpdateInstallation.ReadText(Path.Combine(destDirPath, "release.json"), 4096));
        if (metadata?.Product != UpdateInstallation.Product || metadata.Architecture != "x64"
            || metadata.Version != release.Display.Version.ToString() || metadata.BackendRevision != release.Display.BackendRevision)
            throw new InvalidDataException("Release metadata does not match the trusted catalog.");

        VerifyExecutable(destDirPath, release.Display.Version);
        foreach (var assembly in DependencyProbe.RequiredAssemblies)
            if (AssemblyName.GetAssemblyName(Path.Combine(destDirPath, assembly + ".dll")).Name != assembly)
                throw new InvalidDataException("A required dependency has an unexpected assembly identity.");
        cancellationToken.ThrowIfCancellationRequested();
        Files = files;
        progress?.Report(1);
    }

    internal static void VerifyInstalled(string directory, PendingRelease pending)
    {
        var files = pending.Files!;
        if (files.Count > MaximumFiles || !Version.TryParse(pending.Version, out var version))
            throw new InvalidDataException("Invalid pending release inventory.");
        foreach (var required in RequiredFiles)
            if (!files.ContainsKey(required)) throw new InvalidDataException("Pending release is incomplete.");
        var remaining = new HashSet<string>(files.Keys, StringComparer.OrdinalIgnoreCase);
        foreach (var path in UpdateInstallation.FilesIn(directory))
        {
            var name = path.Substring(directory.Length + 1).Replace('\\', '/');
            UpdateInstallation.CheckPath(path);
            if (!IsFileName(name) || !remaining.Remove(name) || !files.TryGetValue(name, out var expected))
                throw new InvalidDataException("Unexpected installed file.");
            using var input = File.OpenRead(path);
            if (UpdateInstallation.Digest(input) != expected) throw new InvalidDataException("Incomplete release copy.");
        }
        if (remaining.Count != 0) throw new InvalidDataException("Incomplete release copy.");
        VerifyExecutable(directory, version);
    }

    private static bool IsFileName(string name)
    {
        if (name.Length > 128 || !Name.IsMatch(name)) return false;
        var parts = name.Split('/');
        return !parts.Any(part => DeviceName.IsMatch(part))
            && !parts[parts.Length - 1].Equals("client.settings.json", StringComparison.OrdinalIgnoreCase);
    }

    private static void VerifyExecutable(string directory, Version version)
    {
        var path = Path.Combine(directory, UpdateInstallation.Executable);
        using var header = new BinaryReader(File.OpenRead(path));
        if (header.ReadUInt16() != 0x5a4d) throw new InvalidDataException("Invalid client executable.");
        header.BaseStream.Position = 0x3c;
        header.BaseStream.Position = header.ReadUInt32();
        if (header.ReadUInt32() != 0x00004550 || header.ReadUInt16() != 0x8664)
            throw new InvalidDataException("The client executable must target x64.");
        var assembly = AssemblyName.GetAssemblyName(path);
        if (assembly.Name != UpdateInstallation.Product || assembly.Version != version)
            throw new InvalidDataException("The client executable identity does not match the release.");
    }

    internal static async Task CopyBoundedAsync(Stream input, Stream output, long limit, CancellationToken token)
    {
        var buffer = new byte[81920];
        int read;
        while ((read = await input.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false)) != 0)
        {
            if (read > limit) throw new InvalidDataException("Release file exceeds its size limit.");
            limit -= read;
            await output.WriteAsync(buffer, 0, read, token).ConfigureAwait(false);
        }
    }
}

internal sealed class ReleaseMetadata
{
    public string? Product { get; set; }
    public string? Architecture { get; set; }
    public string? Version { get; set; }
    public string? BackendRevision { get; set; }
}
