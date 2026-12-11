using System;
using System.IO;
using System.Security;
using System.Text;

namespace MyWHMS.WinForms.Bootstrap;

internal sealed class UiLanguagePreferenceStore
{
    internal const string Vietnamese = "vi-VN";
    internal const string English = "en-US";
    internal const string FileName = "ui-language.txt";
    private const int MaximumBytes = 64;
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private readonly string? directory;

    internal UiLanguagePreferenceStore(string? directory)
    {
        if (!string.IsNullOrWhiteSpace(directory) && Path.IsPathRooted(directory) &&
            Path.GetPathRoot(directory)?.Length > 2)
            this.directory = directory;
    }

    internal bool IsAvailable => directory != null;
    internal static bool IsSupported(string token) => token is Vietnamese or English;

    internal string Load(out bool recovered)
    {
        recovered = directory == null;
        if (directory == null) return Vietnamese;

        try
        {
            using var stream = new FileStream(Path.Combine(directory, FileName), FileMode.Open, FileAccess.Read,
                FileShare.Read | FileShare.Delete);
            var bytes = new byte[MaximumBytes + 1];
            int length = 0;
            while (length < bytes.Length)
            {
                var read = stream.Read(bytes, length, bytes.Length - length);
                if (read == 0) break;
                length += read;
            }

            if (length <= MaximumBytes)
            {
                int offset = length >= 3 && bytes[0] == 0xef && bytes[1] == 0xbb && bytes[2] == 0xbf ? 3 : 0;
                var token = Utf8.GetString(bytes, offset, length - offset);
                if (token.EndsWith("\r\n", StringComparison.Ordinal))
                    token = token.Substring(0, token.Length - 2);
                else if (token.EndsWith("\n", StringComparison.Ordinal))
                    token = token.Substring(0, token.Length - 1);
                if (IsSupported(token)) return token;
            }
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return Vietnamese;
        }
        catch (Exception error) when (IsStorageError(error)) { }

        recovered = true;
        return Vietnamese;
    }

    internal bool TrySave(string token)
    {
        if (directory == null || !IsSupported(token)) return false;
        var destination = Path.Combine(directory, FileName);
        var temporary = Path.Combine(directory, $".ui-language-{Guid.NewGuid():N}.tmp");
        bool ownsTemporary = false;
        try
        {
            Directory.CreateDirectory(directory);
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                ownsTemporary = true;
                var bytes = Utf8.GetBytes(token);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(destination))
                File.Replace(temporary, destination, null);
            else
            {
                try { File.Move(temporary, destination); }
                catch (IOException) when (File.Exists(destination))
                {
                    // Another instance created the preference after the existence check.
                    File.Replace(temporary, destination, null);
                }
            }
            ownsTemporary = false;
            return true;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            return false;
        }
        finally
        {
            if (ownsTemporary)
            {
                try { File.Delete(temporary); }
                catch (Exception error) when (IsStorageError(error)) { }
            }
        }
    }

    private static bool IsStorageError(Exception error) =>
        error is IOException or UnauthorizedAccessException or SecurityException or ArgumentException or NotSupportedException;
}
