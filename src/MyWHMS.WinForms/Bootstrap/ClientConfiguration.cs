using System;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace MyWHMS.WinForms.Bootstrap;

/// <summary>Validated nonsecret configuration, detached from its input providers.</summary>
public sealed class ClientConfiguration
{
    private const string ServerBaseUrlKey = "Server:BaseUrl";
    private const int MaximumFileBytes = 64 * 1024;

    private ClientConfiguration(Uri? serverBaseUri)
    {
        ServerBaseUri = serverBaseUri;
    }

    /// <summary>Null means that connection setup has not been configured.</summary>
    public Uri? ServerBaseUri { get; }

    /// <summary>
    /// Reads optional packaged settings, then optional user settings. No environment,
    /// command-line, reload watcher, credential store, or network provider is installed.
    /// </summary>
    public static ClientConfiguration Load(string installationDirectory, string userDataDirectory)
    {
        var packaged = ReadSource(installationDirectory, ConfigurationSource.Packaged);
        var user = ReadSource(userDataDirectory, ConfigurationSource.User);
        var effective = user.IsSupplied ? user : packaged;

        // The compiled default and an explicit JSON null both mean unconfigured.
        if (effective.Value is null)
        {
            return new ClientConfiguration(null);
        }

        if (!TryValidateEndpoint(effective.Value, out var endpoint))
        {
            throw new ClientConfigurationException(effective.Source, ClientConfigurationError.InvalidEndpoint);
        }

        return new ClientConfiguration(endpoint);
    }

    private static SuppliedSetting ReadSource(string directory, ConfigurationSource source)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new ArgumentException("Supply a configuration directory.", nameof(directory));
        }

        try
        {
            var path = Path.Combine(Path.GetFullPath(directory), ClientConfigurationException.FileName(source));
            using var file = OpenOptionalFile(path);
            if (file is null)
            {
                return new SuppliedSetting(source, false, null);
            }

            using var content = ReadBounded(file, source);

            // The provider flattens JSON containers. Check the one typed field first so
            // an empty object/array cannot be mistaken for an explicit null endpoint.
            using (var reader = new StreamReader(content, Encoding.UTF8, true, 1024, leaveOpen: true))
            using (var document = JsonDocument.Parse(reader.ReadToEnd(), new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip
            }))
            {
                ValidateShape(document.RootElement, source);
            }

            content.Position = 0;
            var configuration = new ConfigurationBuilder().AddJsonStream(content).Build();
            using (configuration as IDisposable)
            {
                var provider = configuration.Providers.Single();
                var supplied = provider.TryGet(ServerBaseUrlKey, out var value);
                return new SuppliedSetting(source, supplied, value);
            }
        }
        catch (JsonException)
        {
            throw new ClientConfigurationException(source, ClientConfigurationError.InvalidJson);
        }
        catch (FormatException)
        {
            throw new ClientConfigurationException(source, ClientConfigurationError.InvalidJson);
        }
        catch (IOException)
        {
            throw new ClientConfigurationException(source, ClientConfigurationError.Unreadable);
        }
        catch (UnauthorizedAccessException)
        {
            throw new ClientConfigurationException(source, ClientConfigurationError.Unreadable);
        }
        catch (SecurityException)
        {
            throw new ClientConfigurationException(source, ClientConfigurationError.Unreadable);
        }
        catch (ArgumentException)
        {
            throw new ClientConfigurationException(source, ClientConfigurationError.Unreadable);
        }
        catch (NotSupportedException)
        {
            throw new ClientConfigurationException(source, ClientConfigurationError.Unreadable);
        }
    }

    private static FileStream? OpenOptionalFile(string path)
    {
        // Only an absent configuration file is optional. Missing dependencies later
        // in parsing/provider construction must still reach the startup error path.
        try
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static MemoryStream ReadBounded(Stream sourceStream, ConfigurationSource source)
    {
        var content = new MemoryStream();
        try
        {
            var buffer = new byte[4096];
            while (true)
            {
                var read = sourceStream.Read(buffer, 0, (int)Math.Min(buffer.Length, MaximumFileBytes + 1 - content.Length));
                if (read == 0)
                {
                    content.Position = 0;
                    return content;
                }

                if (content.Length + read > MaximumFileBytes)
                {
                    throw new ClientConfigurationException(source, ClientConfigurationError.TooLarge);
                }

                content.Write(buffer, 0, read);
            }
        }
        catch
        {
            content.Dispose();
            throw;
        }
    }

    private static void ValidateShape(JsonElement root, ConfigurationSource source)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new ClientConfigurationException(source, ClientConfigurationError.InvalidJson);
        }

        foreach (var property in root.EnumerateObject())
        {
            if (property.Name.Equals("Server", StringComparison.OrdinalIgnoreCase))
            {
                if (property.Value.ValueKind == JsonValueKind.Null)
                {
                    continue;
                }

                if (property.Value.ValueKind != JsonValueKind.Object)
                {
                    throw new ClientConfigurationException(source, ClientConfigurationError.InvalidEndpoint);
                }

                foreach (var field in property.Value.EnumerateObject())
                {
                    if (field.Name.Equals("BaseUrl", StringComparison.OrdinalIgnoreCase))
                    {
                        ValidateEndpointKind(field.Value, source);
                    }
                    else if (field.Name.StartsWith("BaseUrl:", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new ClientConfigurationException(source, ClientConfigurationError.InvalidEndpoint);
                    }
                }
            }
            else if (property.Name.Equals(ServerBaseUrlKey, StringComparison.OrdinalIgnoreCase))
            {
                ValidateEndpointKind(property.Value, source);
            }
            else if (property.Name.StartsWith(ServerBaseUrlKey + ":", StringComparison.OrdinalIgnoreCase))
            {
                throw new ClientConfigurationException(source, ClientConfigurationError.InvalidEndpoint);
            }
        }
    }

    private static void ValidateEndpointKind(JsonElement value, ConfigurationSource source)
    {
        if (value.ValueKind != JsonValueKind.String && value.ValueKind != JsonValueKind.Null)
        {
            throw new ClientConfigurationException(source, ClientConfigurationError.InvalidEndpoint);
        }
    }

    private static bool TryValidateEndpoint(string value, out Uri? endpoint)
    {
        endpoint = null;
        if (string.IsNullOrWhiteSpace(value)
            || !string.Equals(value, value.Trim(), StringComparison.Ordinal)
            || !Uri.TryCreate(value, UriKind.Absolute, out var candidate)
            || !candidate.IsWellFormedOriginalString()
            || (candidate.Scheme != Uri.UriSchemeHttp && candidate.Scheme != Uri.UriSchemeHttps)
            || string.IsNullOrEmpty(candidate.Host)
            || !string.IsNullOrEmpty(candidate.UserInfo)
            || !string.IsNullOrEmpty(candidate.Query)
            || !string.IsNullOrEmpty(candidate.Fragment))
        {
            return false;
        }

        // Uri.UserInfo is empty for an empty user-info segment such as https://@host.
        // The delimiter still makes that input unsuitable as an uncredentialed base URL.
        var authorityStart = value.IndexOf("://", StringComparison.Ordinal) + 3;
        var authorityEnd = value.IndexOfAny(new[] { '/', '?', '#' }, authorityStart);
        if (authorityEnd < 0)
        {
            authorityEnd = value.Length;
        }

        if (value.IndexOf('@', authorityStart, authorityEnd - authorityStart) >= 0)
        {
            return false;
        }

        endpoint = candidate;
        return true;
    }

    private readonly struct SuppliedSetting
    {
        public SuppliedSetting(ConfigurationSource source, bool isSupplied, string? value)
        {
            Source = source;
            IsSupplied = isSupplied;
            Value = value;
        }

        public ConfigurationSource Source { get; }

        public bool IsSupplied { get; }

        public string? Value { get; }
    }
}

