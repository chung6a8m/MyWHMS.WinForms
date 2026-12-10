using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using MyWHMS.WinForms.Bootstrap;
using Serilog.Context;
using Xunit;

namespace MyWHMS.Client.Tests.Bootstrap;

[CollectionDefinition("Configuration process environment", DisableParallelization = true)]
public sealed class ConfigurationProcessEnvironmentCollection
{
}

[Collection("Configuration process environment")]
[Trait("Suite", "Unit")]
public sealed class ConfigurationLoggingTests
{
    private const string PasswordSentinel = "PASSWORD_SENTINEL_7421";
    private const string CookieSentinel = "COOKIE_SENTINEL_3958";
    private const string TokenSentinel = "TOKEN_SENTINEL_6134";
    private const string BusinessSentinel = "BUSINESS_BODY_SENTINEL_8702";

    [Fact]
    public void Missing_optional_files_start_unconfigured_without_creating_user_state()
    {
        using var files = new ConfigurationFiles();

        var configuration = ClientConfiguration.Load(files.Installation, files.UserData);

        Assert.Null(configuration.ServerBaseUri);
        Assert.Empty(Directory.EnumerateFileSystemEntries(files.Installation));
        Assert.Empty(Directory.EnumerateFileSystemEntries(files.UserData));
    }

    [Theory]
    [InlineData("https://server.invalid/mywhms/")]
    [InlineData("http://localhost:5062/mywhms/")]
    public void Packaged_endpoint_is_used_when_no_user_value_is_supplied(string endpoint)
    {
        using var files = new ConfigurationFiles();
        files.WritePackaged("{\"Server\":{\"BaseUrl\":\"" + endpoint + "\"}}");
        files.WriteUser("{\"Ui\":{\"Theme\":\"Light\"}}");

        var configuration = ClientConfiguration.Load(files.Installation, files.UserData);

        Assert.Equal(endpoint, configuration.ServerBaseUri?.AbsoluteUri);
    }

    [Fact]
    public void User_endpoint_overrides_packaged_endpoint()
    {
        using var files = new ConfigurationFiles();
        files.WritePackaged("{\"Server\":{\"BaseUrl\":\"https://packaged.invalid/\"}}");
        files.WriteUser("{\"Server\":{\"BaseUrl\":\"https://chosen.invalid/warehouse/\"}}");

        var configuration = ClientConfiguration.Load(files.Installation, files.UserData);

        Assert.Equal("https://chosen.invalid/warehouse/", configuration.ServerBaseUri?.AbsoluteUri);
    }

    [Fact]
    public void Explicit_user_null_clears_packaged_endpoint()
    {
        using var files = new ConfigurationFiles();
        files.WritePackaged("{\"Server\":{\"BaseUrl\":\"https://packaged.invalid/\"}}");
        files.WriteUser("{\"Server\":{\"BaseUrl\":null}}");

        var configuration = ClientConfiguration.Load(files.Installation, files.UserData);

        Assert.Null(configuration.ServerBaseUri);
    }

    [Fact]
    public void Process_environment_cannot_override_the_explicit_configuration_files()
    {
        using var files = new ConfigurationFiles();
        files.WriteUser("{\"Server\":{\"BaseUrl\":\"https://chosen.invalid/\"}}");
        var previous = Environment.GetEnvironmentVariable("Server__BaseUrl");
        try
        {
            Environment.SetEnvironmentVariable("Server__BaseUrl", "https://ambient.invalid/" + TokenSentinel);

            var configuration = ClientConfiguration.Load(files.Installation, files.UserData);

            Assert.Equal("https://chosen.invalid/", configuration.ServerBaseUri?.AbsoluteUri);
        }
        finally
        {
            Environment.SetEnvironmentVariable("Server__BaseUrl", previous);
        }
    }

