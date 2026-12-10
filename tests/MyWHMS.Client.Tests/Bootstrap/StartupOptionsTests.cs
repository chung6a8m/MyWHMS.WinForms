using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using MyWHMS.WinForms.Bootstrap;
using Xunit;

namespace MyWHMS.Client.Tests.Bootstrap;

[Trait("Suite", "Unit")]
public sealed class StartupOptionsTests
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
    public void Parse_NoArguments_SelectsInteractive()
    {
        Assert.Null(StartupOptions.Parse(Array.Empty<string>()).ProbeOutputPath);
    }

    [Fact]
    public void Parse_ProbePath_SelectsDiagnostic()
    {
        var outputPath = Path.Combine("diagnostics with spaces", "probe.txt");

        var options = StartupOptions.Parse(["--probe-output", outputPath]);

        Assert.Equal(outputPath, options.ProbeOutputPath);
    }

    [Theory]
    [InlineData("--probe-output")]
    [InlineData("--unknown")]
    [InlineData("--unknown", "probe.txt")]
    [InlineData("--probe-output", "")]
    [InlineData("--probe-output", " ")]
    [InlineData("--probe-output", "--probe-output")]
    [InlineData("--probe-output", "--unknown")]
    [InlineData("--probe-output", "probe.txt", "--unknown")]
    [InlineData("--probe-output", "first.txt", "--probe-output", "second.txt")]
    public void Parse_MissingOrUnknownOption_Rejects(params string[] args)
    {
        Assert.Throws<ArgumentException>(() => StartupOptions.Parse(args));
    }

    [Fact]
    public void Probe_ReportsRequiredIdentities()
    {
        WithTemporaryReport(outputPath =>
        {
            DependencyProbe.Write(outputPath);
            var report = ReadReport(outputPath);

            Assert.Equal(".NETFramework,Version=v4.8", report["targetFramework"]);
            Assert.Equal("X64", report["processArchitecture"]);
            Assert.Equal(Environment.Version.ToString(), report["runtimeVersion"]);

            foreach (var assemblyName in RequiredAssemblies)
            {
                var expectedLocation = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, assemblyName + ".dll"));
                var reportedLocation = report[$"assembly.{assemblyName}.location"];
                Assert.Equal(expectedLocation, reportedLocation, ignoreCase: true);
                Assert.Equal(AssemblyName.GetAssemblyName(expectedLocation).FullName, report[$"assembly.{assemblyName}.identity"]);
                Assert.Equal(FileVersionInfo.GetVersionInfo(expectedLocation).FileVersion, report[$"assembly.{assemblyName}.fileVersion"]);
                Assert.False(string.IsNullOrWhiteSpace(report[$"assembly.{assemblyName}.fileVersion"]));
            }
        });
    }

    [Fact]
    public void Probe_DoesNotDumpConfigurationOrEnvironment()
    {
        const string sentinel = "WF00_PRIVATE_COOKIE_CSRF_BUSINESS_BODY_SENTINEL";
        var variable = "MYWHMS_WF00_PROBE_SENTINEL_" + Guid.NewGuid().ToString("N");
        Environment.SetEnvironmentVariable(variable, sentinel);
        try
        {
            WithTemporaryReport(outputPath =>
            {
                DependencyProbe.Write(outputPath);

                var contents = File.ReadAllText(outputPath);
                Assert.DoesNotContain(sentinel, contents);
                Assert.DoesNotContain(variable, contents);
                var expectedKeys = new List<string> { "targetFramework", "processArchitecture", "runtimeVersion" };
                foreach (var assemblyName in RequiredAssemblies)
                {
                    expectedKeys.Add($"assembly.{assemblyName}.identity");
                    expectedKeys.Add($"assembly.{assemblyName}.location");
                    expectedKeys.Add($"assembly.{assemblyName}.fileVersion");
                }

                expectedKeys.AddRange(new[] { "kgysoft.bindingType", "kgysoft.informationalVersion" });
                Assert.Equal(expectedKeys.OrderBy(key => key, StringComparer.Ordinal), ReadReport(outputPath).Keys.OrderBy(key => key, StringComparer.Ordinal));
            });
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }
    }

    private static Dictionary<string, string> ReadReport(string outputPath)
    {
        return File.ReadAllLines(outputPath).ToDictionary(
            line => line.Substring(0, line.IndexOf('=')),
            line => line.Substring(line.IndexOf('=') + 1),
            StringComparer.Ordinal);
    }

    private static void WithTemporaryReport(Action<string> assertion)
    {
        var directory = Path.Combine(Path.GetTempPath(), "MyWHMS-WF00-Probe-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            assertion(Path.Combine(directory, "probe.txt"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
