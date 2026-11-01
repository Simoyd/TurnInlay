using System.Net;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace OpenCodeAvalonia.DumpMcp;

public sealed record Limits
{
    public int IdleSeconds { get; init; } = 900;
    public int MaxSessions { get; init; } = 8;
    public int CleanupSeconds { get; init; } = 5;
    public long OutputBytes { get; init; } = 64L * 1024 * 1024;
    public int RetainedResults { get; init; } = 16;
    public long RetainedBytes { get; init; } = 512L * 1024 * 1024;
    // Supplementary Unicode can serialize as twelve ASCII bytes per scalar. Leave room for
    // the fixed probe receipt under the current client's 50 KiB decoded-text default.
    public int PageScalars { get; init; } = 2048;
    public int DiscoveryEntries { get; init; } = 16;

    public void Validate()
    {
        if (IdleSeconds <= 0 || MaxSessions <= 0 || CleanupSeconds <= 0 || OutputBytes <= 0 ||
            RetainedResults <= 0 || RetainedBytes < OutputBytes || PageScalars is < 2 or > 2048 ||
            DiscoveryEntries is <= 0 or > 16)
            throw new BoundaryException("invalid_limits");
    }
}

public sealed record ServerConfiguration
{
    public required string BindAddress { get; init; }
    public int Port { get; init; } = 47831;
    public required string AllowedPeer { get; init; }
    public required string StateRoot { get; init; }
    public Limits Limits { get; init; } = new();
    // Supplied by the Windows operator starter, never by an MCP request or a backend selector.
    [JsonIgnore] public string? CdbPath { get; init; }
    [JsonIgnore] public string AnalyzerPath => CdbPath ?? throw new BoundaryException("cdb_missing_install_debugging_tools_x64");
    // Resolve in the server's user context, before the analyzer gets its isolated home.
    // This is an installed dependency, not a service-owned copy or an MCP-selectable path.
    [JsonIgnore] public string SosPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".dotnet", "sos", "sos.dll");
    [JsonIgnore] public string ResultsRoot => Path.Combine(StateRoot, "results");
    [JsonIgnore] public string Host => new Uri($"http://{AddressForUri}:{Port}").Authority;
    [JsonIgnore] public string AddressForUri => IPAddress.Parse(BindAddress).AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6 ? $"[{BindAddress}]" : BindAddress;

    public static ServerConfiguration Load(string file)
    {
        SafePaths.Check(file);
        if (new FileInfo(file).Length > 16 * 1024) throw new BoundaryException("invalid_configuration");
        // Accept only these retired fields at the persisted settings boundary. Do not
        // loosen the shared strict receipt/worker decoder or rewrite the operator's file.
        var settings = JsonNode.Parse(File.ReadAllText(file)) as JsonObject
            ?? throw new BoundaryException("invalid_configuration");
        foreach (var property in settings.ToArray())
        {
            if (property.Key.Equals("inbox", StringComparison.OrdinalIgnoreCase)) settings.Remove(property.Key);
            if (property.Key.Equals("limits", StringComparison.OrdinalIgnoreCase) && property.Value is JsonObject limits)
                foreach (var limit in limits.ToArray())
                    if (limit.Key.Equals("deadlineSeconds", StringComparison.OrdinalIgnoreCase)) limits.Remove(limit.Key);
        }
        var config = settings.Deserialize<ServerConfiguration>(JsonDefaults.Options)
            ?? throw new BoundaryException("invalid_configuration");
        config.Validate();
        return config;
    }

    public void Validate()
    {
        Limits.Validate();
        if (!IPAddress.TryParse(BindAddress, out var bind) || !IPAddress.TryParse(AllowedPeer, out var peer) ||
            bind.Equals(IPAddress.Any) || bind.Equals(IPAddress.IPv6Any) ||
            peer.Equals(IPAddress.Any) || peer.Equals(IPAddress.IPv6Any) || Port is < 1024 or > 65535)
            throw new BoundaryException("invalid_endpoint");
        if (!IPAddress.IsLoopback(bind) && !NetworkInterface.GetAllNetworkInterfaces()
                .SelectMany(n => n.GetIPProperties().UnicastAddresses).Any(a => a.Address.Equals(bind)))
            throw new BoundaryException("bind_address_not_local");
        SafePaths.Check(StateRoot);
        if (!Directory.Exists(StateRoot))
            throw new BoundaryException("invalid_roots");
        PrivateFiles.RequirePrivate(StateRoot);
    }
}

public static class JsonDefaults
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() }
    };
}

public sealed class BoundaryException(string code) : Exception(code)
{
    public string Code { get; } = code;
}

public static class RequestBoundary
{
    public static Func<HttpContext, RequestDelegate, Task> Create(ServerConfiguration config, string token)
    {
        if (token.Length != 64 || !token.All(char.IsAsciiHexDigit)) throw new BoundaryException("invalid_token");
        var expected = SHA256.HashData(Encoding.ASCII.GetBytes("Bearer " + token));
        var peer = IPAddress.Parse(config.AllowedPeer).MapToIPv6();
        return async (context, next) =>
        {
            // No forwarded-header middleware: the socket peer is the authority.
            if (context.Request.Headers.ContainsKey("Origin") ||
                !string.Equals(context.Request.Host.Value, config.Host, StringComparison.OrdinalIgnoreCase) ||
                context.Connection.RemoteIpAddress?.MapToIPv6().Equals(peer) != true)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            var header = context.Request.Headers.Authorization;
            if (header.Count != 1 || header[0]?.Length != 71 ||
                !CryptographicOperations.FixedTimeEquals(expected, SHA256.HashData(Encoding.UTF8.GetBytes(header[0]!))))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }
            context.Response.Headers.CacheControl = "no-store";
            await next(context);
        };
    }
}

public static class SafePaths
{
    public static void Check(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith("\\\\", StringComparison.Ordinal) ||
            path.Contains('"') || path.Contains('\r') || path.Contains('\n') ||
            path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(p => p is "." or "..") ||
            (OperatingSystem.IsWindows() && (path.Length < 3 || path[1] != ':' || path[2] != '\\' || path[2..].Contains(':'))))
            throw new BoundaryException("unsafe_path");
        var current = Path.GetFullPath(path);
        while (!string.IsNullOrEmpty(current))
        {
            if (File.Exists(current) || Directory.Exists(current))
            {
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new BoundaryException("reparse_path");
            }
            current = Path.GetDirectoryName(current);
        }
    }

    public static string Child(string root, string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name is "." or ".." ||
            name.IndexOfAny(['/', '\\', ':', '\0']) >= 0 || name.EndsWith('.') || name.EndsWith(' '))
            throw new BoundaryException("unsafe_name");
        var path = Path.Combine(root, name);
        Check(path);
        return path;
    }

    public static string Id(string id)
    {
        if (id is null || id.Length != 32 || !id.All(c => char.IsAsciiHexDigit(c) && !char.IsUpper(c)))
            throw new BoundaryException("invalid_id");
        return id;
    }
}
