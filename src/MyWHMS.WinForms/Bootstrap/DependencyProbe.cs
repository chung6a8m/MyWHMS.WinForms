using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text;

namespace MyWHMS.WinForms.Bootstrap;

public static class DependencyProbe
{
    // This is a finite output-assembly allowlist, not discovery of arbitrary loaded assemblies.
    // The NuGet package pins are verified separately against the committed lockfile.
    private static readonly string[] RequiredAssemblies =
    [
        "Krypton.Toolkit", "Krypton.Navigator", "Krypton.Docking", "Krypton.Ribbon", "Krypton.Workspace",
        "Krypton.Interop", "Krypton.Resources", "System.Resources.Extensions",
        "CommunityToolkit.Mvvm", "Microsoft.Extensions.DependencyInjection",
        "Microsoft.Extensions.Configuration", "Microsoft.Extensions.Configuration.Json",
        "Serilog", "Serilog.Sinks.File", "MediatR", "FluentValidation",
        "MiniExcel", "MiniExcel.Core", "MiniExcel.Csv", "MiniExcel.OpenXml", "Onova", "KGySoft.CoreLibraries"
    ];

    public static void Write(string outputPath)
    {
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            throw new ArgumentException("A diagnostic output path is required.", nameof(outputPath));
        }

        var applicationAssembly = typeof(DependencyProbe).Assembly;
        var target = applicationAssembly.GetCustomAttribute<TargetFrameworkAttribute>();
        if (target == null)
        {
            throw new InvalidOperationException("The application has no target-framework identity.");
        }

        // This net48 executable is compiled for x64; Framework processes are x86 or x64.
        var lines = new List<string>
        {
            "targetFramework=" + Escape(target.FrameworkName),
            "processArchitecture=" + (Environment.Is64BitProcess ? "X64" : "X86"),
            "runtimeVersion=" + Environment.Version
        };

        var applicationDirectory = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory);
        foreach (var requiredName in RequiredAssemblies)
        {
            var expectedPath = Path.GetFullPath(Path.Combine(applicationDirectory, requiredName + ".dll"));
            if (!File.Exists(expectedPath))
            {
                throw new FileNotFoundException("A required application dependency is missing.", requiredName + ".dll");
            }

            var diskIdentity = AssemblyName.GetAssemblyName(expectedPath);
            if (!string.Equals(requiredName, diskIdentity.Name, StringComparison.Ordinal))
            {
                throw new FileLoadException("A required dependency has an unexpected assembly identity.");
            }

            var assembly = Assembly.LoadFrom(expectedPath);
            var loadedPath = Path.GetFullPath(assembly.Location);
            if (!string.Equals(expectedPath, loadedPath, StringComparison.OrdinalIgnoreCase))
            {
                throw new FileLoadException("A required dependency was loaded outside the application output.");
            }

            var key = "assembly." + requiredName;
            lines.Add(key + ".identity=" + Escape(assembly.FullName));
            lines.Add(key + ".location=" + Escape(loadedPath));
            lines.Add(key + ".fileVersion=" + Escape(FileVersionInfo.GetVersionInfo(loadedPath).FileVersion));
        }

        RecordBindingCandidate(lines, applicationDirectory);

        // Resolve every dependency before creating or replacing the report; callers must also check the exit code.
        // No configuration, environment collection, logging, UI construction or network access is involved.
        File.WriteAllLines(Path.GetFullPath(outputPath), lines, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static void RecordBindingCandidate(List<string> lines, string applicationDirectory)
    {
        using var bindings = new KGySoft.ComponentModel.CommandBindingsCollection();
        var type = bindings.GetType();
        if (!string.Equals(Path.Combine(applicationDirectory, "KGySoft.CoreLibraries.dll"),
                type.Assembly.Location, StringComparison.OrdinalIgnoreCase))
        {
            throw new FileLoadException("The binding candidate was resolved outside the application output.");
        }

        lines.Add("kgysoft.bindingType=" + type.FullName);
        lines.Add("kgysoft.informationalVersion=" + Escape(type.Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "(absent)"));
    }

    private static string Escape(string? value)
    {
        return (value ?? string.Empty).Replace("\r", "\\r").Replace("\n", "\\n");
    }
}