/// <summary>A local corrective diagnostic that never retains parser or input values.</summary>
public sealed class ClientConfigurationException : Exception
{
    internal ClientConfigurationException(ConfigurationSource source, ClientConfigurationError failure)
        : base(CreateMessage(source, failure))
    {
        SourceFile = FileName(source);
        Error = failure;
    }

    public string SourceFile { get; }

    public string ConfigurationKey => "Server:BaseUrl";

    public ClientConfigurationError Error { get; }

    internal static string FileName(ConfigurationSource source) => source switch
    {
        ConfigurationSource.Packaged => "appsettings.json",
        ConfigurationSource.User => "client.settings.json",
        _ => throw new ArgumentOutOfRangeException(nameof(source))
    };

    private static string CreateMessage(ConfigurationSource source, ClientConfigurationError failure)
    {
        var correction = failure switch
        {
            ClientConfigurationError.InvalidJson => "Correct the JSON object syntax, remove duplicate keys, or remove this optional file.",
            ClientConfigurationError.InvalidEndpoint => "Use an absolute http:// or https:// server URL without credentials, a query string, or a fragment; remove Server:BaseUrl or set it to null to start unconfigured.",
            ClientConfigurationError.TooLarge => "Reduce this optional configuration file to at most 64 KiB, or remove it to use the remaining configuration sources.",
            ClientConfigurationError.Unreadable => "Check the configuration directory and file permissions, or remove this optional file to use the remaining configuration sources.",
            _ => throw new ArgumentOutOfRangeException(nameof(failure))
        };

        return FileName(source) + " [Server:BaseUrl]: " + correction;
    }
}

internal enum ConfigurationSource
{
    Packaged,
    User
}

public enum ClientConfigurationError
{
    InvalidJson,
    InvalidEndpoint,
    TooLarge,
    Unreadable
}
