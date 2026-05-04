using System.Diagnostics;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace OpenCodeAvalonia.Runtime;

internal sealed class OpenCodeSidecarConnectionCredentials
{
    private OpenCodeSidecarConnectionCredentials(string username, string password)
    {
        Username = username;
        Password = password;
        Authorization = new AuthenticationHeaderValue(
            "Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes(username + ":" + password)));
    }

    public string Username { get; }

    public string Password { get; }

    public AuthenticationHeaderValue Authorization { get; }

    public static OpenCodeSidecarConnectionCredentials Generate()
    {
        return new OpenCodeSidecarConnectionCredentials(
            "opencodeavalonia",
            Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
    }

    internal static OpenCodeSidecarConnectionCredentials CreateForTesting(string username, string password)
    {
        return new OpenCodeSidecarConnectionCredentials(username, password);
    }

    public string Redact(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        return value
            .Replace(Password, "<redacted>", StringComparison.Ordinal)
            .Replace(Authorization.ToString(), "Basic <redacted>", StringComparison.Ordinal);
    }

    public override string ToString()
    {
        return "<redacted OpenCode sidecar credentials>";
    }
}

internal static class OpenCodeSidecarConnectionSecurity
{
    public const string UsernameEnvironmentVariable = "OPENCODE_SERVER_USERNAME";
    public const string PasswordEnvironmentVariable = "OPENCODE_SERVER_PASSWORD";

    public static OpenCodeSidecarLeaseRequest NormalizeBuiltInRequest(OpenCodeSidecarLeaseRequest request)
    {
        return request with
        {
            Hostname = NormalizeBuiltInHostname(request.Hostname),
            Port = ValidatePort(request.Port),
        };
    }

    public static Uri ValidateBuiltInEndpoint(Uri endpoint, string configuredHostname, int configuredPort)
    {
        ArgumentNullException.ThrowIfNull(endpoint);

        var normalizedHostname = NormalizeBuiltInHostname(configuredHostname);
        ValidateEndpointShape(endpoint, allowHttps: false, requireLoopback: true, "built-in OpenCode sidecar endpoint");

        if (configuredPort > 0 && endpoint.Port != configuredPort)
        {
            throw new InvalidOperationException(
                $"The built-in OpenCode sidecar reported endpoint port {endpoint.Port}, but the configured port is {configuredPort}.");
        }

        _ = normalizedHostname;
        return endpoint;
    }

    public static Uri ValidateAdvancedEndpoint(Uri endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        ValidateEndpointShape(endpoint, allowHttps: true, requireLoopback: false, "advanced OpenCode server endpoint");
        return endpoint;
    }

    public static void ApplyLaunchEnvironment(ProcessStartInfo startInfo, OpenCodeSidecarConnectionCredentials credentials)
    {
        ArgumentNullException.ThrowIfNull(startInfo);
        ArgumentNullException.ThrowIfNull(credentials);

        startInfo.Environment[UsernameEnvironmentVariable] = credentials.Username;
        startInfo.Environment[PasswordEnvironmentVariable] = credentials.Password;
    }

    public static void ApplyAuthorization(HttpClient client, OpenCodeSidecarConnectionCredentials? credentials)
    {
        ArgumentNullException.ThrowIfNull(client);
        if (credentials is null)
        {
            return;
        }

        client.DefaultRequestHeaders.Authorization = credentials.Authorization;
    }

    private static string NormalizeBuiltInHostname(string hostname)
    {
        if (string.IsNullOrWhiteSpace(hostname))
        {
            throw new ArgumentException(
                "Built-in OpenCode sidecars must bind to a loopback hostname: 127.0.0.1, localhost, or ::1.",
                nameof(hostname));
        }

        var trimmed = hostname.Trim();
        if (string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            return "localhost";
        }

        if (string.Equals(trimmed, "127.0.0.1", StringComparison.Ordinal)
            || string.Equals(trimmed, "::1", StringComparison.Ordinal))
        {
            return trimmed;
        }

        throw new ArgumentException(
            "Built-in OpenCode sidecars must bind only to 127.0.0.1, localhost, or ::1.",
            nameof(hostname));
    }

    private static int ValidatePort(int port)
    {
        if (port is < 0 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port), port, "OpenCode sidecar port must be between 0 and 65535.");
        }

        return port;
    }

    private static void ValidateEndpointShape(Uri endpoint, bool allowHttps, bool requireLoopback, string description)
    {
        if (!endpoint.IsAbsoluteUri)
        {
            throw new ArgumentException($"The {description} must be an absolute URI.", nameof(endpoint));
        }

        if (!string.Equals(endpoint.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && (!allowHttps || !string.Equals(endpoint.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException($"The {description} must use http{(allowHttps ? " or https" : string.Empty)}.", nameof(endpoint));
        }

        if (endpoint.Port <= 0)
        {
            throw new ArgumentException($"The {description} must include a valid nonzero port.", nameof(endpoint));
        }

        if (!string.IsNullOrEmpty(endpoint.UserInfo))
        {
            throw new ArgumentException($"The {description} must not include user info.", nameof(endpoint));
        }

        if (!string.IsNullOrEmpty(endpoint.Query) || !string.IsNullOrEmpty(endpoint.Fragment))
        {
            throw new ArgumentException($"The {description} must not include query or fragment components.", nameof(endpoint));
        }

        if (!string.IsNullOrEmpty(endpoint.AbsolutePath) && endpoint.AbsolutePath != "/")
        {
            throw new ArgumentException($"The {description} must point at the server root path.", nameof(endpoint));
        }

        if (requireLoopback)
        {
            _ = NormalizeBuiltInHostname(endpoint.Host);
        }
    }
}
