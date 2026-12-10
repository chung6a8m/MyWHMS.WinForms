using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace MyWHMS.Client.Tests.Packaging;

[Trait("Suite", "PackageProbe")]
public sealed class PackageProbeTests
{
    private static readonly string[] RequiredAssemblies =
    [
        "Krypton.Toolkit", "Krypton.Navigator", "Krypton.Docking", "Krypton.Ribbon", "Krypton.Workspace",
        "Krypton.Interop", "Krypton.Resources", "System.Resources.Extensions",
        "CommunityToolkit.Mvvm", "Microsoft.Extensions.DependencyInjection",
        "Microsoft.Extensions.Configuration", "Microsoft.Extensions.Configuration.Json",
        "Serilog", "Serilog.Sinks.File", "MediatR", "FluentValidation",
        "MiniExcel", "MiniExcel.Core", "MiniExcel.Csv", "MiniExcel.OpenXml", "Onova", "KGySoft.CoreLibraries"
    ];

    [Fact]
    public void Stage_HasCoherentManifestConfigurationAndNoUserState()
    {
        using (var run = new PackageProbeHarness("stage-content"))
        {
            var files = PackageProbeHarness.EnumerateFiles(run.PackageDirectory);
            foreach (var required in new[] { "MyWHMS.WinForms.exe", "MyWHMS.WinForms.exe.config", "appsettings.json", "mywhms-package.json" }
                .Concat(RequiredAssemblies.Select(name => name + ".dll")))
            {
                Assert.Contains(required, files, StringComparer.OrdinalIgnoreCase);
            }

            var directories = Directory.GetDirectories(run.PackageDirectory, "*", SearchOption.AllDirectories)
                .Select(path => path.Substring(run.PackageDirectory.Length + 1));
            foreach (var relativePath in files.Concat(directories))
            {
                Assert.False(IsUserStateOrSecretPath(relativePath),
                    "The binary stage contains a forbidden user-state, log or secret file.");
            }

            var manifestPath = Path.Combine(run.PackageDirectory, "mywhms-package.json");
            Assert.InRange(new FileInfo(manifestPath).Length, 1L, 1024L * 1024);
            using (var manifest = JsonDocument.Parse(File.ReadAllText(manifestPath, Encoding.UTF8)))
            {
                var root = manifest.RootElement;
                Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
                Assert.True(Guid.TryParseExact(root.GetProperty("buildId").GetString(), "N", out _));
                Assert.Matches("^[0-9a-fA-F]{40}$", root.GetProperty("sourceSha").GetString()!);
                Assert.Contains(root.GetProperty("configuration").GetString(), new[] { "Debug", "Release" });
                Assert.Equal("fresh-package", root.GetProperty("outputMode").GetString());
                Assert.Matches("^[0-9a-f]{64}$", root.GetProperty("inputsSha256").GetString()!);
                Assert.Matches("^[0-9a-f]{64}$", root.GetProperty("filesSha256").GetString()!);
                Assert.Equal(PackageProbeHarness.HashFile(Path.Combine(run.PackageDirectory, "MyWHMS.WinForms.exe")),
                    root.GetProperty("appSha256").GetString());
                Assert.True(root.GetProperty("worktreeDirty").ValueKind is JsonValueKind.True or JsonValueKind.False);
                Assert.True(DateTimeOffset.TryParse(root.GetProperty("utc").GetString(), CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var builtAt));
                Assert.Equal(TimeSpan.Zero, builtAt.Offset);
                Assert.Equal("net48", root.GetProperty("targetFramework").GetString());
                Assert.Equal("x64", root.GetProperty("platform").GetString());
                Assert.Matches("^[0-9]+\\.[0-9]+\\.[0-9]+$", root.GetProperty("sdk").GetString()!);

                var locks = root.GetProperty("locks").EnumerateArray().ToArray();
                Assert.Equal(2, locks.Length);
                Assert.Equal(new[] { "src/MyWHMS.WinForms/packages.lock.json", "tests/MyWHMS.Client.Tests/packages.lock.json" },
                    locks.Select(item => item.GetProperty("path").GetString()).OrderBy(path => path, StringComparer.Ordinal));
                Assert.All(locks, item => Assert.Matches("^[0-9a-f]{64}$", item.GetProperty("sha256").GetString()!));

                var entries = root.GetProperty("files").EnumerateArray().ToArray();
                var expectedFiles = files.Where(path => !string.Equals(path, "mywhms-package.json", StringComparison.OrdinalIgnoreCase))
                    .Select(path => path.Replace('\\', '/')).OrderBy(path => path, StringComparer.Ordinal).ToArray();
                var recordedPaths = entries.Select(item => item.GetProperty("path").GetString()!).ToArray();
                Assert.Equal(expectedFiles, recordedPaths.OrderBy(path => path, StringComparer.Ordinal));
                Assert.Equal(recordedPaths.Length, recordedPaths.Distinct(StringComparer.OrdinalIgnoreCase).Count());
                foreach (var entry in entries)
                {
                    var path = entry.GetProperty("path").GetString()!;
                    Assert.False(Path.IsPathRooted(path) || path.Split('/').Any(part => part is ".." or "." or ""),
                        "Every manifest file must be a safe package-relative path.");
                    var fullPath = Path.Combine(run.PackageDirectory, path.Replace('/', Path.DirectorySeparatorChar));
                    Assert.Equal(new FileInfo(fullPath).Length, entry.GetProperty("length").GetInt64());
                    Assert.Equal(PackageProbeHarness.HashFile(fullPath), entry.GetProperty("sha256").GetString());
                }
            }
        }
    }

