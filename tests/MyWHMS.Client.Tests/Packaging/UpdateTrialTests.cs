using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyWHMS.WinForms.Bootstrap;
using Xunit;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.Client.Tests.Packaging;

[Trait("Suite", "DistributionTrial")]
public sealed class UpdateTrialTests
{
    [Fact]
    public async Task OnovaCopyFailureKeepsPreviousReleaseAndSuccessfulRetryRestartsTheWorkbench()
    {
        var root = Required("MYWHMS_DISTRIBUTION_INSTALLATION");
        var userData = Required("MYWHMS_DISTRIBUTION_USER_DATA");
        var manage = Required("MYWHMS_DISTRIBUTION_MANAGER");
        var active = Path.Combine(root, UpdateInstallation.ActiveName);
        var pendingFile = Path.Combine(root, UpdateInstallation.PendingName);
        var originalSlot = File.ReadAllText(active);
        var originalDirectory = Path.Combine(root, "versions", originalSlot);
        var originalExe = Path.Combine(originalDirectory, UpdateInstallation.Executable);
        var originalHash = Hash(originalExe);
        var settings = Path.Combine(userData, "client.settings.json");
        Directory.CreateDirectory(userData);
        File.WriteAllText(settings, "{\"Server\":{\"BaseUrl\":null}}");
        var originalSettings = Hash(settings);
        var layout = Path.Combine(userData, "catalogue.layout.json");

        using (var installed = await Launch(manage, root, originalExe))
            await Close(installed);
        Assert.True(File.Exists(layout));
        var originalLayout = Hash(layout);

        FileStream? copyBlocker = null;
        string onovaStorage;
        try
        {
            using var installation = UpdateInstallation.Open(originalDirectory)!;
            using var updater = new OnovaApplicationUpdater(installation, userData);
            onovaStorage = updater.Storage;
            var release = await updater.CheckAsync(CancellationToken.None);
            Assert.NotNull(release);
            using var cancel = new CancellationTokenSource();
            cancel.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => updater.PrepareAsync(release, cancel.Token));
            Assert.Equal(originalSlot, File.ReadAllText(active));
            Assert.False(File.Exists(pendingFile));
            Assert.Throws<InvalidOperationException>(() => updater.LaunchPrepared());

            await updater.PrepareAsync(release, CancellationToken.None);
            updater.LaunchPrepared();
            var partial = Path.Combine(root, "versions", installation.ReadPending()!.Slot!);
            // The outgoing process still holds the handoff gate. Block one destination file
            // without terminating either process or changing the original installation.
            copyBlocker = File.Open(Path.Combine(partial, "Krypton.Toolkit.dll"), FileMode.CreateNew, FileAccess.Write, FileShare.None);
        }
        catch
        {
            copyBlocker?.Dispose();
            throw;
        }
        using (copyBlocker)
        {
            await WaitUntil(() => TryReadLog(onovaStorage).Contains("System.IO.IOException"));
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(root)!, "onova-copy-failure.log"), TryReadLog(onovaStorage));
            Assert.True(File.Exists(pendingFile));
            Assert.Equal(originalSlot, File.ReadAllText(active));
            Assert.Equal(originalHash, Hash(originalExe));
        }
        await WaitUntil(() => !UpdaterRunning(onovaStorage));
        RunManager(manage, "Recover", root);
        Assert.False(File.Exists(pendingFile));
        Assert.Equal(originalSlot, File.ReadAllText(active));
        Assert.Equal(originalLayout, Hash(layout));

        var expectedVersion = TrustedRelease.Load(userData)!.Display.Version;
        const string draftMarker = "WF-06 unsent local trial";
        int originalEditorCount;
        using (var outgoing = await Launch(manage, root, originalExe))
        {
            var window = outgoing.MainWindowHandle;
            await WaitUntil(() => InstalledWorkbenchInput.VisibleEdits(window).Count > 0, "the initial document list");
            var originalEditors = InstalledWorkbenchInput.VisibleEdits(window);
            originalEditorCount = originalEditors.Count;
            InstalledWorkbenchInput.NewDocument(window);
            await WaitUntil(() => InstalledWorkbenchInput.EnterDraftText(window, originalEditors, draftMarker), "the new document editor");
            InstalledWorkbenchInput.CheckForUpdate(window);
            var consent = await WaitForDialog(outgoing, "UpdateTitle");
            InstalledWorkbenchInput.Confirm(consent);
            var dirty = await WaitForDialog(outgoing, "PromptTitle");
            InstalledWorkbenchInput.Discard(dirty);
            await WaitUntil(() => outgoing.HasExited, "the outgoing Workbench to exit after Discard");
            Assert.Equal(0, outgoing.ExitCode);
        }
        Process? restarted = null;
        await WaitUntil(() => File.ReadAllText(active) != originalSlot && !File.Exists(pendingFile), "activation by the restarted Workbench");
        var updatedSlot = File.ReadAllText(active);
        var updatedPath = Path.Combine(root, "versions", updatedSlot, UpdateInstallation.Executable);
        try
        {
            await WaitUntil(() => (restarted = FindWorkbench(updatedPath)) != null, "the new Workbench");
            Assert.Equal(expectedVersion, System.Reflection.AssemblyName.GetAssemblyName(updatedPath).Version);
            Assert.Equal(originalHash, Hash(originalExe));
            Assert.Equal(originalSettings, Hash(settings));
            Assert.Equal(originalLayout, Hash(layout));
            Assert.DoesNotContain(draftMarker, File.ReadAllText(layout));
            Assert.Equal(originalEditorCount, InstalledWorkbenchInput.VisibleEdits(restarted!.MainWindowHandle).Count);
            Assert.Equal(originalSlot, File.ReadAllText(Path.Combine(root, updatedSlot + ".previous")));
            Assert.Contains("Update completed successfully.", TryReadLog(onovaStorage));
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(root)!, "onova-restart.log"), TryReadLog(onovaStorage));
            Assert.Throws<IOException>(() => UpdateInstallation.Open(Path.GetDirectoryName(updatedPath)!));
        }
        finally
        {
            restarted ??= FindWorkbench(updatedPath);
            if (restarted != null) using (restarted) await Close(restarted);
        }

        await WaitUntil(() => !UpdaterRunning(onovaStorage));
        RunManager(manage, "RestorePrevious", root);
        Assert.Equal(originalSlot, File.ReadAllText(active));
        using (var restored = await Launch(manage, root, originalExe))
            await Close(restored);

        CheckInterruptedActivationKeepsRollback(manage, Path.Combine(Path.GetDirectoryName(root)!, "activation"), originalDirectory);
    }

    private static void CheckInterruptedActivationKeepsRollback(string manage, string installationRoot, string verifiedDirectory)
    {
        var a = Guid.NewGuid().ToString("N");
        var b = Guid.NewGuid().ToString("N");
        var c = Guid.NewGuid().ToString("N");
        var versions = Path.Combine(installationRoot, "versions");
        var activeFile = Path.Combine(installationRoot, UpdateInstallation.ActiveName);
        var originalFiles = UpdateInstallation.FilesIn(verifiedDirectory).ToArray();
        var hashes = originalFiles.ToDictionary(file => file.Substring(verifiedDirectory.Length + 1).Replace('\\', '/'), Hash);
        foreach (var slot in new[] { a, b, c })
        {
            var destination = Path.Combine(versions, slot);
            foreach (var file in originalFiles)
            {
                var path = Path.Combine(destination, file.Substring(verifiedDirectory.Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.Copy(file, path);
            }
        }
        // Exercise the legacy rollback pointer with the current maintenance script.
        File.WriteAllText(activeFile, b);
        File.WriteAllText(Path.Combine(installationRoot, "previous.txt"), a);
        RunManager(manage, "RestorePrevious", installationRoot);
        Assert.Equal(a, File.ReadAllText(activeFile));

        void Prepare(string current, string next)
        {
            using var installation = UpdateInstallation.Open(Path.Combine(versions, current))!;
            installation.SetPending(new PendingRelease
            {
                Slot = next, Version = typeof(UpdateInstallation).Assembly.GetName().Version!.ToString(), Files = hashes
            });
        }
        Prepare(a, b);
        using (var starting = UpdateInstallation.Open(Path.Combine(versions, b))!)
            starting.AcceptStartedRelease();
        Assert.Equal(b, File.ReadAllText(activeFile));
        Assert.Equal(a, File.ReadAllText(Path.Combine(installationRoot, b + ".previous")));

        Prepare(b, c);
        using (var starting = UpdateInstallation.Open(Path.Combine(versions, c))!)
        {
            using var blockReplace = File.Open(activeFile, FileMode.Open, FileAccess.Read, FileShare.Read);
            Assert.Throws<IOException>(starting.AcceptStartedRelease);
            Assert.Equal(b, starting.ReadActiveSlot());
            Assert.Equal(b, File.ReadAllText(Path.Combine(installationRoot, c + ".previous")));
        }
        RunManager(manage, "Recover", installationRoot);
        Assert.Equal(b, File.ReadAllText(activeFile));
        Assert.Equal(a, File.ReadAllText(Path.Combine(installationRoot, b + ".previous")));
        RunManager(manage, "Prune", installationRoot, a, expectedError: "inactive, unretained release slot");
        Assert.True(File.Exists(Path.Combine(versions, a, UpdateInstallation.Executable)));

        Prepare(b, c);
        using (var starting = UpdateInstallation.Open(Path.Combine(versions, c))!)
            starting.AcceptStartedRelease();
        Assert.Equal(c, File.ReadAllText(activeFile));
        RunManager(manage, "Prune", installationRoot, b, expectedError: "inactive, unretained release slot");
        RunManager(manage, "RestorePrevious", installationRoot);
        Assert.Equal(b, File.ReadAllText(activeFile));
        RunManager(manage, "RestorePrevious", installationRoot);
        Assert.Equal(a, File.ReadAllText(activeFile));
    }

    private static string Required(string name) => Environment.GetEnvironmentVariable(name)
        ?? throw new InvalidOperationException("Configure " + name + " for the isolated distribution trial.");

    private static string Hash(string path)
    {
        using var input = File.OpenRead(path);
        return UpdateInstallation.Digest(input);
    }

    private static async Task<Process> Launch(string manager, string root, string expectedExecutable)
    {
        RunManager(manager, "Launch", root);
        Process? installed = null;
        await WaitUntil(() => (installed = FindWorkbench(expectedExecutable)) != null, "stable launcher to start the expected release");
        return installed!;
    }

    private static async Task<IntPtr> WaitForDialog(Process owner, string titleKey)
    {
        IntPtr dialog = IntPtr.Zero;
        await WaitUntil(() => (dialog = InstalledWorkbenchInput.FindDialog(owner, T(titleKey))) != IntPtr.Zero, T(titleKey));
        return dialog;
    }

    private static bool HasWorkbench(Process process)
    {
        process.Refresh();
        return !process.HasExited && process.MainWindowHandle != IntPtr.Zero
            && process.MainWindowTitle == MyWHMS.WinForms.Views.ShellText.T("Title");
    }

    private static Process? FindWorkbench(string executable)
    {
        Process? found = null;
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(executable)))
        {
            try
            {
                if (found == null && HasWorkbench(process) && string.Equals(process.MainModule?.FileName, executable,
                    StringComparison.OrdinalIgnoreCase))
                {
                    // Keep a process handle so .NET Framework can read ExitCode after this child has exited.
                    _ = process.Handle;
                    found = process;
                    continue;
                }
            }
            catch (System.ComponentModel.Win32Exception) { }
            catch (InvalidOperationException) { }
            process.Dispose();
        }
        return found;
    }

    private static bool UpdaterRunning(string storage)
    {
        var processes = Process.GetProcessesByName(Path.GetFileName(storage) + ".Updater");
        foreach (var process in processes) process.Dispose();
        return processes.Length != 0;
    }

    private static string TryReadLog(string storage)
    {
        try
        {
            using var stream = File.Open(Path.Combine(storage, "Log.txt"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
        catch (IOException) { return ""; }
    }

    private static async Task Close(Process process)
    {
        process.Refresh();
        if (process.HasExited) return;
        Assert.True(process.CloseMainWindow());
        await WaitUntil(() => process.HasExited);
        Assert.Equal(0, process.ExitCode);
    }

    private static async Task WaitUntil(Func<bool> condition, string description = "the packaged application or updater")
    {
        for (int i = 0; i < 200; i++)
        {
            if (condition()) return;
            await Task.Delay(100);
        }
        Assert.Fail("Timed out waiting for " + description + ".");
    }

    private static void RunManager(string script, string action, string root, string? slot = null, string? expectedError = null)
    {
        var args = $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\" -Action {action} -InstallRoot \"{root}\"";
        if (slot != null) args += " -Slot " + slot;
        using var process = Process.Start(new ProcessStartInfo("powershell.exe",
            args)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        })!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        Assert.True(process.WaitForExit(15000));
        var message = action + ": " + output.GetAwaiter().GetResult() + error.GetAwaiter().GetResult();
        if (expectedError == null) Assert.True(process.ExitCode == 0, message);
        else
        {
            Assert.NotEqual(0, process.ExitCode);
            Assert.Contains(expectedError, message);
        }
    }
}
