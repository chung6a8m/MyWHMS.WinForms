using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MyWHMS.WinForms.ViewModels;
using Onova;
using Onova.Models;

namespace MyWHMS.WinForms.Bootstrap;

internal sealed class OnovaApplicationUpdater(UpdateInstallation installation, string userDataDirectory)
    : IApplicationUpdater, IDisposable
{
    private readonly AssemblyMetadata running = AssemblyMetadata.FromAssembly(typeof(OnovaApplicationUpdater).Assembly);
    private TrustedRelease? selected;
    private UpdateManager? manager;
    private PendingRelease? prepared;
    private FileStream? handoffGate;
    private bool launched;

    internal string Storage => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Onova", installation.OnovaName);

    public async Task<ClientRelease?> CheckAsync(CancellationToken token)
    {
        selected = TrustedRelease.Load(userDataDirectory);
        if (selected == null) return null;
        using var check = new UpdateManager(running, selected, new VerifiedUpdatePackage(selected));
        var latest = await check.CheckForUpdatesAsync(token).ConfigureAwait(false);
        return latest.CanUpdate ? selected.Display : null;
    }

    public async Task PrepareAsync(ClientRelease release, CancellationToken token)
    {
        if (launched || selected == null || !ReferenceEquals(selected.Display, release))
            throw new InvalidOperationException("Select a trusted release before preparing it.");
        installation.EnsureCanPrepare();
        manager?.Dispose();
        manager = null;
        prepared = null;
        ClearStaging();
        var slot = Guid.NewGuid().ToString("N");
        var target = new AssemblyMetadata(installation.OnovaName, running.Version,
            Path.Combine(installation.Versions, slot, UpdateInstallation.Executable));
        var extractor = new VerifiedUpdatePackage(selected);
        var next = new UpdateManager(target, selected, extractor);
        try
        {
            await next.PrepareUpdateAsync(release.Version, cancellationToken: token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            manager = next;
            prepared = new PendingRelease { Slot = slot, Version = release.Version.ToString(), Files = extractor.Files };
        }
        catch
        {
            next.Dispose();
            // A cancelled or failed download/extraction must never become a prepared update.
            ClearStaging();
            throw;
        }
    }

    public void LaunchPrepared()
    {
        if (launched || prepared?.Slot == null || manager == null)
            throw new InvalidOperationException("No verified update is ready.");
        installation.EnsureCanPrepare();
        var path = manager.Updatee.FilePath;
        UpdateInstallation.CheckPath(Path.GetDirectoryName(path)!);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // Onova waits for write access to its target EXE. A locked placeholder holds the child
        // until the old Workbench has closed and disposed its live session.
        var ownsPending = false;
        try
        {
            handoffGate = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            installation.SetPending(prepared);
            ownsPending = true;
            manager.LaunchUpdater(Version.Parse(prepared.Version!), restart: true, restartArguments: "");
            launched = true;
        }
        catch
        {
            handoffGate?.Dispose();
            handoffGate = null;
            if (ownsPending) installation.ClearPending();
            throw;
        }
    }

    private void ClearStaging()
    {
        UpdateInstallation.CheckPath(Storage);
        if (!Directory.Exists(Storage)) return;
        var updater = Path.Combine(Storage, installation.OnovaName + ".Updater.exe");
        UpdateInstallation.CheckPath(updater);
        // Opening with exclusive write also fails while Onova's updater image is still running.
        var guard = File.Exists(updater) ? File.Open(updater, FileMode.Open, FileAccess.Write, FileShare.None) : null;
        using (guard)
        {
            foreach (var path in Directory.EnumerateFileSystemEntries(Storage))
            {
                UpdateInstallation.CheckPath(path);
                var entry = Path.GetFileName(path);
                if (Directory.Exists(path) && Version.TryParse(entry, out _))
                {
                    foreach (var _ in UpdateInstallation.FilesIn(path)) { }
                    Directory.Delete(path, true);
                }
                else if (entry.EndsWith(".onv", StringComparison.Ordinal) &&
                    Version.TryParse(Path.GetFileNameWithoutExtension(entry), out _)) File.Delete(path);
            }
        }
    }

    public void Dispose()
    {
        manager?.Dispose();
        handoffGate?.Dispose();
    }
}
