using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;

namespace OpenCodeAvalonia.Runtime;

internal sealed class OpenCodeNativeProfileBusyException : InvalidOperationException
{
    internal OpenCodeNativeProfileBusyException() : base("The private native profile is already owned. Attachment may be disabled, incompatible, or not ready.") { }
}

// Deliberately internal: only the explicit launcher connection channel may emit
// these credentials. Ordinary runtime/control/provenance surfaces stay secret-free.
internal sealed class OpenCodeNativeApiConnection
{
    internal required Uri Endpoint { get; init; }
    internal required OpenCodeSidecarConnectionCredentials Credentials { get; init; }
    internal required string Id { get; init; }
    internal required string Version { get; init; }
    internal required int ProcessId { get; init; }
    internal required bool Borrowed { get; init; }
    internal required string Source { get; init; }
    internal required string Sha256 { get; init; }
    internal required string RuntimeIdentifier { get; init; }
    public override string ToString() => "<privileged native API connection>";
}

internal static class OpenCodeNativeApiAttachment
{
    internal const string Marker = "__OCA_NATIVE_CONNECTION__ ";
    internal const string BusyMarker = "__OCA_NATIVE_PROFILE_BUSY__";
    internal const string AccessEnvironmentVariable = "OPENCODE_AVALONIA_NATIVE_API_ACCESS";
    internal const string ModeEnvironmentVariable = "OPENCODE_AVALONIA_NATIVE_API_MODE";
    internal const string SourceEnvironmentVariable = "OPENCODE_AVALONIA_NATIVE_SOURCE";
    internal const string HashEnvironmentVariable = "OPENCODE_AVALONIA_NATIVE_SHA256";
    internal const string RidEnvironmentVariable = "OPENCODE_AVALONIA_NATIVE_RID";

    internal static void ApplyEnvironment(ProcessStartInfo startInfo, OpenCodeSidecarLeaseRequest request,
        string source, string sha256, string rid)
    {
        startInfo.Environment[AccessEnvironmentVariable] = request.AllowNativeApiAccess ? "1" : "0";
        startInfo.Environment[ModeEnvironmentVariable] = request.NativeApiConnect ? "connect" : "owner";
        startInfo.Environment[SourceEnvironmentVariable] = source;
        startInfo.Environment[HashEnvironmentVariable] = sha256;
        startInfo.Environment[RidEnvironmentVariable] = rid;
        if (request.AcquisitionKind == Core.OpenCodeRuntimeAcquisitionKind.ManagedWsl)
        {
            foreach (var key in new[] { AccessEnvironmentVariable, ModeEnvironmentVariable, SourceEnvironmentVariable, HashEnvironmentVariable, RidEnvironmentVariable })
                OpenCodeSidecarConnectionSecurity.ExportWslEnvironmentVariable(startInfo, key);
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

    internal static OpenCodeNativeApiConnection ReadConnection(string line, ProcessStartInfo startInfo)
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
            var endpoint = OpenCodeSidecarConnectionSecurity.ValidateBuiltInEndpoint(
                new Uri(value.GetProperty("url").GetString()!, UriKind.Absolute), "127.0.0.1", 0);
            var id = value.GetProperty("id").GetString()!;
            var version = value.GetProperty("version").GetString()!;
            var pid = value.GetProperty("pid").GetInt32();
            if (string.IsNullOrWhiteSpace(id) || version != OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion || pid <= 0)
                throw new InvalidOperationException();
            return new OpenCodeNativeApiConnection
            {
                Endpoint = endpoint,
                Credentials = OpenCodeSidecarConnectionCredentials.FromNativeConnection(value.GetProperty("password").GetString()!),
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