    [Theory]
    [InlineData("\"\"")]
    [InlineData("\"   \"")]
    [InlineData("\"/relative/path\"")]
    [InlineData("\"ftp://server.invalid/\"")]
    [InlineData("\"https://@server.invalid/\"")]
    [InlineData("\"https://login:PASSWORD_SENTINEL_7421@server.invalid/\"")]
    [InlineData("\"https://server.invalid/?token=TOKEN_SENTINEL_6134\"")]
    [InlineData("\"https://server.invalid/#COOKIE_SENTINEL_3958\"")]
    [InlineData("\" https://server.invalid/ \"")]
    [InlineData("42")]
    [InlineData("true")]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("{\"password\":\"PASSWORD_SENTINEL_7421\"}")]
    [InlineData("[\"BUSINESS_BODY_SENTINEL_8702\"]")]
    public void Supplied_invalid_endpoint_reports_safe_source_key_and_corrective_action(string jsonValue)
    {
        using var files = new ConfigurationFiles();
        files.WriteUser("{\"Server\":{\"BaseUrl\":" + jsonValue + "}}");

        var error = Assert.Throws<ClientConfigurationException>(
            () => ClientConfiguration.Load(files.Installation, files.UserData));

        AssertSafeConfigurationError(error, "client.settings.json");
        Assert.Contains("http://", error.Message);
        Assert.Contains("https://", error.Message);
        Assert.Contains("remove", error.Message);
    }

    [Fact]
    public void Invalid_packaged_endpoint_reports_its_own_source()
    {
        using var files = new ConfigurationFiles();
        files.WritePackaged("{\"Server\":{\"BaseUrl\":\"PASSWORD_SENTINEL_7421\"}}");

        var error = Assert.Throws<ClientConfigurationException>(
            () => ClientConfiguration.Load(files.Installation, files.UserData));

        AssertSafeConfigurationError(error, "appsettings.json");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Malformed_json_reports_its_source_without_parser_details(bool perUser)
    {
        using var files = new ConfigurationFiles();
        const string malformed = "{\"PASSWORD_SENTINEL_7421\":\"COOKIE_SENTINEL_3958\","
            + "\"Server\":{\"BaseUrl\":\"TOKEN_SENTINEL_6134\"},\"BUSINESS_BODY_SENTINEL_8702\":";
        if (perUser)
        {
            files.WriteUser(malformed);
        }
        else
        {
            files.WritePackaged(malformed);
        }

        var error = Assert.Throws<ClientConfigurationException>(
            () => ClientConfiguration.Load(files.Installation, files.UserData));

        AssertSafeConfigurationError(error, perUser ? "client.settings.json" : "appsettings.json");
        Assert.Contains("JSON", error.Message);
        Assert.Contains("Correct", error.Message);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("\"PASSWORD_SENTINEL_7421\"")]
    [InlineData("{\"Server\":true}")]
    [InlineData("{\"Server\":{\"BaseUrl\":null,\"baseurl\":\"TOKEN_SENTINEL_6134\"}}")]
    public void Invalid_configuration_structure_cannot_silently_become_unconfigured(string json)
    {
        using var files = new ConfigurationFiles();
        files.WriteUser(json);

        var error = Assert.Throws<ClientConfigurationException>(
            () => ClientConfiguration.Load(files.Installation, files.UserData));

        AssertSafeConfigurationError(error, "client.settings.json");
    }

    [Fact]
    public void Oversized_configuration_is_rejected_before_unbounded_parsing()
    {
        using var files = new ConfigurationFiles();
        files.WriteUser("{\"Ignored\":\"" + PasswordSentinel + new string('x', 65536) + "\"}");

        var error = Assert.Throws<ClientConfigurationException>(
            () => ClientConfiguration.Load(files.Installation, files.UserData));

        AssertSafeConfigurationError(error, "client.settings.json");
        Assert.Contains("64 KiB", error.Message);
        Assert.Contains("Reduce", error.Message);
    }

    [Fact]
    public void Unreadable_configuration_is_actionable_and_is_not_treated_as_missing()
    {
        using var files = new ConfigurationFiles();
        Directory.CreateDirectory(Path.Combine(files.UserData, "client.settings.json"));

        var error = Assert.Throws<ClientConfigurationException>(
            () => ClientConfiguration.Load(files.Installation, files.UserData));

        AssertSafeConfigurationError(error, "client.settings.json");
        Assert.Equal(ClientConfigurationError.Unreadable, error.Error);
        Assert.Contains("permissions", error.Message);
        Assert.DoesNotContain(files.UserData, error.Message);
    }

    [Theory]
    [InlineData("same")]
    [InlineData("nested")]
    [InlineData("normalized")]
    [InlineData("trailing-separator")]
    public void Logging_rejects_paths_inside_binaries_before_creating_files(string layout)
    {
        using var files = new ConfigurationFiles();
        var userDirectory = layout switch
        {
            "nested" => Path.Combine(files.Installation, "settings"),
            "normalized" => Path.Combine(files.Installation, "child", ".."),
            "trailing-separator" => files.Installation + Path.DirectorySeparatorChar,
            _ => files.Installation
        };

        Assert.Throws<ArgumentException>(() => ClientLogging.Create(files.Installation, userDirectory));

        Assert.Empty(Directory.EnumerateFileSystemEntries(files.Installation));
    }

    [Fact]
    public void Logging_allows_a_data_root_that_contains_the_Programs_directory()
    {
        using var files = new ConfigurationFiles();
        var installation = Path.Combine(files.UserData, "Programs", "MyWHMS.WinForms");
        Directory.CreateDirectory(installation);

        using (var logging = ClientLogging.Create(installation, files.UserData))
        {
            logging.Write(ClientLogEvent.Startup);
        }

        Assert.Single(Directory.GetFiles(Path.Combine(files.UserData, "logs"), "*.log"));
        Assert.Empty(Directory.EnumerateFileSystemEntries(installation));
    }

    [Fact]
    public void Logging_allows_a_sibling_whose_name_shares_the_installation_prefix()
    {
        using var files = new ConfigurationFiles();
        var userDirectory = files.Installation + "-data";

        using (var logging = ClientLogging.Create(files.Installation, userDirectory))
        {
            logging.Write(ClientLogEvent.Startup);
        }

        Assert.Single(Directory.GetFiles(Path.Combine(userDirectory, "logs"), "*.log"));
        Assert.Empty(Directory.EnumerateFileSystemEntries(files.Installation));
    }

    [Theory]
    [InlineData(0L, 3)]
    [InlineData(-1L, 3)]
    [InlineData(128L, 0)]
    [InlineData(128L, -1)]
    public void Logging_cannot_disable_its_size_or_retention_bound(long size, int count)
    {
        using var files = new ConfigurationFiles();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => ClientLogging.Create(files.Installation, files.UserData, size, count));

        Assert.Empty(Directory.EnumerateFileSystemEntries(files.UserData));
    }

    [Fact]
    public void Rolling_files_remove_old_events_and_respect_count_and_single_event_overhead()
    {
        using var files = new ConfigurationFiles();
        const long sizeLimit = 128;
        const int retainedFiles = 3;
        using (var logging = ClientLogging.Create(files.Installation, files.UserData, sizeLimit, retainedFiles))
        {
            logging.Write(ClientLogEvent.Startup);
            for (var index = 0; index < 80; index++)
            {
                logging.Write(ClientLogEvent.ConfigurationRejected, ClientLogCode.InvalidConfiguration);
            }
        }

        var logFiles = Directory.GetFiles(Path.Combine(files.UserData, "logs"), "*.log");
        Assert.Equal(retainedFiles, logFiles.Length);
        Assert.Empty(Directory.EnumerateFileSystemEntries(files.Installation));
        foreach (var path in logFiles)
        {
            Assert.False(Path.GetFullPath(path).StartsWith(
                files.Installation + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
            Assert.InRange(new FileInfo(path).Length, 1, sizeLimit + ClientLogging.MaximumEventBytes - 1);
            Assert.DoesNotContain("\"event\":\"Startup\"", File.ReadAllText(path));
        }
    }

    [Fact]
    public void Serialized_events_allow_only_timestamp_event_and_code_and_exclude_sensitive_context()
    {
        using var files = new ConfigurationFiles();
        files.WriteUser("{\"Server\":{\"BaseUrl\":\"https://server.invalid/\"},"
            + "\"Password\":\"" + PasswordSentinel + "\",\"Cookie\":\"" + CookieSentinel
            + "\",\"Token\":\"" + TokenSentinel + "\",\"Editor\":\"" + BusinessSentinel + "\"}");
        _ = ClientConfiguration.Load(files.Installation, files.UserData);
        using (var logging = ClientLogging.Create(files.Installation, files.UserData))
        using (LogContext.PushProperty("Password", PasswordSentinel))
        using (LogContext.PushProperty("Cookie", CookieSentinel))
        using (LogContext.PushProperty("Token", TokenSentinel))
        using (LogContext.PushProperty("Editor", new { Body = BusinessSentinel }, destructureObjects: true))
        {
            foreach (ClientLogEvent eventType in Enum.GetValues(typeof(ClientLogEvent)))
            {
                foreach (ClientLogCode code in Enum.GetValues(typeof(ClientLogCode)))
                {
                    logging.Write(eventType, code);
                }
            }
        }

        var path = Assert.Single(Directory.GetFiles(Path.Combine(files.UserData, "logs"), "*.log"));
        var serialized = File.ReadAllText(path);
        AssertNoSensitiveValues(serialized);
        var lines = File.ReadAllLines(path);
        Assert.Equal(16, lines.Length);
        var measuredMaximum = 0;
        foreach (var line in lines)
        {
            using var document = JsonDocument.Parse(line);
            Assert.Equal(new[] { "code", "event", "timestamp" },
                document.RootElement.EnumerateObject().Select(property => property.Name).OrderBy(name => name));
            Assert.True(DateTimeOffset.TryParse(document.RootElement.GetProperty("timestamp").GetString(), out _));
            Assert.Contains(document.RootElement.GetProperty("event").GetString(),
                new[] { "Startup", "Shutdown", "StartupFailure", "ConfigurationRejected" });
            Assert.Contains(document.RootElement.GetProperty("code").GetString(),
                new[] { "None", "InvalidConfiguration", "DependencyFailure", "UnexpectedFailure" });
            var bytes = Encoding.UTF8.GetByteCount(line + "\n");
            Assert.InRange(bytes, 1, ClientLogging.MaximumEventBytes);
            measuredMaximum = Math.Max(measuredMaximum, bytes);
        }

        Assert.Equal(ClientLogging.MaximumEventBytes, measuredMaximum);
    }

    [Fact]
    public void Logging_boundary_has_no_arbitrary_payload_or_exception_overload()
    {
        var publicMethods = typeof(ClientLogging).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        var writes = publicMethods
            .Where(method => method.Name == "Write").ToArray();
        var write = Assert.Single(writes);

        Assert.Equal(new[] { typeof(ClientLogEvent), typeof(ClientLogCode) },
            write.GetParameters().Select(parameter => parameter.ParameterType));
        Assert.All(publicMethods, method =>
        {
            Assert.Equal(typeof(void), method.ReturnType);
            Assert.All(method.GetParameters(), parameter =>
                Assert.Contains(parameter.ParameterType, new[] { typeof(ClientLogEvent), typeof(ClientLogCode) }));
        });
        Assert.DoesNotContain(typeof(ClientLogging).GetProperties(BindingFlags.Public | BindingFlags.Instance),
            property => typeof(Serilog.ILogger).IsAssignableFrom(property.PropertyType));
    }

    [Fact]
    public void Undefined_events_and_codes_cannot_be_serialized()
    {
        using var files = new ConfigurationFiles();
        using (var logging = ClientLogging.Create(files.Installation, files.UserData))
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => logging.Write((ClientLogEvent)int.MaxValue));
            Assert.Throws<ArgumentOutOfRangeException>(() => logging.Write(ClientLogEvent.Startup, (ClientLogCode)(-1)));
            logging.Write(ClientLogEvent.Shutdown);
        }

        var path = Assert.Single(Directory.GetFiles(Path.Combine(files.UserData, "logs"), "*.log"));
        var line = Assert.Single(File.ReadAllLines(path));
        Assert.Contains("\"event\":\"Shutdown\"", line);
        Assert.DoesNotContain("2147483647", line);
    }

    [Fact]
    public void Dispose_flushes_shutdown_and_releases_the_file()
    {
        using var files = new ConfigurationFiles();
        var logging = ClientLogging.Create(files.Installation, files.UserData);
        logging.Write(ClientLogEvent.Shutdown);

        logging.Dispose();
        logging.Dispose();

        var path = Assert.Single(Directory.GetFiles(Path.Combine(files.UserData, "logs"), "*.log"));
        using var exclusiveRead = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        using var reader = new StreamReader(exclusiveRead, Encoding.UTF8);
        Assert.Contains("\"event\":\"Shutdown\"", reader.ReadToEnd());
        Assert.Throws<ObjectDisposedException>(() => logging.Write(ClientLogEvent.Startup));
    }

    private static void AssertSafeConfigurationError(ClientConfigurationException error, string source)
    {
        Assert.Equal(source, error.SourceFile);
        Assert.Equal("Server:BaseUrl", error.ConfigurationKey);
        Assert.Contains(source, error.Message);
        Assert.Contains("Server:BaseUrl", error.Message);
        Assert.Null(error.InnerException);
        AssertNoSensitiveValues(error.ToString());
    }

    private static void AssertNoSensitiveValues(string text)
    {
        Assert.DoesNotContain(PasswordSentinel, text);
        Assert.DoesNotContain(CookieSentinel, text);
        Assert.DoesNotContain(TokenSentinel, text);
        Assert.DoesNotContain(BusinessSentinel, text);
    }

    private sealed class ConfigurationFiles : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "MyWHMS.ConfigurationLoggingTests", Guid.NewGuid().ToString("N"));

        public ConfigurationFiles()
        {
            Installation = Path.Combine(_root, "installation");
            UserData = Path.Combine(_root, "user-data");
            Directory.CreateDirectory(Installation);
            Directory.CreateDirectory(UserData);
        }

        public string Installation { get; }

        public string UserData { get; }

        public void WritePackaged(string json) => Write(Installation, "appsettings.json", json);

        public void WriteUser(string json) => Write(UserData, "client.settings.json", json);

        public void Dispose() => Directory.Delete(_root, recursive: true);

        private static void Write(string directory, string name, string json) =>
            File.WriteAllText(Path.Combine(directory, name), json, new UTF8Encoding(false));
    }
}
