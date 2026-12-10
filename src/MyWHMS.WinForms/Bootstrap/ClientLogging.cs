using System;
using System.Globalization;
using System.IO;
using System.Text;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting;

namespace MyWHMS.WinForms.Bootstrap;

public enum ClientLogEvent
{
    Startup,
    Shutdown,
    StartupFailure,
    ConfigurationRejected
}

public enum ClientLogCode
{
    None,
    InvalidConfiguration,
    DependencyFailure,
    UnexpectedFailure
}

/// <summary>Owns a bounded operational log without an arbitrary payload API.</summary>
public sealed class ClientLogging : IDisposable
{
    // UTF-8 without BOM: 24 timestamp bytes + 21 event bytes + 20 code bytes
    // + 38 JSON/newline bytes. The file sink may finish one event past its threshold.
    public const int MaximumEventBytes = 103;

    private readonly object _syncRoot = new();
    private readonly Logger _logger;
    private bool _disposed;

    private ClientLogging(Logger logger)
    {
        _logger = logger;
    }

    public static ClientLogging Create(
        string installationDirectory,
        string userDataDirectory,
        long fileSizeLimitBytes = 5 * 1024 * 1024,
        int retainedFileCountLimit = 10)
    {
        if (fileSizeLimitBytes < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(fileSizeLimitBytes), "A positive file size limit is required.");
        }

        if (retainedFileCountLimit < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(retainedFileCountLimit), "At least one log file must be retained.");
        }

        var installation = FullDirectoryPath(installationDirectory, nameof(installationDirectory));
        var userData = FullDirectoryPath(userDataDirectory, nameof(userDataDirectory));
        var logs = Path.GetFullPath(Path.Combine(userData, "logs"));
        var installationPrefix = installation.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        if (string.Equals(logs.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                installation.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)
            || logs.StartsWith(installationPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Choose a user data directory whose logs are outside the installation directory.", nameof(userDataDirectory));
        }

        Directory.CreateDirectory(logs);
        var logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                new AllowedEventFormatter(),
                Path.Combine(logs, "client.log"),
                fileSizeLimitBytes: fileSizeLimitBytes,
                retainedFileCountLimit: retainedFileCountLimit,
                rollOnFileSizeLimit: true,
                rollingInterval: RollingInterval.Infinite,
                encoding: new UTF8Encoding(false),
                buffered: false,
                shared: false)
            .CreateLogger();

        return new ClientLogging(logger);
    }

    public void Write(ClientLogEvent eventType, ClientLogCode code = ClientLogCode.None)
    {
        var eventName = EventName(eventType);
        var codeName = CodeName(code);
        var level = eventType switch
        {
            ClientLogEvent.StartupFailure => LogEventLevel.Error,
            ClientLogEvent.ConfigurationRejected => LogEventLevel.Warning,
            _ => LogEventLevel.Information
        };

        lock (_syncRoot)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(ClientLogging));
            }

            _logger.Write(level, "{ClientEvent} {ClientCode}", eventName, codeName);
        }
    }

    public void Dispose()
    {
        lock (_syncRoot)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _logger.Dispose();
        }
    }

    private static string FullDirectoryPath(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Supply a directory path.", parameterName);
        }

        return Path.GetFullPath(value);
    }

    private static string EventName(ClientLogEvent value) => value switch
    {
        ClientLogEvent.Startup => "Startup",
        ClientLogEvent.Shutdown => "Shutdown",
        ClientLogEvent.StartupFailure => "StartupFailure",
        ClientLogEvent.ConfigurationRejected => "ConfigurationRejected",
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Choose a defined client event.")
    };

    private static string CodeName(ClientLogCode value) => value switch
    {
        ClientLogCode.None => "None",
        ClientLogCode.InvalidConfiguration => "InvalidConfiguration",
        ClientLogCode.DependencyFailure => "DependencyFailure",
        ClientLogCode.UnexpectedFailure => "UnexpectedFailure",
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Choose a defined client diagnostic code.")
    };

    private sealed class AllowedEventFormatter : ITextFormatter
    {
        public void Format(LogEvent logEvent, TextWriter output)
        {
            // Deliberately ignore the message template, exception, and all other
            // properties, including any future ambient enrichment.
            var eventName = ScalarString(logEvent, "ClientEvent") switch
            {
                "Startup" => "Startup",
                "Shutdown" => "Shutdown",
                "StartupFailure" => "StartupFailure",
                "ConfigurationRejected" => "ConfigurationRejected",
                _ => "StartupFailure"
            };
            var codeName = ScalarString(logEvent, "ClientCode") switch
            {
                "None" => "None",
                "InvalidConfiguration" => "InvalidConfiguration",
                "DependencyFailure" => "DependencyFailure",
                "UnexpectedFailure" => "UnexpectedFailure",
                _ => "UnexpectedFailure"
            };

            output.Write("{\"timestamp\":\"");
            output.Write(logEvent.Timestamp.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));
            output.Write("\",\"event\":\"");
            output.Write(eventName);
            output.Write("\",\"code\":\"");
            output.Write(codeName);
            output.Write("\"}\n");
        }

        private static string? ScalarString(LogEvent logEvent, string propertyName) =>
            logEvent.Properties.TryGetValue(propertyName, out var property) && property is ScalarValue scalar
                ? scalar.Value as string
                : null;
    }
}
