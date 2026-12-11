using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using MyWHMS.WinForms.Bootstrap;
using Xunit;

namespace MyWHMS.Client.Tests.Packaging;

internal sealed class PackageProbeHarness : IDisposable
{
    internal const string SecretSentinel = "WF00_SYNTHETIC_PRIVATE_VALUE_DO_NOT_REPORT_4B725F";
    internal const string SecretVariable = "MYWHMS_PACKAGE_PROBE_SECRET";
    private const int LaunchTimeoutMilliseconds = 15000;
    private const int DrainTimeoutMilliseconds = 2000;
    private readonly List<string> ownedClones = new List<string>();

    internal PackageProbeHarness(string scenario)
    {
        Assert.True(Environment.OSVersion.Platform == PlatformID.Win32NT,
            "PackageProbe requires a real Windows .NET Framework process; it is not a portable Unit test.");
        PackageDirectory = ReadRequiredDirectory("MYWHMS_PACKAGE_DIRECTORY");
        var resultsDirectory = ReadRequiredDirectory("MYWHMS_TEST_RESULTS_DIRECTORY");
        Assert.False(IsWithin(resultsDirectory, PackageDirectory) || IsWithin(PackageDirectory, resultsDirectory),
            "Package and results directories must be separate; no report may be written into the staged binaries.");
        ResultsDirectory = Path.Combine(resultsDirectory, "probes", scenario + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(ResultsDirectory);
        WorkingDirectory = Path.Combine(ResultsDirectory, "empty cwd");
        Directory.CreateDirectory(WorkingDirectory);
        ReportPath = Path.Combine(ResultsDirectory, "probe report.txt");
    }

    internal string PackageDirectory { get; }
    internal string ResultsDirectory { get; }
    internal string WorkingDirectory { get; }
    internal string ReportPath { get; }

    internal string ClonePackage()
    {
        var clone = Path.Combine(ResultsDirectory, "clone with spaces");
        Assert.False(Directory.Exists(clone), "The disposable clone must start in a new owned directory.");
        Directory.CreateDirectory(clone);
        ownedClones.Add(clone);
        foreach (var relativePath in EnumerateFiles(PackageDirectory))
        {
            var destination = Path.Combine(clone, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(Path.Combine(PackageDirectory, relativePath), destination, overwrite: false);
        }

        return clone;
    }

    internal LaunchResult Launch(string packageDirectory, params string[] arguments)
    {
        var store = UiLanguageStartup.UserStore();
        var uiCulture = store.Load(out bool recovered);
        var executable = Path.Combine(packageDirectory, "MyWHMS.WinForms.exe");
        Assert.True(File.Exists(executable), "The explicitly staged application executable is required.");
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            Arguments = string.Join(" ", arguments.Select(QuoteArgument)),
            WorkingDirectory = WorkingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardErrorEncoding = Encoding.UTF8
        };
        // Change only the child environment. Never read, enumerate or persist the host environment.
        startInfo.EnvironmentVariables[SecretVariable] = SecretSentinel;
        var stdout = new BoundedCapture();
        var stderr = new BoundedCapture();
        using (var process = new Process { StartInfo = startInfo })
        {
            var startedAt = DateTimeOffset.UtcNow;
            var elapsed = Stopwatch.StartNew();
            Assert.True(process.Start(), "The staged executable could not be launched.");
            var stdoutTask = stdout.ReadAsync(process.StandardOutput);
            var stderrTask = stderr.ReadAsync(process.StandardError);
            var windowObserved = false;
            var exited = false;
            while (elapsed.ElapsedMilliseconds < LaunchTimeoutMilliseconds)
            {
                ObserveWindow(process, ref windowObserved);
                if (process.WaitForExit(25))
                {
                    exited = true;
                    break;
                }
            }

            var timedOut = !exited;
            if (timedOut)
            {
                // Only the process created by this launch is eligible for termination.
                try
                {
                    process.Kill();
                }
                catch (InvalidOperationException)
                {
                    // It exited between the last bounded wait and Kill.
                }

                exited = process.WaitForExit(DrainTimeoutMilliseconds);
            }

            var captureComplete = Task.WaitAll(new[] { stdoutTask, stderrTask }, DrainTimeoutMilliseconds);
            if (!captureComplete)
            {
                process.StandardOutput.Dispose();
                process.StandardError.Dispose();
            }

            elapsed.Stop();
            var result = new LaunchResult(
                exited ? process.ExitCode : (int?)null,
                timedOut,
                windowObserved,
                captureComplete && stdout.CompletedWithoutError && stderr.CompletedWithoutError,
                stdout.SecretObserved || stderr.SecretObserved,
                stdout.TotalCharacters,
                stderr.TotalCharacters,
                uiCulture);

            var cultureAfter = store.Load(out bool recoveredAfter);

            // Unrecognized console text is redacted as a whole, including partial/truncated lines.
            // The counters and process outcome remain useful even for an unexpected runtime error.
            File.WriteAllText(Path.Combine(ResultsDirectory, "stdout.txt"), stdout.SanitizedText(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(ResultsDirectory, "stderr.txt"), stderr.SanitizedText(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(ResultsDirectory, "launch.json"), JsonSerializer.Serialize(new
            {
                schemaVersion = 1,
                utc = startedAt,
                executable = executable,
                executableSha256 = HashFile(executable),
                workingDirectory = WorkingDirectory,
                timeoutMilliseconds = LaunchTimeoutMilliseconds,
                elapsedMilliseconds = elapsed.ElapsedMilliseconds,
                exitCode = result.ExitCode,
                timedOut = result.TimedOut,
                windowObserved = result.WindowObserved,
                captureComplete = result.CaptureComplete,
                syntheticSecretObserved = result.SecretObserved,
                stdoutCharacters = stdout.TotalCharacters,
                stderrCharacters = stderr.TotalCharacters,
                stdoutTruncated = stdout.Truncated,
                stderrTruncated = stderr.Truncated,
                expectedUiCulture = uiCulture,
                preferenceRecovered = recovered,
                preferenceChanged = cultureAfter != uiCulture || recoveredAfter != recovered,
                os = Environment.OSVersion.VersionString,
                testProcessArchitecture = Environment.Is64BitProcess ? "X64" : "X86",
                frameworkRuntime = Environment.Version.ToString()
            }, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            Assert.True(cultureAfter == uiCulture && recoveredAfter == recovered,
                "The Windows user language preference changed during the launch.");
            return result;
        }
    }

    internal static void AssertBoundedDiagnosticExit(LaunchResult result)
    {
        Assert.False(result.TimedOut, "The diagnostic process exceeded the 15-second timeout.");
        Assert.NotNull(result.ExitCode);
        Assert.False(result.WindowObserved, "Diagnostic or invalid-argument startup opened a top-level window.");
        Assert.True(result.CaptureComplete, "The bounded stdout/stderr capture did not finish cleanly.");
        Assert.False(result.SecretObserved, "A synthetic configuration/environment secret reached stdout or stderr.");
    }

    internal Dictionary<string, string> ReadReport()
    {
        Assert.True(File.Exists(ReportPath), "A successful diagnostic launch must produce its explicit report.");
        Assert.InRange(new FileInfo(ReportPath).Length, 1L, 128L * 1024);
        var text = File.ReadAllText(ReportPath, Encoding.UTF8);
        var secretObserved = text.Contains(SecretSentinel) || text.Contains(SecretVariable);
        if (secretObserved)
        {
            // Preserve detection evidence without leaving even the synthetic secret in a receipt.
            File.WriteAllText(ReportPath, "[report redacted: synthetic secret detected]\n", new UTF8Encoding(false));
        }

        Assert.False(secretObserved, "The diagnostic report contains a synthetic secret or environment variable.");
        var report = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = line.IndexOf('=');
            Assert.True(separator > 0, "Each diagnostic report line must have a nonempty key and an '=' separator.");
            var key = line.Substring(0, separator);
            Assert.False(report.ContainsKey(key), "The diagnostic report must not contain duplicate keys.");
            report.Add(key, line.Substring(separator + 1));
        }

        return report;
    }

    internal static string[] EnumerateFiles(string directory)
    {
        var paths = new List<string>();
        AddFiles(new DirectoryInfo(directory), string.Empty, paths);
        return paths.OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    internal static string[] Snapshot(string directory)
    {
        return EnumerateFiles(directory)
            .Select(relativePath => relativePath.Replace('\\', '/') + "=" + HashFile(Path.Combine(directory, relativePath)))
            .ToArray();
    }

    internal static string HashFile(string filePath)
    {
        using (var algorithm = SHA256.Create())
        using (var stream = File.OpenRead(filePath))
        {
            return BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-", string.Empty).ToLowerInvariant();
        }
    }

    public void Dispose()
    {
        foreach (var clone in ownedClones)
        {
            Assert.True(IsWithin(clone, ResultsDirectory) && !IsWithin(PackageDirectory, clone),
                "Cleanup is restricted to the exact disposable clone created by this test.");
            // Reject links before recursive deletion; never follow a newly introduced junction.
            EnumerateFiles(clone);
            Directory.Delete(clone, recursive: true);
        }
    }

    private static string ReadRequiredDirectory(string variableName)
    {
        var value = Environment.GetEnvironmentVariable(variableName);
        Assert.False(string.IsNullOrWhiteSpace(value),
            variableName + " must be explicitly supplied by Test-Client.ps1; there is no bin or working-directory fallback.");
        Assert.True(Path.IsPathRooted(value!), variableName + " must be an absolute path.");
        var directory = Path.GetFullPath(value!);
        Assert.True(Directory.Exists(directory), variableName + " must identify an existing directory.");
        Assert.False((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0,
            "Package/results roots must not be reparse points.");
        return directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static bool IsWithin(string candidate, string directory)
    {
        return string.Equals(candidate, directory, StringComparison.OrdinalIgnoreCase)
            || candidate.StartsWith(directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static void AddFiles(DirectoryInfo directory, string relativeDirectory, List<string> paths)
    {
        Assert.False((directory.Attributes & FileAttributes.ReparsePoint) != 0,
            "A staged/disposable package may not contain directory reparse points.");
        foreach (var file in directory.GetFiles())
        {
            Assert.False((file.Attributes & FileAttributes.ReparsePoint) != 0,
                "A staged/disposable package may not contain file reparse points.");
            paths.Add(Path.Combine(relativeDirectory, file.Name));
        }

        foreach (var child in directory.GetDirectories())
        {
            AddFiles(child, Path.Combine(relativeDirectory, child.Name), paths);
        }
    }

    private static void ObserveWindow(Process process, ref bool windowObserved)
    {
        try
        {
            process.Refresh();
            windowObserved |= process.MainWindowHandle != IntPtr.Zero;
        }
        catch (InvalidOperationException)
        {
            // A fast diagnostic exit can win the window-observation race.
        }
    }

    private static string QuoteArgument(string value)
    {
        // ProcessStartInfo.ArgumentList is unavailable on net48. Quote according to the
        // Windows command-line backslash/quote rules, including a trailing backslash.
        var quoted = new StringBuilder("\"");
        var slashes = 0;
        foreach (var character in value)
        {
            if (character == '\\')
            {
                slashes++;
                continue;
            }

            quoted.Append('\\', character == '"' ? slashes * 2 + 1 : slashes);
            quoted.Append(character);
            slashes = 0;
        }

        return quoted.Append('\\', slashes * 2).Append('"').ToString();
    }

    internal sealed class LaunchResult
    {
        internal LaunchResult(int? exitCode, bool timedOut, bool windowObserved, bool captureComplete,
            bool secretObserved, long stdoutCharacters, long stderrCharacters, string uiCulture)
        {
            ExitCode = exitCode;
            TimedOut = timedOut;
            WindowObserved = windowObserved;
            CaptureComplete = captureComplete;
            SecretObserved = secretObserved;
            StdoutCharacters = stdoutCharacters;
            StderrCharacters = stderrCharacters;
            UiCulture = uiCulture;
        }

        internal int? ExitCode { get; }
        internal bool TimedOut { get; }
        internal bool WindowObserved { get; }
        internal bool CaptureComplete { get; }
        internal bool SecretObserved { get; }
        internal long StdoutCharacters { get; }
        internal long StderrCharacters { get; }
        internal string UiCulture { get; }
    }

    private sealed class BoundedCapture
    {
        private const int MaximumCharacters = 16 * 1024;
        private static readonly string[] SafeDiagnosticMessages =
        [
            "Tham số khởi động không hợp lệ. Dùng: MyWHMS.WinForms.exe --probe-output <đường-dẫn-tệp>.",
            "Không thể hoàn tất kiểm tra ứng dụng. Kiểm tra các tệp phụ thuộc và quyền ghi tệp báo cáo.",
            "Không thể khởi động ứng dụng. Kiểm tra các tệp cài đặt, cấu hình và quyền ghi thư mục dữ liệu người dùng.",
            "Invalid startup arguments. Usage: MyWHMS.WinForms.exe --probe-output <file-path>.",
            "The application check could not finish. Check the required files and write permissions for the report.",
            "The application could not start. Check the installation files, configuration and write permissions for the user data folder."
        ];
        private readonly object gate = new object();
        private readonly StringBuilder captured = new StringBuilder();
        private string tail = string.Empty;
        private long totalCharacters;
        private bool secretObserved;
        private bool completedWithoutError;

        internal long TotalCharacters { get { lock (gate) { return totalCharacters; } } }
        internal bool Truncated { get { lock (gate) { return totalCharacters > MaximumCharacters; } } }
        internal bool SecretObserved { get { lock (gate) { return secretObserved; } } }
        internal bool CompletedWithoutError { get { lock (gate) { return completedWithoutError; } } }

        internal async Task ReadAsync(StreamReader reader)
        {
            try
            {
                var buffer = new char[2048];
                int read;
                while ((read = await reader.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
                {
                    lock (gate)
                    {
                        var scanned = tail + new string(buffer, 0, read);
                        secretObserved |= scanned.Contains(SecretSentinel) || scanned.Contains(SecretVariable);
                        var tailLength = Math.Min(scanned.Length, Math.Max(SecretSentinel.Length, SecretVariable.Length) - 1);
                        tail = scanned.Substring(scanned.Length - tailLength);
                        totalCharacters += read;
                        captured.Append(buffer, 0, Math.Min(read, MaximumCharacters - captured.Length));
                    }
                }

                lock (gate) { completedWithoutError = true; }
            }
            catch (IOException)
            {
                // The caller marks a capture failure; no exception body or private text is retained.
            }
            catch (ObjectDisposedException)
            {
                // A bounded-drain timeout closes the owned pipe.
            }
        }

        internal string SanitizedText()
        {
            lock (gate)
            {
                if (captured.Length == 0)
                {
                    return string.Empty;
                }

                var content = captured.ToString().TrimEnd('\r', '\n');
                if (totalCharacters <= MaximumCharacters && SafeDiagnosticMessages.Contains(content, StringComparer.Ordinal))
                {
                    return content + "\n";
                }

                // Only these fixed public diagnostic messages have a trusted schema. Redact all
                // other content rather than guessing which environment/exception values are safe.
                return "[diagnostic text redacted; capturedCharacters="
                    + captured.Length.ToString(CultureInfo.InvariantCulture)
                    + "; totalCharacters=" + totalCharacters.ToString(CultureInfo.InvariantCulture)
                    + "; truncated=" + (totalCharacters > MaximumCharacters ? "true" : "false")
                    + "; syntheticSecretObserved=" + (secretObserved ? "true" : "false") + "]\n";
            }
        }
    }
}
