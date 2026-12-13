using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenCodeAvalonia.Core;
using LauncherProgram = OpenCodeAvalonia.OpenCodeLauncher.Program;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class NativeApiAttachmentTests
{
    [Fact]
    public void InheritedAccessEnvironmentCannotGrantAConnectionScope()
    {
        const string legacyAccessVariable = "OPENCODE_AVALONIA_NATIVE_API_ACCESS";
        var previous = Environment.GetEnvironmentVariable(legacyAccessVariable);
        try
        {
            Environment.SetEnvironmentVariable(legacyAccessVariable, "1");
            var request = new OpenCodeSidecarLeaseRequest(Path.GetTempPath(), "127.0.0.1", 0, true);
            Assert.False(OpenCodeSidecarConnectionSecurity.NormalizeBuiltInRequest(request).NativeApiConnect);
            var implicitConnect = OpenCodeSidecarConnectionSecurity.NormalizeBuiltInRequest(request with { NativeApiConnect = true });
            Assert.True(implicitConnect.NativeApiConnect);
            Assert.NotEqual(Key(request), Key(implicitConnect));
        }
        finally { Environment.SetEnvironmentVariable(legacyAccessVariable, previous); }

        static OpenCodeSidecarLeaseKey Key(OpenCodeSidecarLeaseRequest request) => OpenCodeSidecarLeaseKeyFactory.Create(
            request, "fixture", OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
            OpenCodeRuntimeSidecarIdentityKind.Dev, OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit);
    }

    [Theory]
    [InlineData("source")]
    [InlineData("sha256")]
    [InlineData("rid")]
    [InlineData("url")]
    [InlineData("password")]
    [InlineData("version")]
    [InlineData("pid")]
    public void InvalidPrivilegedFramesFailWithoutRetainingSecrets(string field)
    {
        var info = new ProcessStartInfo();
        var identity = new JsonObject { ["source"] = new string('a', 40), ["sha256"] = new string('b', 64), ["rid"] = "linux-x64" };
        info.Environment[OpenCodeNativeApiAttachment.SourceEnvironmentVariable] = identity["source"]!.ToString();
        info.Environment[OpenCodeNativeApiAttachment.HashEnvironmentVariable] = identity["sha256"]!.ToString();
        info.Environment[OpenCodeNativeApiAttachment.RidEnvironmentVariable] = identity["rid"]!.ToString();
        const string secret = "synthetic-frame-secret";
        var frame = new JsonObject
        {
            ["identity"] = identity, ["url"] = "http://127.0.0.1:12345/", ["password"] = secret,
            ["id"] = "fixture", ["version"] = OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
            ["pid"] = 123, ["borrowed"] = true,
        };
        if (identity.ContainsKey(field)) identity[field] = "mismatch";
        else frame[field] = field == "pid" ? JsonValue.Create(-1) : JsonValue.Create(field == "password" ? "" : secret);
        var error = Assert.Throws<InvalidOperationException>(() => OpenCodeNativeApiAttachment.ReadConnection(
            OpenCodeNativeApiAttachment.Marker + frame.ToJsonString(), info));
        Assert.DoesNotContain(secret, error.ToString());
        Assert.Null(error.InnerException);
    }

    [Fact]
    public void NativeIdentityControlsCannotBeInheritedIntoAnotherLaunch()
    {
        var info = new ProcessStartInfo();
        foreach (var key in new[] { "OPENCODE_AVALONIA_NATIVE_API_ACCESS", OpenCodeNativeApiAttachment.ModeEnvironmentVariable,
                     OpenCodeNativeApiAttachment.SourceEnvironmentVariable, OpenCodeNativeApiAttachment.HashEnvironmentVariable, OpenCodeNativeApiAttachment.RidEnvironmentVariable })
            info.Environment[key] = "untrusted-inherited";
        OpenCodeSidecarConnectionSecurity.ApplyLaunchEnvironment(info, OpenCodeSidecarConnectionCredentials.Generate());
        Assert.DoesNotContain(info.Environment.Keys, key => key.StartsWith("OPENCODE_AVALONIA_NATIVE_", StringComparison.Ordinal));
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task OfflineNativeApiWriteIsPresentOnNextFrontendStartup()
    {
        using var fixture = new NativeApiFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        int pid;
        await using (var connection = await fixture.ConnectAsync(deadline.Token))
        {
            pid = connection.ProcessId;
            Assert.False(connection.Borrowed);
            var first = await connection.SendAsync(HttpMethod.Post, "/api/credential", new
            {
                integrationID = "openai", label = "fixture A", value = new { type = "key", key = "synthetic-key-A" },
            }, deadline.Token);
            var second = await connection.SendAsync(HttpMethod.Post, "/api/credential", new
            {
                integrationID = "openai", label = "fixture B", activate = false, value = new { type = "key", key = "synthetic-key-B" },
            }, deadline.Token);
            await connection.SendAsync(HttpMethod.Post, "/api/credential/" + second!["data"]!["id"] + "/activate", null, deadline.Token);
            var entries = (await connection.SendAsync(HttpMethod.Get, "/api/credential", null, deadline.Token))!["data"]!.AsArray();
            Assert.Equal("fixture B", Assert.Single(entries, entry => entry!["active"]!.GetValue<bool>())!["label"]!.GetValue<string>());
            Assert.NotNull(first);
        }
        await ProviderSetupTests.AssertStoppedAsync(pid, deadline.Token);
        await using var owner = await fixture.StartOwnerAsync(false, deadline.Token);
        using var client = fixture.OwnerClient(owner);
        var saved = await client.GetFromJsonAsync<JsonObject>("/api/credential", deadline.Token);
        Assert.Equal("fixture B", Assert.Single(saved!["data"]!.AsArray(), entry => entry!["active"]!.GetValue<bool>())!["label"]!.GetValue<string>());
        Assert.False(File.Exists(fixture.Registration));
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task BorrowerUsesEnabledRuntimeAndCannotStopItsOwner()
    {
        using var fixture = new NativeApiFixture();
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await fixture.ConfigureAccessAsync(true, deadline.Token);
        await using var session = new OpenCodeRuntimeSession(new()
        {
            WorkspacePath = fixture.Root, PrivateSidecarStateRoot = fixture.Profile,
            PureMode = true, RestoreLatestAutosaveOnStart = false,
        });
        await session.InitializeAsync(deadline.Token);
        await using (var connection = await fixture.ConnectAsync(deadline.Token))
        {
            Assert.True(connection.Borrowed);
            var registration = JsonNode.Parse(await File.ReadAllTextAsync(fixture.Registration, deadline.Token))!;
            Assert.Equal(registration["pid"]!.GetValue<int>(), connection.ProcessId);
            if (!OperatingSystem.IsWindows())
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(fixture.Registration));
            var info = await connection.SendAsync(HttpMethod.Get, "/api/info", null, deadline.Token);
            Assert.Equal(connection.ProcessId, info!["pid"]!.GetValue<int>());
        }
        await session.AppendVisibleContextAsync(new("fixture after borrower disposal"), deadline.Token);
        Assert.NotEmpty(session.SessionId);
        Assert.NotEqual(OpenCodeSessionState.Faulted, session.State);
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task DisabledOwnerRejectsBorrowingWithoutLaunchingAnotherServer()
    {
        using var fixture = new NativeApiFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await using var owner = await fixture.StartOwnerAsync(false, deadline.Token);
        await fixture.AssertConnectRejectedAsync(deadline.Token);
        using var client = fixture.OwnerClient(owner);
        Assert.NotNull(await client.GetFromJsonAsync<JsonObject>("/api/info", deadline.Token));
        Assert.False(File.Exists(fixture.Registration));
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task ProfileJsoncOverridesJsonWithoutProjectOrEnvironmentPermission()
    {
        using var fixture = new NativeApiFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await File.WriteAllTextAsync(Path.Combine(fixture.Root, "opencode.json"), NativeApiFixture.AccessConfig(true), deadline.Token);
        await fixture.ConfigureAccessAsync(true, deadline.Token);
        var jsonc = Path.Combine(fixture.Profile, "config", "opencode.jsonc");
        const string disabled = "// higher-priority profile permission\n{\"experimental\":{\"avalonia\":{\"native_api_access\":false,},},}";
        await File.WriteAllTextAsync(jsonc, disabled, deadline.Token);
        await using (var owner = await fixture.StartOwnerAsync(null, deadline.Token))
        {
            Assert.False(File.Exists(fixture.Registration));
            await fixture.AssertConnectRejectedAsync(deadline.Token);
            Assert.Equal(disabled, await File.ReadAllTextAsync(jsonc, deadline.Token));
        }
        await File.WriteAllTextAsync(jsonc, "// enabled at next startup\n" + NativeApiFixture.AccessConfig(true), deadline.Token);
        await using (var owner = await fixture.StartOwnerAsync(null, deadline.Token))
        {
            await using var connection = await fixture.ConnectAsync(deadline.Token);
            Assert.True(connection.Borrowed);
            // Saving permission changes doesn't revoke or republish a live owner.
            await File.WriteAllTextAsync(jsonc, disabled, deadline.Token);
            Assert.NotNull(await connection.SendAsync(HttpMethod.Get, "/api/info", null, deadline.Token));
            Assert.True(File.Exists(fixture.Registration));
        }
        await using var restarted = await fixture.StartOwnerAsync(null, deadline.Token);
        Assert.False(File.Exists(fixture.Registration));
    }

    [Theory, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    [InlineData("{\"experimental\":{\"avalonia\":{\"native_api_access\":\"true\"}},\"secret\":\"synthetic-redaction-marker\"}")]
    [InlineData("{\"secret\":\"synthetic-redaction-marker\",")]
    public async Task InvalidProfilePermissionFailsClosedWithoutDisclosingConfig(string config)
    {
        using var fixture = new NativeApiFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var file = Path.Combine(fixture.Profile, "config", "opencode.json");
        await File.WriteAllTextAsync(file, config, deadline.Token);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.StartOwnerAsync(null, deadline.Token));
        Assert.DoesNotContain("synthetic-redaction-marker", error.ToString());
        Assert.False(File.Exists(fixture.Registration));
        Assert.Equal(config, await File.ReadAllTextAsync(file, deadline.Token));
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task MissingProfilePermissionIgnoresProjectAndRetiredEnvironmentOptIns()
    {
        using var fixture = new NativeApiFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await File.WriteAllTextAsync(Path.Combine(fixture.Root, "opencode.json"), NativeApiFixture.AccessConfig(true), deadline.Token);
        var previous = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_NATIVE_API_ACCESS");
        try
        {
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_NATIVE_API_ACCESS", "1");
            await using var owner = await fixture.StartOwnerAsync(null, deadline.Token);
            Assert.False(File.Exists(fixture.Registration));
            await fixture.AssertConnectRejectedAsync(deadline.Token);
        }
        finally { Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_NATIVE_API_ACCESS", previous); }
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task TemporaryOwnerContentionDoesNotLatchOtherProfilesOrPreventLaterStartup()
    {
        using var fixture = new NativeApiFixture();
        using var other = new NativeApiFixture();
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var connection = await fixture.ConnectAsync(deadline.Token);
        await using var same = new OpenCodeRuntimeSession(new()
        {
            WorkspacePath = fixture.Root, PrivateSidecarStateRoot = fixture.Profile, PureMode = true, RestoreLatestAutosaveOnStart = false,
        });
        try
        {
            await Assert.ThrowsAsync<OpenCodeNativeProfileBusyException>(() => same.InitializeAsync(deadline.Token));
            await using var independent = new OpenCodeRuntimeSession(new()
            {
                WorkspacePath = other.Root, PrivateSidecarStateRoot = other.Profile, PureMode = true, RestoreLatestAutosaveOnStart = false,
            });
            await independent.InitializeAsync(deadline.Token);
            Assert.NotEqual(OpenCodeSessionState.Faulted, independent.State);
        }
        finally { await connection.DisposeAsync(); }
        await ProviderSetupTests.AssertStoppedAsync(connection.ProcessId, deadline.Token);
        await same.InitializeAsync(deadline.Token);
        Assert.NotEqual(OpenCodeSessionState.Faulted, same.State);
    }

    [LinuxProcessFact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task OwnerDeathReleasesProfileLockAndStaleGrantIsNotReused()
    {
        using var fixture = new NativeApiFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var first = await fixture.ConnectAsync(deadline.Token);
        try
        {
            using var process = Process.GetProcessById(first.ProcessId);
            process.Kill();
            await ProviderSetupTests.AssertStoppedAsync(first.ProcessId, deadline.Token);
            Assert.True(File.Exists(fixture.Registration));
            await using var second = await fixture.ConnectAsync(deadline.Token);
            Assert.False(second.Borrowed);
            Assert.NotEqual(first.ProcessId, second.ProcessId);
            Assert.NotNull(await second.SendAsync(HttpMethod.Get, "/api/info", null, deadline.Token));
        }
        finally { await first.DisposeAsync(); }
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task GenericScopeSupportsPluginRpcEventsAndWorkBeyondPromptAdmission()
    {
        using var fixture = new NativeApiFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await using var provider = new ScriptedNativeProvider();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        provider.BeforeReply = async (body, token) =>
        {
            if (!body.Contains("Reply with only the title.", StringComparison.Ordinal))
            {
                entered.TrySetResult();
                await release.Task.WaitAsync(token);
            }
        };
        await fixture.ConfigureProviderAndPluginAsync(provider.Url, deadline.Token);
        await using var connection = await fixture.ConnectAsync(deadline.Token);
        try
        {
            // Native handlers expose the currently loaded inventory; the one-shot caller
            // waits for its exact local plugin before invoking its RPC once.
            var plugins = (await NativeApiFixture.ReadWhenAsync(connection.Client,
                "/api/plugin?location[directory]=" + Uri.EscapeDataString(fixture.Root),
                result => result["data"]!.AsArray().Any(item => item?["source"]?["type"]?.ToString() == "local"
                    && item["state"]?["status"]?.ToString() == "active"), deadline.Token))["data"]!.AsArray();
            var rpc = await connection.SendAsync(HttpMethod.Post, "/api/rpc/native-api-fixture/echo", new { input = new { value = "native RPC" } }, deadline.Token);
            Assert.Equal("native RPC", rpc!["output"]!["value"]!.GetValue<string>());
            var plugin = Assert.Single(plugins, item => item?["source"]?["type"]?.ToString() == "local");
            Assert.True(plugin!["state"]!["status"]!.ToString() == "active", "Synthetic plugin load failed: " + plugin["state"]!["error"]?.ToString());
            using var events = await connection.Client.GetAsync("/api/event", HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            events.EnsureSuccessStatusCode();
            using var reader = new StreamReader(await events.Content.ReadAsStreamAsync(deadline.Token));
            var frame = await reader.ReadLineAsync(deadline.Token);
            Assert.Contains("server.connected", frame);
            var session = await connection.SendAsync(HttpMethod.Post, "/api/session", new
            {
                location = new { directory = fixture.Root }, model = new { providerID = "native-fixture", id = "probe-model" },
            }, deadline.Token);
            var id = session!["data"]!["id"]!.ToString();
            await connection.SendAsync(HttpMethod.Post, "/api/session/" + id + "/prompt", new { text = "held native API fixture" }, deadline.Token);
            await entered.Task.WaitAsync(deadline.Token);
            Assert.False(connection.Process.HasExited);
            Assert.NotNull(await connection.SendAsync(HttpMethod.Get, "/api/info", null, deadline.Token));
            release.TrySetResult();
            await connection.SendAsync(HttpMethod.Post, "/api/experimental/session/" + id + "/wait", new { }, deadline.Token);
            var messages = await connection.SendAsync(HttpMethod.Get, "/api/session/" + id + "/message", null, deadline.Token);
            Assert.Contains("native fixture reply", messages!.ToJsonString());
            if (OperatingSystem.IsLinux())
            {
                await connection.SendAsync(HttpMethod.Post, "/api/session/" + id + "/shell", new
                {
                    command = "test -z \"$OPENCODE_AVALONIA_NATIVE_API_ACCESS$OPENCODE_AVALONIA_NATIVE_API_MODE$OPENCODE_AVALONIA_NATIVE_SOURCE$OPENCODE_AVALONIA_NATIVE_SHA256$OPENCODE_AVALONIA_NATIVE_RID$OPENCODE_PASSWORD\" && printf native-env-clean",
                }, deadline.Token);
                messages = await connection.SendAsync(HttpMethod.Get, "/api/session/" + id + "/message", null, deadline.Token);
                var shell = Assert.Single(messages!["data"]!.AsArray(), item => item?["type"]?.ToString() == "shell");
                Assert.Equal(0, shell!["exit"]!.GetValue<int>());
                Assert.Equal("native-env-clean", shell["output"]!["output"]!.GetValue<string>());
            }
        }
        finally { release.TrySetResult(); }
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task TamperedIdentityOrUnsafeRegistrationCannotAuthorizeAttachment()
    {
        using var fixture = new NativeApiFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await using var owner = await fixture.StartOwnerAsync(true, deadline.Token);
        var original = await File.ReadAllTextAsync(fixture.Registration, deadline.Token);
        try
        {
            foreach (var field in new[] { "source", "sha256", "rid", "url" })
            {
                var registration = JsonNode.Parse(original)!;
                if (field == "url") registration[field] = "http://example.invalid:12345/";
                else registration["identity"]![field] = "incompatible";
                await File.WriteAllTextAsync(fixture.Registration, registration.ToJsonString(), deadline.Token);
                await fixture.AssertConnectRejectedAsync(deadline.Token);
            }
            await File.WriteAllTextAsync(fixture.Registration, original, deadline.Token);
            using (var source = new TcpListener(IPAddress.Loopback, 0))
            using (var destination = new TcpListener(IPAddress.Loopback, 0))
            {
                source.Start();
                destination.Start();
                var registration = JsonNode.Parse(original)!;
                registration["url"] = $"http://127.0.0.1:{((IPEndPoint)source.LocalEndpoint).Port}/";
                await File.WriteAllTextAsync(fixture.Registration, registration.ToJsonString(), deadline.Token);
                var serve = Task.Run(async () =>
                {
                    using var socket = await source.AcceptTcpClientAsync(deadline.Token);
                    var stream = socket.GetStream();
                    _ = await stream.ReadAsync(new byte[4096], deadline.Token);
                    await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 307 Temporary Redirect\r\nLocation: http://127.0.0.1:{((IPEndPoint)destination.LocalEndpoint).Port}/api/info\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), deadline.Token);
                });
                await fixture.AssertConnectRejectedAsync(deadline.Token);
                await serve;
                Assert.False(destination.Pending(), "Native attachment must not follow a redirect with profile credentials.");
            }
            await File.WriteAllTextAsync(fixture.Registration, original, deadline.Token);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(fixture.Registration, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.OtherRead);
                await fixture.AssertConnectRejectedAsync(deadline.Token);
                File.SetUnixFileMode(fixture.Registration, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
        }
        finally { await File.WriteAllTextAsync(fixture.Registration, original, deadline.Token); }
        await using var valid = await fixture.ConnectAsync(deadline.Token);
        Assert.True(valid.Borrowed);
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task StdinEofDuringStartupDoesNotPublishALateConnectionGrant()
    {
        using var fixture = new NativeApiFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await using var scope = new NativeApiScope(fixture.StartConnect());
        scope.Process.StandardInput.Close();
        var output = scope.Process.StandardOutput.ReadToEndAsync(deadline.Token);
        await scope.Process.WaitForExitAsync(deadline.Token);
        Assert.True(string.IsNullOrWhiteSpace(await output), "A released scope must not publish a late privileged connection grant.");
        await fixture.AssertRecordedOwnerStoppedAsync(deadline.Token);
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task BrokenConnectionOutputClosesItsTemporaryOwner()
    {
        using var fixture = new NativeApiFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await using var scope = new NativeApiScope(fixture.StartConnect());
        scope.Process.StandardOutput.Dispose();
        await scope.Process.WaitForExitAsync(deadline.Token);
        Assert.NotEqual(0, scope.Process.ExitCode);
        await fixture.AssertRecordedOwnerStoppedAsync(deadline.Token);
    }

    [LinuxProcessFact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task ConnectionHelperDeathClosesItsTemporaryOwner()
    {
        using var fixture = new NativeApiFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await using var scope = await fixture.ConnectAsync(deadline.Token);
        scope.Process.Kill();
        await scope.Process.WaitForExitAsync(deadline.Token);
        await ProviderSetupTests.AssertStoppedAsync(scope.ProcessId, deadline.Token);
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task ConcurrentHelpersHaveExactlyOneProfileOwner()
    {
        using var fixture = new NativeApiFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var scopes = new[] { new NativeApiScope(fixture.StartConnect()), new NativeApiScope(fixture.StartConnect()) };
        try
        {
            var results = await Task.WhenAll(scopes.Select(async scope =>
            {
                try { await scope.ReadGrantAsync(fixture.Root, deadline.Token); return scope; }
                catch (Xunit.Sdk.TrueException)
                {
                    await scope.Process.WaitForExitAsync(deadline.Token);
                    Assert.NotEqual(0, scope.Process.ExitCode);
                    Assert.Contains("already owned", await scope.Error);
                    return null;
                }
            }));
            var connected = results.OfType<NativeApiScope>().ToArray();
            Assert.Single(connected, scope => !scope.Borrowed);
            Assert.Single(connected.Select(scope => scope.ProcessId).Distinct());
        }
        finally
        {
            foreach (var scope in scopes.OrderByDescending(scope => scope.Borrowed)) await scope.DisposeAsync();
        }
    }
}

internal sealed class NativeApiFixture : IDisposable
{
    internal string Root { get; } = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "oca-api-" + Guid.NewGuid().ToString("N"))).FullName;
    internal string Profile => Path.Combine(Root, "profile");
    internal string Registration => Path.Combine(Profile, "state", "native-api.json");
    private OpenCodeSidecarConnectionCredentials? _ownerCredentials;
    private string AssetRoot => Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT")
        ?? throw new InvalidOperationException("Use the sidecar-aware test helper.");

    internal NativeApiFixture()
    {
        foreach (var directory in new[] { "home", "config", "data", "cache", "state", "tmp", "profile/config" }) Directory.CreateDirectory(Path.Combine(Root, directory));
    }

    internal void Isolate(ProcessStartInfo info)
    {
        var native = info.Environment.Where(pair => pair.Key.StartsWith("OPENCODE_AVALONIA_NATIVE_", StringComparison.Ordinal)).ToArray();
        var path = Environment.GetEnvironmentVariable("PATH");
        var systemRoot = Environment.GetEnvironmentVariable("SystemRoot");
        info.Environment.Clear();
        foreach (var pair in native) info.Environment[pair.Key] = pair.Value;
        info.Environment["PATH"] = path;
        if (systemRoot is not null) info.Environment["SystemRoot"] = systemRoot;
        info.Environment["HOME"] = Path.Combine(Root, "home");
        info.Environment["USERPROFILE"] = Path.Combine(Root, "home");
        foreach (var name in new[] { "CONFIG", "DATA", "CACHE", "STATE" }) info.Environment[$"XDG_{name}_HOME"] = Path.Combine(Root, name.ToLowerInvariant());
        foreach (var name in new[] { "TMPDIR", "TEMP", "TMP" }) info.Environment[name] = Path.Combine(Root, "tmp");
        info.Environment["OPENCODE_DISABLE_MODELS_FETCH"] = "true";
        info.Environment["OPENCODE_CONFIG_PROJECT_DISABLE"] = "true";
        info.Environment["OPENCODE_DISABLE_CLAUDE_CODE"] = "true";
        info.WorkingDirectory = Root;
    }

    internal Process StartConnect()
    {
        var info = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        Isolate(info);
        foreach (var argument in new[] { typeof(LauncherProgram).Assembly.Location, "connect-current", "--root", AssetRoot, "--profile-root", Profile }) info.ArgumentList.Add(argument);
        return Process.Start(info)!;
    }

    internal async Task<NativeApiScope> ConnectAsync(CancellationToken token)
    {
        var scope = new NativeApiScope(StartConnect());
        try { await scope.ReadGrantAsync(Root, token); return scope; }
        catch { await scope.DisposeAsync(); throw; }
    }

    internal async Task AssertConnectRejectedAsync(CancellationToken token)
    {
        await using var scope = new NativeApiScope(StartConnect());
        var stdout = scope.Process.StandardOutput.ReadToEndAsync(token);
        await scope.Process.WaitForExitAsync(token);
        Assert.NotEqual(0, scope.Process.ExitCode);
        Assert.True(string.IsNullOrWhiteSpace(await stdout), "Rejected connection must not emit any privileged grant.");
        var error = await scope.Error;
        Assert.Contains("already owned", error);
        if (File.Exists(Registration))
        {
            var secret = JsonNode.Parse(await File.ReadAllTextAsync(Registration, token))!["password"]!.GetValue<string>();
            Assert.False(error.Contains(secret, StringComparison.Ordinal), "Diagnostics disclosed the registration password.");
        }
    }

    internal static string AccessConfig(bool access) => JsonSerializer.Serialize(new
    {
        experimental = new { avalonia = new { native_api_access = access } },
    });

    internal Task ConfigureAccessAsync(bool access, CancellationToken token) =>
        File.WriteAllTextAsync(Path.Combine(Profile, "config", "opencode.json"), AccessConfig(access), token);

    internal async Task<OpenCodeServerProcess> StartOwnerAsync(bool? access, CancellationToken token)
    {
        if (access is { } value) await ConfigureAccessAsync(value, token);
        var launch = await OpenCodeServerProcess.CreateLaunchAsync(new(Root, "127.0.0.1", 0, true,
            SidecarEnvironmentRoot: Profile), token, AssetRoot);
        Isolate(launch.StartInfo);
        launch.StartInfo.Environment["OPENCODE_AVALONIA_ENVIRONMENT_ROOT"] = Profile;
        launch.StartInfo.Environment["OPENCODE_PASSWORD"] = launch.Credentials!.Password;
        _ownerCredentials = launch.Credentials;
        return await OpenCodeServerProcess.StartAsync(launch, token);
    }

    internal HttpClient OwnerClient(OpenCodeServerProcess owner)
    {
        var client = OpenCodeSidecarConnectionSecurity.CreateNoRedirectHttpClient(owner.Endpoint);
        OpenCodeSidecarConnectionSecurity.ApplyAuthorization(client, _ownerCredentials);
        return client;
    }

    internal async Task AssertRecordedOwnerStoppedAsync(CancellationToken token)
    {
        if (!File.Exists(Registration)) return;
        var registration = JsonNode.Parse(await File.ReadAllTextAsync(Registration, token))!;
        await ProviderSetupTests.AssertStoppedAsync(registration["pid"]!.GetValue<int>(), token);
    }

    // Subscribe before reading so a cold, partial inventory cannot lose its readiness
    // update. This is fixture-side readiness, not a product handler wait or write retry.
    internal static async Task<JsonNode> ReadWhenAsync(HttpClient client, string path, Func<JsonNode, bool> ready, CancellationToken token)
    {
        using var events = await client.GetAsync("/api/event", HttpCompletionOption.ResponseHeadersRead, token);
        events.EnsureSuccessStatusCode();
        using var reader = new StreamReader(await events.Content.ReadAsStreamAsync(token));
        while (true)
        {
            using var response = await client.GetAsync(path, token);
            Assert.True(response.IsSuccessStatusCode, $"Native fixture readiness read failed ({(int)response.StatusCode}); private body omitted.");
            var result = JsonNode.Parse(await response.Content.ReadAsStringAsync(token))!;
            if (ready(result)) return result;
            string? line;
            do { line = await reader.ReadLineAsync(token); }
            while (line is not null && !line.StartsWith("data:", StringComparison.Ordinal));
            if (line is null) throw new IOException("Native fixture readiness event stream ended.");
        }
    }

    internal async Task ConfigureProviderAndPluginAsync(string url, CancellationToken token)
    {
        var plugin = Directory.CreateDirectory(Path.Combine(Profile, "config", "plugins", "native-api")).FullName;
        await File.WriteAllTextAsync(Path.Combine(plugin, "index.ts"), """
            import { Plugin } from "@opencode/plugin"
            import { Rpc } from "@opencode/plugin/rpc"
            const contract = Rpc.define({ id: "native-api-fixture", methods: { echo: {
              input: { type: "object", properties: { value: { type: "string" } }, required: ["value"] },
              output: { type: "object", properties: { value: { type: "string" } }, required: ["value"] }
            } }, events: {} })
            export default Plugin.define({ id: "native-api-fixture", async setup(ctx) {
              await ctx.rpc.register(contract, { echo: async (input) => ({ value: input.value }) })
            } })
            """, token);
        await File.WriteAllTextAsync(Path.Combine(Profile, "config", "opencode.json"), JsonSerializer.Serialize(new
        {
            model = "native-fixture/probe-model", plugins = new[] { plugin },
            providers = new Dictionary<string, object> { ["native-fixture"] = new
            {
                name = "Native fixture", package = "@opencode/ai/providers/openai-compatible",
                settings = new { apiKey = "fixture-only", baseURL = url + "v1" },
                models = new Dictionary<string, object> { ["probe-model"] = new { name = "Probe", limit = new { context = 64000, output = 4096 } } },
            } },
        }), token);
    }

    public void Dispose() => Directory.Delete(Root, true);
}

internal sealed class NativeApiScope : IAsyncDisposable
{
    internal Process Process { get; }
    internal Task<string> Error { get; }
    internal HttpClient Client { get; private set; } = null!;
    internal int ProcessId { get; private set; }
    internal bool Borrowed { get; private set; }
    private string _directory = "";
    internal NativeApiScope(Process process) { Process = process; Error = process.StandardError.ReadToEndAsync(); }

    internal async Task ReadGrantAsync(string directory, CancellationToken token)
    {
        _directory = directory;
        var line = await Process.StandardOutput.ReadLineAsync(token);
        Assert.True(line is not null, "Native API helper ended without a connection grant; private diagnostics omitted.");
        var grant = JsonNode.Parse(line!)!;
        Assert.Equal(1, grant["schemaVersion"]!.GetValue<int>());
        Assert.Equal("stdin-eof", grant["lifetime"]!.GetValue<string>());
        Assert.Equal(OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit, grant["identity"]!["source"]!.GetValue<string>());
        Assert.Equal(OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion, grant["version"]!.GetValue<string>());
        ProcessId = grant["pid"]!.GetValue<int>();
        Borrowed = grant["borrowed"]!.GetValue<bool>();
        Client = OpenCodeSidecarConnectionSecurity.CreateNoRedirectHttpClient(new Uri(grant["url"]!.GetValue<string>()));
        Client.DefaultRequestHeaders.Authorization = OpenCodeSidecarConnectionCredentials.FromNativeConnection(grant["password"]!.GetValue<string>()).Authorization;
    }

    internal async Task<JsonNode?> SendAsync(HttpMethod method, string path, object? body, CancellationToken token)
    {
        using var request = new HttpRequestMessage(method, path + "?location[directory]=" + Uri.EscapeDataString(_directory)) { Content = body is null ? null : JsonContent.Create(body) };
        using var response = await Client.SendAsync(request, token);
        if (!response.IsSuccessStatusCode)
        {
            var error = JsonNode.Parse(await response.Content.ReadAsStringAsync(token));
            var code = error?["type"]?.ToString() ?? error?["_tag"]?.ToString() ?? "unknown";
            Assert.True(false, $"Native API fixture returned HTTP {(int)response.StatusCode} ({code}); private body omitted.");
        }
        return response.StatusCode == HttpStatusCode.NoContent ? null : JsonNode.Parse(await response.Content.ReadAsStringAsync(token));
    }

    public async ValueTask DisposeAsync()
    {
        Client?.Dispose();
        try
        {
            if (!Process.HasExited) Process.StandardInput.Close();
            await Process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
            await Error.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            if (!Process.HasExited) { Process.Kill(true); await Process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5)); }
            Process.Dispose();
        }
    }
}
