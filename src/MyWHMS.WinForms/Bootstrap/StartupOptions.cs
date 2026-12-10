using System;

namespace MyWHMS.WinForms.Bootstrap;

public sealed class StartupOptions
{
    private StartupOptions(string? probeOutputPath)
    {
        ProbeOutputPath = probeOutputPath;
    }

    public string? ProbeOutputPath { get; }

    public static StartupOptions Parse(string[] args)
    {
        if (args == null)
        {
            throw new ArgumentException("Startup arguments are required.", nameof(args));
        }

        if (args.Length == 0)
        {
            return new StartupOptions(null);
        }

        if (args.Length != 2
            || !string.Equals(args[0], "--probe-output", StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(args[1])
            || args[1].StartsWith("--", StringComparison.Ordinal))
        {
            // The exception never includes an argument or a user-supplied path.
            throw new ArgumentException("Expected --probe-output followed by one output path.", nameof(args));
        }

        return new StartupOptions(args[1]);
    }
}
