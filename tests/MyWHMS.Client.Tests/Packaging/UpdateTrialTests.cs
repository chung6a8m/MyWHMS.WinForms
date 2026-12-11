using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MyWHMS.WinForms.Bootstrap;
using Xunit;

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
        var active = Path.Combine(root, "active.txt");
        var pendingFile = Path.Combine(root, "pending.json");
        var originalSlot = File.ReadAllText(active);
        var originalDirectory = Path.Combine(root, "versions", originalSlot);
        var originalExe = Path.Combine(originalDirectory, UpdateInstallation.Executable);
        var originalHash = Hash(originalExe);
        var settings = Path.Combine(userData, "client.settings.json");
        Directory.CreateDirectory(userData);
        File.WriteAllText(settings, "{\"Server\":{\"BaseUrl\":null}}");
        var originalSettings = Hash(settings);
        var layout = Path.Combine(userData, "catalogue.layout.json");

        using (var installed = Start(originalExe))
        {
            try { await WaitUntil(() => HasWorkbench(installed)); }
            finally { await Close(installed); }
        }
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

        string updatedPath;
        Version expectedVersion;
        using (var installation = UpdateInstallation.Open(originalDirectory)!)
        using (var updater = new OnovaApplicationUpdater(installation, userData))
        {
            var release = await updater.CheckAsync(CancellationToken.None);
            Assert.NotNull(release);
            expectedVersion = release.Version;
            await updater.PrepareAsync(release, CancellationToken.None);
            updater.LaunchPrepared();
            updatedPath = Path.Combine(root, "versions", installation.ReadPending()!.Slot!, UpdateInstallation.Executable);
        }
        Process? restarted = null;
        try
        {
            await WaitUntil(() => File.ReadAllText(active) != originalSlot && !File.Exists(pendingFile));
            await WaitUntil(() => (restarted = FindWorkbench(updatedPath)) != null);
            Assert.Equal(expectedVersion, System.Reflection.AssemblyName.GetAssemblyName(updatedPath).Version);
            Assert.Equal(originalHash, Hash(originalExe));
            Assert.Equal(originalSettings, Hash(settings));
            Assert.Equal(originalLayout, Hash(layout));
            Assert.Equal(originalSlot, File.ReadAllText(Path.Combine(root, "previous.txt")));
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
        using var restored = Start(originalExe);
        try { await WaitUntil(() => HasWorkbench(restored)); }
        finally { await Close(restored); }
    }

    private static string Required(string name) => Environment.GetEnvironmentVariable(name)
        ?? throw new InvalidOperationException("Configure " + name + " for the isolated distribution trial.");

    private static string Hash(string path)
    {
        using var input = File.OpenRead(path);
        return UpdateInstallation.Digest(input);
    }

    private static Process Start(string path) => Process.Start(new ProcessStartInfo(path)
    {
        UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path)!
    })!;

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

    private static async Task WaitUntil(Func<bool> condition)
    {
        for (int i = 0; i < 200; i++)
        {
            if (condition()) return;
            await Task.Delay(100);
        }
        Assert.Fail("Timed out waiting for the packaged application or updater.");
    }

    private static void RunManager(string script, string action, string root)
    {
        using var process = Process.Start(new ProcessStartInfo("powershell.exe",
            $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\" -Action {action} -InstallRoot \"{root}\"")
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        })!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        Assert.True(process.WaitForExit(15000));
        Assert.True(process.ExitCode == 0, action + ": " + output.GetAwaiter().GetResult() + error.GetAwaiter().GetResult());
    }
}
