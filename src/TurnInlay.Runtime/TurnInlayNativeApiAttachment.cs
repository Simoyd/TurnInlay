using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;

namespace TurnInlay.Runtime;

internal sealed class TurnInlayNativeProfileBusyException : InvalidOperationException
{
    internal TurnInlayNativeProfileBusyException() : base("The private native profile is already owned. Attachment may be disabled, incompatible, or not ready.") { }
}

// Deliberately internal: only the explicit launcher connection channel may emit
// these credentials. Ordinary runtime/control/provenance surfaces stay secret-free.
internal sealed class TurnInlayNativeApiConnection
{
    internal required Uri Endpoint { get; init; }
    internal required TurnInlaySidecarConnectionCredentials Credentials { get; init; }
    internal required string Id { get; init; }
    internal required string Version { get; init; }
    internal required int ProcessId { get; init; }
    internal required bool Borrowed { get; init; }
    internal required string Source { get; init; }
    internal required string Sha256 { get; init; }
    internal required string RuntimeIdentifier { get; init; }
    public override string ToString() => "<privileged native API connection>";
}

internal static class TurnInlayNativeApiAttachment
{
    internal const string Marker = "__TURNINLAY_NATIVE_CONNECTION__ ";
    internal const string BusyMarker = "__TURNINLAY_NATIVE_PROFILE_BUSY__";
    internal const string ModeEnvironmentVariable = "TURNINLAY_NATIVE_API_MODE";
    internal const string SourceEnvironmentVariable = "TURNINLAY_NATIVE_SOURCE";
    internal const string HashEnvironmentVariable = "TURNINLAY_NATIVE_SHA256";
    internal const string RidEnvironmentVariable = "TURNINLAY_NATIVE_RID";

    internal static void ApplyEnvironment(ProcessStartInfo startInfo, TurnInlaySidecarLeaseRequest request,
        string source, string sha256, string rid)
    {
        startInfo.Environment[ModeEnvironmentVariable] = request.NativeApiConnect ? "connect" : "owner";
        startInfo.Environment[SourceEnvironmentVariable] = source;
        startInfo.Environment[HashEnvironmentVariable] = sha256;
        startInfo.Environment[RidEnvironmentVariable] = rid;
        if (request.AcquisitionKind == Core.TurnInlayRuntimeAcquisitionKind.ManagedWsl)
        {
            foreach (var key in new[] { ModeEnvironmentVariable, SourceEnvironmentVariable, HashEnvironmentVariable, RidEnvironmentVariable })
                TurnInlaySidecarConnectionSecurity.ExportWslEnvironmentVariable(startInfo, key);
        }
    }

    internal static bool IsConnect(ProcessStartInfo startInfo) =>
        startInfo.Environment.TryGetValue(ModeEnvironmentVariable, out var mode) && mode == "connect";

    internal static void ProtectRegistrationDirectory(string profileRoot)
    {
        var directory = Directory.CreateDirectory(Path.Combine(profileRoot, "state"));
        if (OperatingSystem.IsWindows())
        {
            var user = WindowsIdentity.GetCurrent().User
                ?? throw new InvalidOperationException("Private native API requires a local user identity.");
            var security = new DirectorySecurity();
            security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
            security.AddAccessRule(new FileSystemAccessRule(user, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None, AccessControlType.Allow));
            directory.SetAccessControl(security);
        }
        else
        {
            File.SetUnixFileMode(directory.FullName, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    internal static TurnInlayNativeApiConnection ReadConnection(string line, ProcessStartInfo startInfo)
    {
        try
        {
            using var doc = JsonDocument.Parse(line[Marker.Length..]);
            var value = doc.RootElement;
            var identity = value.GetProperty("identity");
            var source = identity.GetProperty("source").GetString()!;
            var sha256 = identity.GetProperty("sha256").GetString()!;
            var rid = identity.GetProperty("rid").GetString()!;
            if (source != startInfo.Environment[SourceEnvironmentVariable]
                || sha256 != startInfo.Environment[HashEnvironmentVariable]
                || rid != startInfo.Environment[RidEnvironmentVariable])
                throw new InvalidOperationException();
            var endpoint = TurnInlaySidecarConnectionSecurity.ValidateBuiltInEndpoint(
                new Uri(value.GetProperty("url").GetString()!, UriKind.Absolute), "127.0.0.1", 0);
            var id = value.GetProperty("id").GetString()!;
            var version = value.GetProperty("version").GetString()!;
            var pid = value.GetProperty("pid").GetInt32();
            if (string.IsNullOrWhiteSpace(id) || version != TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion || pid <= 0)
                throw new InvalidOperationException();
            return new TurnInlayNativeApiConnection
            {
                Endpoint = endpoint,
                Credentials = TurnInlaySidecarConnectionCredentials.FromNativeConnection(value.GetProperty("password").GetString()!),
                Id = id, Version = version, ProcessId = pid,
                Borrowed = value.GetProperty("borrowed").GetBoolean(),
                Source = source, Sha256 = sha256, RuntimeIdentifier = rid,
            };
        }
        catch (Exception)
        {
            // Never preserve parser exceptions or input from this privileged channel.
            throw new InvalidOperationException("Invalid private native API connection response.");
        }
    }
}
