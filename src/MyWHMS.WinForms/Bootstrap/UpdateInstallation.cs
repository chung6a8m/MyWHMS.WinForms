using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MyWHMS.WinForms.Bootstrap;

internal sealed class UpdateInstallation : IDisposable
{
    internal const string Product = "MyWHMS.WinForms";
    internal const string Executable = Product + ".exe";
    internal const string BackendRevision = "4609ccafcf424718c17a11169769c552f1392ed1";
    internal const string ActiveName = "active.txt";
    internal const string PendingName = "pending.json";
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private readonly FileStream lease;
    private readonly string slot;
    private PendingRelease? startingRelease;

    private UpdateInstallation(string root, string slot, FileStream lease)
    {
        Root = root;
        this.slot = slot;
        this.lease = lease;
    }

    internal string Root { get; }
    internal string Versions => Path.Combine(Root, "versions");
    private string InstallationId => Digest(Utf8.GetBytes(Root.ToUpperInvariant())).Substring(0, 16);
    internal string OnovaName => Product + "-" + InstallationId;

    internal bool IsStartingUpdate => startingRelease != null;

    internal string GetUserDataDirectory(string defaultDirectory)
    {
        var defaultInstall = Path.Combine(Path.GetDirectoryName(defaultDirectory)!, "Programs", Product);
        return Root.Equals(defaultInstall, StringComparison.OrdinalIgnoreCase)
            ? defaultDirectory : Path.Combine(defaultDirectory, "Installations", InstallationId);
    }

    internal static UpdateInstallation? Open(string applicationDirectory)
    {
        var path = new DirectoryInfo(applicationDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var versions = path.Parent;
        var root = versions?.Parent;
        if (!IsSlot(path.Name) || versions?.Name != "versions" || root == null
            || !(File.Exists(Path.Combine(root.FullName, ActiveName)) || File.Exists(Path.Combine(root.FullName, "instance.lock"))))
            return null;

        CheckPath(path.FullName);
        var lockPath = Path.Combine(root.FullName, "instance.lock");
        CheckPath(lockPath);
        var installation = new UpdateInstallation(root.FullName, path.Name, OpenLease(lockPath, path.Name));
        try
        {
            var active = installation.ReadActiveSlot();
            var pending = installation.ReadPending();
            if (path.Name == active && (pending == null || pending.Slot == active))
            {
                if (pending != null) installation.TryClearCommittedPending();
            }
            else if (pending?.Slot == path.Name)
            {
                VerifiedUpdatePackage.VerifyInstalled(path.FullName, pending);
                installation.startingRelease = pending;
            }
            else
            {
                throw new InvalidOperationException("Use the managed launcher or recover the previous release.");
            }
            return installation;
        }
        catch
        {
            installation.Dispose();
            throw;
        }
    }

    private static FileStream OpenLease(string path, string requestedSlot)
    {
        var root = Path.GetDirectoryName(path)!;
        for (int attempt = 0; ; attempt++)
        {
            try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException error) when (attempt < 20 && (error.HResult & 0xffff) == 32
                && PendingTarget(root) == requestedSlot)
            {
                // The updater can start the new EXE just before the old process releases its lease.
                System.Threading.Thread.Sleep(100);
            }
        }
    }

    private static string? PendingTarget(string root)
    {
        var pendingPath = Path.Combine(root, PendingName);
        CheckPath(pendingPath);
        return File.Exists(pendingPath)
            ? JsonSerializer.Deserialize<PendingRelease>(ReadText(pendingPath, 128 * 1024))?.Slot : null;
    }

    internal string ReadActiveSlot()
    {
        var slotPath = Path.Combine(Root, ActiveName);
        CheckPath(slotPath);
        var value = ReadText(slotPath, 64);
        return IsSlot(value) ? value : throw new InvalidDataException("Invalid release pointer.");
    }

    internal void EnsureCanPrepare()
    {
        if (IsStartingUpdate)
            throw new InvalidOperationException("An update is pending.");
        var pending = ReadPending();
        if (pending != null && (pending.Slot != slot || !TryClearCommittedPending()))
            throw new InvalidOperationException("Resolve the pending update before preparing another release.");
        // Preserve active and rollback versions. The recovery tool can retire older slots.
        if (Directory.EnumerateDirectories(Versions).Count() >= 5)
            throw new InvalidOperationException("Retire inactive release directories before updating.");
    }

    internal PendingRelease? ReadPending()
    {
        var path = Path.Combine(Root, PendingName);
        CheckPath(path);
        if (!File.Exists(path)) return null;
        var pending = JsonSerializer.Deserialize<PendingRelease>(ReadText(path, 128 * 1024));
        if (pending == null || !IsSlot(pending.Slot) || pending.Version == null
            || pending.Files == null || pending.Files.Count == 0)
            throw new InvalidDataException("Invalid pending release.");
        return pending;
    }

    internal void SetPending(PendingRelease pending) =>
        WriteAtomic(PendingName, JsonSerializer.Serialize(pending));

    internal void ClearPending() => File.Delete(Path.Combine(Root, PendingName));

    internal void AcceptStartedRelease()
    {
        if (startingRelease == null) return;
        // Publish the candidate's rollback link first. The active slot selects which link is live.
        // A failed active-pointer replacement leaves the old slot and its rollback link selected.
        WriteAtomic(slot + ".previous", ReadActiveSlot());
        WriteAtomic(ActiveName, slot);
        startingRelease = null;
        TryClearCommittedPending();
    }

    private bool TryClearCommittedPending()
    {
        // Once committed, marker cleanup is best effort on launch and retried before another update.
        try { ClearPending(); return true; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private void WriteAtomic(string name, string contents)
    {
        var destination = Path.Combine(Root, name);
        CheckPath(destination);
        var temporary = Path.Combine(Root, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var bytes = Utf8.GetBytes(contents);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            // Both paths share a directory. Rename over the pointer without a delete-then-move fallback.
            const uint replaceExisting = 1;
            if (!MoveFileExW(temporary, destination, replaceExisting))
                throw new IOException("Could not publish release metadata.", new Win32Exception(Marshal.GetLastWin32Error()));
        }
        finally { File.Delete(temporary); }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool MoveFileExW(string existingPath, string newPath, uint flags);

    internal static bool IsSlot(string? value) =>
        Guid.TryParseExact(value, "N", out var id) && id.ToString("N") == value;

    internal static void CheckPath(string path)
    {
        for (string? cursor = Path.GetFullPath(path); cursor != null; cursor = Path.GetDirectoryName(cursor))
        {
            try
            {
                if ((File.GetAttributes(cursor) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Managed update paths must be local directories without reparse points.");
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
    }

    internal static IEnumerable<string> FilesIn(string directory)
    {
        foreach (var entry in Directory.EnumerateFileSystemEntries(directory))
        {
            var attributes = File.GetAttributes(entry);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Managed releases may not contain reparse points.");
            if ((attributes & FileAttributes.Directory) != 0)
            {
                foreach (var file in FilesIn(entry)) yield return file;
            }
            else yield return entry;
        }
    }

    internal static string ReadText(string path, int limit)
    {
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (input.Length > limit) throw new InvalidDataException("Release metadata exceeds its limit.");
        using var reader = new StreamReader(input, Utf8);
        return reader.ReadToEnd();
    }

    internal static string Digest(Stream input)
    {
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
    }

    private static string Digest(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        return Digest(stream);
    }

    public void Dispose() => lease.Dispose();
}

internal sealed class PendingRelease
{
    public string? Slot { get; set; }
    public string? Version { get; set; }
    public Dictionary<string, string>? Files { get; set; }
}