    [Fact]
    public void StagedExecutable_ProbesFromUnrelatedWorkingDirectory_AsNet48X64()
    {
        using (var run = new PackageProbeHarness("staged-success"))
        {
            var before = PackageProbeHarness.Snapshot(run.PackageDirectory);
            var result = run.Launch(run.PackageDirectory, "--probe-output", run.ReportPath);

            AssertSuccessfulProbe(run, run.PackageDirectory, result);
            Assert.Equal(before, PackageProbeHarness.Snapshot(run.PackageDirectory));
            Assert.Empty(Directory.GetFileSystemEntries(run.WorkingDirectory));
        }
    }

    [Fact]
    public void Probe_InPathsWithSpaces_IgnoresConfigurationAndEnvironmentSecrets()
    {
        using (var run = new PackageProbeHarness("spaces-and-privacy"))
        {
            var before = PackageProbeHarness.Snapshot(run.PackageDirectory);
            var clone = run.ClonePackage();
            // Diagnostic startup must work even if ordinary startup configuration is malformed.
            File.WriteAllText(Path.Combine(clone, "appsettings.json"),
                "{ malformed config " + PackageProbeHarness.SecretSentinel, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(clone, "client.settings.json"),
                "{\"Password\":\"" + PackageProbeHarness.SecretSentinel + "\"}", new UTF8Encoding(false));

            var result = run.Launch(clone, "--probe-output", run.ReportPath);

            AssertSuccessfulProbe(run, clone, result);
            Assert.Contains(" ", clone);
            Assert.Contains(" ", run.ReportPath);
            Assert.Equal(before, PackageProbeHarness.Snapshot(run.PackageDirectory));
        }
    }

    [Fact]
    public void MissingRequiredDependency_FailsOnlyTheDisposableClone_WithoutSuccessReport()
    {
        using (var run = new PackageProbeHarness("missing-dependency"))
        {
            var before = PackageProbeHarness.Snapshot(run.PackageDirectory);
            var clone = run.ClonePackage();
            var removedDependency = Path.Combine(clone, "Krypton.Workspace.dll");
            Assert.True(File.Exists(removedDependency), "The negative control requires the dependency in the valid stage.");
            File.WriteAllText(Path.Combine(run.ResultsDirectory, "removed-dependency.txt"),
                "file=Krypton.Workspace.dll\nsha256=" + PackageProbeHarness.HashFile(removedDependency) + "\n",
                new UTF8Encoding(false));
            File.Delete(removedDependency);

            var result = run.Launch(clone, "--probe-output", run.ReportPath);

            PackageProbeHarness.AssertBoundedDiagnosticExit(result);
            Assert.NotEqual(0, result.ExitCode);
            Assert.NotEqual(64, result.ExitCode);
            Assert.False(File.Exists(run.ReportPath), "A missing required dependency must not produce a success report.");
            Assert.Equal(before, PackageProbeHarness.Snapshot(run.PackageDirectory));
            Assert.True(File.Exists(Path.Combine(run.PackageDirectory, "Krypton.Workspace.dll")),
                "The original stage must retain the dependency removed only from the clone.");
        }
    }

    [Fact]
    public void KGySoftCandidateLoadsFromStagedNet48Output()
    {
        using var run = new PackageProbeHarness("kgysoft");
        var before = PackageProbeHarness.Snapshot(run.PackageDirectory);
        var result = run.Launch(run.PackageDirectory, "--probe-output", run.ReportPath);
        AssertSuccessfulProbe(run, run.PackageDirectory, result);
        var report = run.ReadReport();
        Assert.Equal("KGySoft.ComponentModel.CommandBindingsCollection", report["kgysoft.bindingType"]);

        var clone = run.ClonePackage();
        File.Delete(Path.Combine(clone, "KGySoft.CoreLibraries.dll"));
        var absentReport = Path.Combine(run.ResultsDirectory, "missing candidate.txt");
        result = run.Launch(clone, "--probe-output", absentReport);
        PackageProbeHarness.AssertBoundedDiagnosticExit(result);
        Assert.NotEqual(0, result.ExitCode);
        Assert.NotEqual(64, result.ExitCode);
        Assert.False(File.Exists(absentReport));
        Assert.Equal(before, PackageProbeHarness.Snapshot(run.PackageDirectory));
    }

