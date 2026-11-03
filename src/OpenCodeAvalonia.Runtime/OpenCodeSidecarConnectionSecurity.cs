using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using OpenCodeAvalonia.Core;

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
            "opencode",
            Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
    }

    internal static OpenCodeSidecarConnectionCredentials CreateForTesting(string username, string password)
    {
        return new OpenCodeSidecarConnectionCredentials(username, password);
    }

    internal static OpenCodeSidecarConnectionCredentials FromNativeConnection(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        return new OpenCodeSidecarConnectionCredentials("opencode", password);
    }

    public string Redact(string value)
    {
        return OpenCodeSidecarConnectionSecurity.RedactSensitiveText(value, this) ?? value;
    }

    public override string ToString()
    {
        return "<redacted OpenCode sidecar credentials>";
    }
}

internal static class OpenCodeSidecarConnectionSecurity
{
    public const string UsernameEnvironmentVariable = "OPENCODE_SERVER_USERNAME";
    public const string PasswordEnvironmentVariable = "OPENCODE_PASSWORD";
    public const string DisableWorkspaceRoutingEnvironmentVariable = "OPENCODE_AVALONIA_DISABLE_WORKSPACE_ROUTING";
    public const string SidecarEnvironmentRootEnvironmentVariable = "OPENCODE_AVALONIA_ENVIRONMENT_ROOT";
    private static readonly string[] UnsupportedInheritedEnvironmentKeys =
    [
        "OPENCODE_AUTO_SHARE",
        "OPENCODE_CLIENT",
        "OPENCODE_AUTH_CONTENT",
        "OPENCODE_CONFIG",
        "OPENCODE_CONFIG_CONTENT",
        "OPENCODE_CONFIG_DIR",
        "OPENCODE_DB",
        "OPENCODE_DISABLE_CHANNEL_DB",
        "OPENCODE_SERVER_PASSWORD",
        "OPENCODE_PASSWORD",
        "OPENCODE_SERVER_USERNAME",
        "OPENCODE_AVALONIA_BUN_PATH",
        DisableWorkspaceRoutingEnvironmentVariable,
        "OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH",
        OpenCodeManagedWslRunnerSupervisor.SidecarEnvironmentRootEnvironmentVariable,
        OpenCodeManagedWslRunnerSupervisor.ParentGracefulShutdownTimeoutMillisecondsEnvironmentVariable,
        OpenCodeManagedWslRunnerSupervisor.StateEnvironmentLabelEnvironmentVariable,
        "OPENCODE_AVALONIA_MANAGED_WSL_STATE_LAYOUT_VERSION",
        "OPENCODE_AVALONIA_MANAGED_WSL_STATE_ENVIRONMENT_ROOT_HASH",
        "OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT",
        "OPENCODE_AVALONIA_UPSTREAM_ROOT",
        "OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH",
        "OPENCODE_AVALONIA_WSL_PACKAGE_ASSET_ROOT",
        SidecarEnvironmentRootEnvironmentVariable,
        "OPENCODE_EXPERIMENTAL",
        "OPENCODE_PERMISSION",
        "OPENCODE_PLUGIN_META_FILE",
        "OPENCODE_PURE",
        "OPENCODE_TUI_CONFIG",
        "OPENCODE_WORKSPACE_ID",
    ];

    private static readonly string[] UnsupportedInheritedEnvironmentPrefixes =
    [
        "OPENCODE_EXPERIMENTAL_",
        "OPENCODE_AVALONIA_NATIVE_",
    ];

    public static OpenCodeSidecarLeaseRequest NormalizeBuiltInRequest(OpenCodeSidecarLeaseRequest request)
    {
        return request with
        {
            Hostname = NormalizeBuiltInHostname(request.Hostname),
            Port = ValidatePort(request.Port),
            AllowNativeApiAccess = request.AllowNativeApiAccess || request.NativeApiConnect
                || string.Equals(Environment.GetEnvironmentVariable(OpenCodeNativeApiAttachment.AccessEnvironmentVariable), "1", StringComparison.Ordinal),
            SidecarEnvironmentRoot = request.AcquisitionKind == OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid
                ? ResolvePrivateSidecarStateRoot(request.SidecarEnvironmentRoot)
                : request.SidecarEnvironmentRoot,
        };
    }

    internal static string ResolvePrivateSidecarStateRoot(string? approvedOverride)
    {
        if (!string.IsNullOrWhiteSpace(approvedOverride))
        {
            return Path.GetFullPath(approvedOverride.Trim());
        }

        var privateDataRoot = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(privateDataRoot))
        {
            privateDataRoot = Path.GetTempPath();
        }

