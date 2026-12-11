using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MyWHMS.WinForms.Bootstrap;
using MyWHMS.WinForms.ViewModels;
using Xunit;

namespace MyWHMS.Client.Tests.Packaging;

[Trait("Suite", "Unit")]
public sealed class UpdatePackageTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "whms-u-" + Guid.NewGuid().ToString("N"));
    private static readonly Version Version = typeof(UpdateInstallation).Assembly.GetName().Version!;

    public UpdatePackageTests() => Directory.CreateDirectory(root);

    [Theory]
    [InlineData("tampered")]
    [InlineData("other-product")]
    [InlineData("wrong-architecture")]
    [InlineData("wrong-binary-machine")]
    [InlineData("wrong-version")]
    [InlineData("wrong-backend")]
    [InlineData("unsafe-path")]
    [InlineData("cancelled")]
    public async Task RejectsInvalidPackageBeforeAnActivationCanBePrepared(string defect)
    {
        var file = CreatePackage(defect);
        var destination = Directory.CreateDirectory(Path.Combine(root, "staged")).FullName;
        var extractor = new VerifiedUpdatePackage(Trust(file, defect == "tampered"));
        if (defect == "cancelled")
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => extractor.ExtractPackageAsync(file, destination, cancellationToken: new CancellationToken(true)));
        }
        else
        {
            await Assert.ThrowsAsync<InvalidDataException>(() => extractor.ExtractPackageAsync(file, destination,
                cancellationToken: TestContext.Current.CancellationToken));
        }
        Assert.Null(extractor.Files);
        Assert.False(File.Exists(Path.Combine(root, "outside.txt")));
        if (defect is "tampered" or "unsafe-path" or "cancelled")
            Assert.Empty(Directory.GetFileSystemEntries(destination));
    }

    [Fact]
    public async Task OnlyACompleteCandidateCanTakeOverAndThePriorReleaseStaysIntact()
    {
        var file = CreatePackage("");
        var active = Guid.NewGuid().ToString("N");
        var candidate = Guid.NewGuid().ToString("N");
        var priorDirectory = Directory.CreateDirectory(Path.Combine(root, "versions", active)).FullName;
        var candidateDirectory = Directory.CreateDirectory(Path.Combine(root, "versions", candidate)).FullName;
        var activePointer = Path.Combine(root, "active.txt");
        File.WriteAllText(activePointer, active);
        var priorExe = Path.Combine(priorDirectory, UpdateInstallation.Executable);
        var priorBytes = new byte[] { 12, 34, 56 };
        File.WriteAllBytes(priorExe, priorBytes);
        var extractor = new VerifiedUpdatePackage(Trust(file));
        await extractor.ExtractPackageAsync(file, candidateDirectory, cancellationToken: TestContext.Current.CancellationToken);

        using (var installation = UpdateInstallation.Open(priorDirectory)!)
        {
            Assert.Throws<IOException>(() => UpdateInstallation.Open(priorDirectory));
            var userData = Path.Combine(Path.GetTempPath(), "MyWHMS.WinForms");
            Assert.StartsWith(Path.Combine(userData, "Installations"), installation.GetUserDataDirectory(userData));
            installation.SetPending(new PendingRelease { Slot = candidate, Version = Version.ToString(), Files = extractor.Files });
        }
        var broken = Path.Combine(candidateDirectory, "appsettings.json");
        var original = File.ReadAllBytes(broken);
        File.WriteAllBytes(broken, []);
        Assert.Throws<InvalidDataException>(() => UpdateInstallation.Open(candidateDirectory));
        Assert.Throws<InvalidOperationException>(() => UpdateInstallation.Open(priorDirectory));
        Assert.Equal(active, File.ReadAllText(activePointer));
        Assert.Equal(priorBytes, File.ReadAllBytes(priorExe));

        File.WriteAllBytes(broken, original);
        using (var installation = UpdateInstallation.Open(candidateDirectory + Path.DirectorySeparatorChar)!)
        {
            Assert.True(installation.IsStartingUpdate);
            Assert.Equal(active, File.ReadAllText(activePointer));
            installation.AcceptStartedRelease();
            Assert.Equal(candidate, File.ReadAllText(activePointer));
            Assert.Equal(active, File.ReadAllText(Path.Combine(root, candidate + ".previous")));
            Assert.False(File.Exists(Path.Combine(root, "pending.json")));
        }
        using var restarted = UpdateInstallation.Open(candidateDirectory)!;
        Assert.False(restarted.IsStartingUpdate);
        Assert.Equal(priorBytes, File.ReadAllBytes(priorExe));
    }

    [Fact]
    public async Task CommittedMarkerCanBeRetriedWithoutBlockingStartupOrAllowingAnotherUpdate()
    {
        var file = CreatePackage("");
        var old = Guid.NewGuid().ToString("N");
        var candidate = Guid.NewGuid().ToString("N");
        var priorDirectory = Directory.CreateDirectory(Path.Combine(root, "versions", old)).FullName;
        var candidateDirectory = Directory.CreateDirectory(Path.Combine(root, "versions", candidate)).FullName;
        File.WriteAllText(Path.Combine(root, UpdateInstallation.ActiveName), old);
        var extractor = new VerifiedUpdatePackage(Trust(file));
        await extractor.ExtractPackageAsync(file, candidateDirectory, cancellationToken: TestContext.Current.CancellationToken);
        using (var prior = UpdateInstallation.Open(priorDirectory)!)
        {
            prior.SetPending(new PendingRelease { Slot = candidate, Version = Version.ToString(), Files = extractor.Files });
            Assert.Throws<InvalidOperationException>(prior.EnsureCanPrepare);
        }
        var pendingPath = Path.Combine(root, UpdateInstallation.PendingName);
        using (var preventDeletion = File.Open(pendingPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            using (var starting = UpdateInstallation.Open(candidateDirectory)!)
            {
                starting.AcceptStartedRelease();
                Assert.Equal(candidate, starting.ReadActiveSlot());
                Assert.True(File.Exists(pendingPath));
            }
            using var launched = UpdateInstallation.Open(candidateDirectory)!;
            Assert.False(launched.IsStartingUpdate);
            Assert.Throws<InvalidOperationException>(launched.EnsureCanPrepare);
        }
        using (var launched = UpdateInstallation.Open(candidateDirectory)!)
        {
            Assert.False(File.Exists(pendingPath));
            launched.EnsureCanPrepare();
        }

        using (var launched = UpdateInstallation.Open(candidateDirectory)!)
        {
            launched.SetPending(new PendingRelease { Slot = candidate, Version = Version.ToString(), Files = extractor.Files });
            launched.EnsureCanPrepare();
            Assert.False(File.Exists(pendingPath));
        }
    }

    [Fact]
    public async Task CatalogApprovesOnlyTheConfiguredReleaseAndTransfersOnlyItsArchive()
    {
        var archive = CreatePackage("");
        var trusted = Trust(archive);
        var source = new Uri(archive);
        var catalog = Path.Combine(root, "update-feed.json");
        var fields = new
        {
            SchemaVersion = 1, Product = UpdateInstallation.Product, Architecture = "x64",
            BackendRevision = UpdateInstallation.BackendRevision, Version = Version.ToString(),
            PackageUri = source.AbsoluteUri, Sha256 = trusted.Sha256
        };
        File.WriteAllText(catalog, JsonSerializer.Serialize(fields));
        var resolver = TrustedRelease.Load(root)!;
        Assert.Equal(Version, Assert.Single(await resolver.GetPackageVersionsAsync(TestContext.Current.CancellationToken)));
        var target = Path.Combine(root, "download");
        await Assert.ThrowsAsync<InvalidDataException>(() => resolver.DownloadPackageAsync(new Version(7, 0), target,
            cancellationToken: TestContext.Current.CancellationToken));
        await resolver.DownloadPackageAsync(Version, target, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(File.ReadAllBytes(archive), File.ReadAllBytes(target));
        File.WriteAllText(catalog, JsonSerializer.Serialize(fields with { BackendRevision = new string('f', 40) }));
        Assert.Throws<InvalidDataException>(() => TrustedRelease.Load(root));
        File.WriteAllText(catalog, JsonSerializer.Serialize(fields with { PackageUri = "http://example.org/release.zip" }));
        Assert.Throws<InvalidDataException>(() => TrustedRelease.Load(root));
    }

    private string CreatePackage(string defect)
    {
        var file = Path.Combine(root, "release.zip");
        using var output = File.Create(file);
        using var archive = new ZipArchive(output, ZipArchiveMode.Create);
        string[] testFiles = [UpdateInstallation.Executable, UpdateInstallation.Executable + ".config", "appsettings.json",
            .. DependencyProbe.RequiredAssemblies.Select(name => name + ".dll")];
        foreach (var name in testFiles)
        {
            var fullPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name);
            using var content = archive.CreateEntry(name).Open();
            var bytes = File.ReadAllBytes(fullPath);
            if (name == UpdateInstallation.Executable && defect == "wrong-binary-machine")
            {
                var offset = BitConverter.ToInt32(bytes, 0x3c) + 4;
                bytes[offset] = 0x4c;
                bytes[offset + 1] = 0x01;
            }
            content.Write(bytes, 0, bytes.Length);
        }
        if (defect == "unsafe-path")
            using (archive.CreateEntry("../outside.txt").Open()) { }
        using var writer = new StreamWriter(archive.CreateEntry("release.json").Open());
        writer.Write(JsonSerializer.Serialize(new ReleaseMetadata
        {
            Product = defect == "other-product" ? "Another.Product" : UpdateInstallation.Product,
            Architecture = defect == "wrong-architecture" ? "x86" : "x64",
            Version = defect == "wrong-version" ? "9.0.0.0" : Version.ToString(),
            BackendRevision = defect == "wrong-backend" ? new string('0', 40) : UpdateInstallation.BackendRevision
        }));
        return file;
    }

    private static TrustedRelease Trust(string file, bool tampered = false)
    {
        using var input = File.OpenRead(file);
        return new TrustedRelease(new ClientRelease(Version, UpdateInstallation.BackendRevision), new Uri(file),
            tampered ? new string('0', 64) : UpdateInstallation.Digest(input));
    }

    public void Dispose() => Directory.Delete(root, true);
}