    [Theory]
    [InlineData("missing-output")]
    [InlineData("unknown-option")]
    [InlineData("duplicate-option")]
    [InlineData("blank-output")]
    public void InvalidDiagnosticArguments_Exit64_WithoutWindowOrReport(string scenario)
    {
        using (var run = new PackageProbeHarness(scenario))
        {
            var secondReportPath = Path.Combine(run.ResultsDirectory, "second report.txt");
            var arguments = scenario switch
            {
                "missing-output" => new[] { "--probe-output" },
                "unknown-option" => new[] { "--unknown", "--probe-output", run.ReportPath },
                "duplicate-option" => new[] { "--probe-output", run.ReportPath, "--probe-output", secondReportPath },
                "blank-output" => new[] { "--probe-output", " " },
                _ => throw new ArgumentOutOfRangeException(nameof(scenario))
            };

            var result = run.Launch(run.PackageDirectory, arguments);

            PackageProbeHarness.AssertBoundedDiagnosticExit(result);
            Assert.Equal(64, result.ExitCode);
            Assert.False(File.Exists(run.ReportPath));
            Assert.False(File.Exists(secondReportPath));
            Assert.Empty(Directory.GetFileSystemEntries(run.WorkingDirectory));
        }
    }

    private static void AssertSuccessfulProbe(PackageProbeHarness run, string packageDirectory,
        PackageProbeHarness.LaunchResult result)
    {
        PackageProbeHarness.AssertBoundedDiagnosticExit(result);
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(0L, result.StdoutCharacters);
        Assert.Equal(0L, result.StderrCharacters);
        var report = run.ReadReport();
        Assert.Equal(".NETFramework,Version=v4.8", report["targetFramework"]);
        Assert.Equal("X64", report["processArchitecture"]);
        Assert.True(Version.TryParse(report["runtimeVersion"], out var runtime));
        Assert.Equal(4, runtime!.Major);

        var expectedKeys = new List<string> { "targetFramework", "processArchitecture", "runtimeVersion" };
        foreach (var name in RequiredAssemblies)
        {
            var expectedPath = Path.GetFullPath(Path.Combine(packageDirectory, name + ".dll"));
            Assert.Equal(expectedPath, report["assembly." + name + ".location"], ignoreCase: true);
            Assert.Equal(AssemblyName.GetAssemblyName(expectedPath).FullName, report["assembly." + name + ".identity"]);
            Assert.Equal(FileVersionInfo.GetVersionInfo(expectedPath).FileVersion, report["assembly." + name + ".fileVersion"]);
            Assert.False(string.IsNullOrWhiteSpace(report["assembly." + name + ".fileVersion"]));
            expectedKeys.AddRange(new[] { "identity", "location", "fileVersion" }.Select(field => "assembly." + name + "." + field));
        }

        expectedKeys.AddRange(new[] { "kgysoft.bindingType", "kgysoft.informationalVersion" });
        Assert.Equal("KGySoft.ComponentModel.CommandBindingsCollection", report["kgysoft.bindingType"]);
        var candidate = typeof(KGySoft.ComponentModel.CommandBindingsCollection).Assembly;
        var version = candidate.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        Assert.Equal(PackageProbeHarness.HashFile(candidate.Location),
            PackageProbeHarness.HashFile(Path.Combine(packageDirectory, "KGySoft.CoreLibraries.dll")));
        Assert.Equal(version ?? "(absent)", report["kgysoft.informationalVersion"]);

        Assert.Equal(expectedKeys.OrderBy(key => key, StringComparer.Ordinal),
            report.Keys.OrderBy(key => key, StringComparer.Ordinal));
    }

    private static bool IsUserStateOrSecretPath(string relativePath)
    {
        return relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(part =>
            Regex.IsMatch(part, @"^(client\.settings\.json|appsettings\.Local\.json|user\.config|logs?|drafts?|layouts?(\.(json|xml))?|local-state|trial-data|cookies?(\.(json|dat))?|credentials?(\.json)?|secrets?(\.json)?|\.(env.*|git))$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
            || Regex.IsMatch(part, @"\.(log(\..*)?|secrets\.json|pfx|p12|pem|key|sqlite|sqlite3|db|bak|user)$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
    }
}