        return Path.GetFullPath(Path.Combine(privateDataRoot, "OpenCodeAvalonia", "sidecar-state"));
    }

    public static Uri ValidateBuiltInEndpoint(Uri endpoint, string configuredHostname, int configuredPort)
    {
        ArgumentNullException.ThrowIfNull(endpoint);

        var normalizedHostname = NormalizeBuiltInHostname(configuredHostname);
        ValidateEndpointShape(endpoint, allowHttps: false, requireLoopback: true, "built-in OpenCode sidecar endpoint");

        if (!HasExplicitPort(endpoint))
        {
            throw new ArgumentException("The built-in OpenCode sidecar endpoint must include an explicit port.", nameof(endpoint));
        }

        if (configuredPort > 0 && endpoint.Port != configuredPort)
        {
            throw new InvalidOperationException(
                $"The built-in OpenCode sidecar reported endpoint port {endpoint.Port}, but the configured port is {configuredPort}.");
        }

        _ = normalizedHostname;
        return endpoint;
    }

    private static bool HasExplicitPort(Uri endpoint)
    {
        var original = endpoint.OriginalString;
        var schemeSeparator = original.IndexOf("://", StringComparison.Ordinal);
        if (schemeSeparator < 0)
        {
            return false;
        }

        var authorityStart = schemeSeparator + 3;
        var authorityEnd = original.Length;
        foreach (var separator in new[] { '/', '?', '#' })
        {
            var index = original.IndexOf(separator, authorityStart);
            if (index >= 0 && index < authorityEnd)
            {
                authorityEnd = index;
            }
        }

        var authority = original[authorityStart..authorityEnd];
        var userInfoEnd = authority.LastIndexOf('@');
        if (userInfoEnd >= 0)
        {
            authority = authority[(userInfoEnd + 1)..];
        }

        if (authority.StartsWith("[", StringComparison.Ordinal))
        {
            var closeBracket = authority.IndexOf(']');
            return closeBracket >= 0
                && closeBracket + 2 < authority.Length
                && authority[closeBracket + 1] == ':'
                && authority[(closeBracket + 2)..].All(char.IsDigit);
        }

        var colon = authority.LastIndexOf(':');
        return colon > 0
            && colon + 1 < authority.Length
            && authority[(colon + 1)..].All(char.IsDigit);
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

        ScrubUnsupportedInheritedEnvironment(startInfo);
        startInfo.Environment[PasswordEnvironmentVariable] = credentials.Password;
    }

    public static void ApplyWslLaunchEnvironment(ProcessStartInfo startInfo, OpenCodeSidecarConnectionCredentials credentials)
    {
        ArgumentNullException.ThrowIfNull(startInfo);
        ArgumentNullException.ThrowIfNull(credentials);

        ApplyWslHostEnvironmentAllowlist(startInfo);
        startInfo.Environment[PasswordEnvironmentVariable] = credentials.Password;
        AppendWslEnvironmentExport(startInfo, PasswordEnvironmentVariable, "u");
    }

    public static void ExportWslEnvironmentVariable(ProcessStartInfo startInfo, string variableName)
    {
        ArgumentNullException.ThrowIfNull(startInfo);
        ArgumentException.ThrowIfNullOrWhiteSpace(variableName);
        AppendWslEnvironmentExport(startInfo, variableName, "u");
    }

    public static void ExportWslPathEnvironmentVariable(ProcessStartInfo startInfo, string variableName)
    {
        ArgumentNullException.ThrowIfNull(startInfo);
        ArgumentException.ThrowIfNullOrWhiteSpace(variableName);
        AppendWslEnvironmentExport(startInfo, variableName, "up");
    }

    private static void AppendWslEnvironmentExport(ProcessStartInfo startInfo, string variableName, string flags)
    {
        var existing = startInfo.Environment.TryGetValue("WSLENV", out var current)
            ? current ?? string.Empty
            : string.Empty;
        var entry = variableName + "/" + flags;
        var entries = existing.Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (entries.Any(item => string.Equals(item, entry, StringComparison.Ordinal)))
        {
            startInfo.Environment["WSLENV"] = existing;
            return;
        }

        startInfo.Environment["WSLENV"] = string.IsNullOrWhiteSpace(existing)
            ? entry
            : existing + ":" + entry;
    }

    internal static void ApplyWslHostEnvironmentAllowlist(ProcessStartInfo startInfo)
    {
        ArgumentNullException.ThrowIfNull(startInfo);

        var allowlisted = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in new[] { "SystemRoot", "WINDIR", "PATH" })
        {
            if (!startInfo.Environment.TryGetValue(key, out var value))
            {
                value = Environment.GetEnvironmentVariable(key);
            }

            if (!string.IsNullOrWhiteSpace(value))
            {
                allowlisted[key] = value;
            }
        }

        startInfo.Environment.Clear();
        foreach (var item in allowlisted)
        {
            if (!string.IsNullOrWhiteSpace(item.Value))
            {
                startInfo.Environment[item.Key] = item.Value!;
            }
        }
    }

    internal static void ScrubUnsupportedInheritedEnvironment(ProcessStartInfo startInfo)
    {
        foreach (var key in startInfo.Environment.Keys.Where(IsUnsupportedInheritedEnvironmentKey).ToArray())
        {
            startInfo.Environment.Remove(key);
        }
    }

    private static bool IsUnsupportedInheritedEnvironmentKey(string key)
    {
        return UnsupportedInheritedEnvironmentKeys.Contains(key, StringComparer.OrdinalIgnoreCase)
               || UnsupportedInheritedEnvironmentPrefixes.Any(prefix => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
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

    internal static HttpClient CreateNoRedirectHttpClient(Uri endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        return new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false })
        {
            BaseAddress = endpoint,
            Timeout = Timeout.InfiniteTimeSpan,
        };
    }

    internal static void EnsureExactResponseUri(Uri expected, HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(response);
        var actual = response.RequestMessage?.RequestUri;
        if (actual is not null && actual != expected)
        {
            throw new InvalidOperationException("OpenCode request redirected unexpectedly.");
        }
    }

    public static string? RedactSensitiveText(string? value, OpenCodeSidecarConnectionCredentials? credentials)
    {
        if (string.IsNullOrEmpty(value) || credentials is null)
        {
            return value;
        }

        var authorization = credentials.Authorization.ToString();
        var authorizationParameter = credentials.Authorization.Parameter;
        var exactReplacements = new List<(string Source, string Replacement)>
        {
            (authorization, "Basic <redacted>"),
            (credentials.Password, "<redacted>"),
        };
        var encodedReplacements = new List<(string Source, string Replacement)>
        {
            (Uri.EscapeDataString(authorization), "Basic%20<redacted>"),
            (Uri.EscapeDataString(credentials.Password), "<redacted>"),
        };

        if (!string.IsNullOrEmpty(authorizationParameter))
        {
            var encodedAuthorizationParameter = Uri.EscapeDataString(authorizationParameter);
            exactReplacements.Add((authorizationParameter, "<redacted>"));
            encodedReplacements.Add((encodedAuthorizationParameter, "<redacted>"));
            encodedReplacements.Add(("Basic+" + encodedAuthorizationParameter, "Basic+<redacted>"));
        }

        var redacted = value;
        foreach (var replacement in exactReplacements
                      .Where(static replacement => !string.IsNullOrEmpty(replacement.Source))
                      .DistinctBy(static replacement => replacement.Source)
                      .OrderByDescending(static replacement => replacement.Source.Length))
        {
            redacted = redacted.Replace(replacement.Source, replacement.Replacement, StringComparison.Ordinal);
        }

        foreach (var replacement in encodedReplacements
                     .Where(static replacement => !string.IsNullOrEmpty(replacement.Source))
                     .DistinctBy(static replacement => replacement.Source)
                     .OrderByDescending(static replacement => replacement.Source.Length))
        {
            redacted = ReplacePercentEncodedSensitiveText(redacted, replacement.Source, replacement.Replacement);
        }

        return RedactAuthTokenQuery(redacted);
    }

    private static string RedactAuthTokenQuery(string value)
    {
        return Regex.Replace(
            value,
            "(?<=[?&]auth_token=)[^&#\\s]+",
            "<redacted>",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private static string ReplacePercentEncodedSensitiveText(string value, string source, string replacement)
    {
        var pattern = BuildPercentEncodedLiteralPattern(source);
        return Regex.Replace(value, pattern, replacement, RegexOptions.CultureInvariant);
    }

    private static string BuildPercentEncodedLiteralPattern(string source)
    {
        var builder = new StringBuilder(source.Length * 2);
        for (var i = 0; i < source.Length; i++)
        {
            if (source[i] == '%'
                && i + 2 < source.Length
                && IsHexDigit(source[i + 1])
                && IsHexDigit(source[i + 2]))
            {
                builder.Append('%');
                AppendHexDigitPattern(builder, source[i + 1]);
                AppendHexDigitPattern(builder, source[i + 2]);
                i += 2;
                continue;
            }

            builder.Append(Regex.Escape(source[i].ToString()));
        }

        return builder.ToString();
    }

    private static void AppendHexDigitPattern(StringBuilder builder, char value)
    {
        if (value is >= '0' and <= '9')
        {
            builder.Append(value);
            return;
        }

        builder.Append('[');
        builder.Append(char.ToUpperInvariant(value));
        builder.Append(char.ToLowerInvariant(value));
        builder.Append(']');
    }

    private static bool IsHexDigit(char value)
    {
        return value is >= '0' and <= '9'
            or >= 'A' and <= 'F'
            or >= 'a' and <= 'f';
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
            ValidateBuiltInEndpointHost(endpoint.Host);
        }
    }

    private static void ValidateBuiltInEndpointHost(string hostname)
    {
        var trimmed = (hostname ?? string.Empty).Trim();
        if (trimmed.Length >= 2 && trimmed[0] == '[' && trimmed[^1] == ']')
        {
            trimmed = trimmed[1..^1];
        }

        if (IPAddress.TryParse(trimmed, out var address))
        {
            if (address.Equals(IPAddress.Loopback) || address.Equals(IPAddress.IPv6Loopback))
            {
                return;
            }

            throw new ArgumentException(
                "Built-in OpenCode sidecar endpoints must report only 127.0.0.1, localhost, or ::1.",
                nameof(hostname));
        }

        _ = NormalizeBuiltInHostname(trimmed);
    }
}
