using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using LauncherProgram = TurnInlay.SidecarLauncher.Program;

namespace TurnInlay.Runtime.Tests;

public sealed class ProviderSetupTests
{
    [Fact]
    public void NativeLauncherRejectsAmbiguousProfileOptionsBeforeReadingClientArguments()
    {
        Assert.Throws<ArgumentException>(() => LauncherProgram.ReadOptions(["--profile-root="], false));
        Assert.Throws<ArgumentException>(() => LauncherProgram.ReadOptions(["--profile-root=other"], false));
        Assert.Throws<ArgumentException>(() => LauncherProgram.ReadOptions(["--profile-root", ""], false));
        Assert.Throws<ArgumentException>(() => LauncherProgram.ReadOptions(["--profile-root", "one", "--profile-root", "two"], false));
        Assert.Throws<ArgumentException>(() => LauncherProgram.ReadOptions(["--state-label", "one", "--state-label", "two"], true));
        var (options, client) = LauncherProgram.ReadOptions(["--profile-root", "profile one", "--", "run", "--profile-root"], false);
        Assert.Equal("profile one", options["--profile-root"]);
        Assert.Equal(["run", "--profile-root"], client);
    }

    [Theory]
    [InlineData("--server=http://localhost:1")]
    [InlineData("--standalone")]
    [InlineData("--stdio")]
    [InlineData("--service")]
    [InlineData("service")]
    [InlineData("serve")]
    [InlineData("upgrade")]
    [InlineData("attach")]
    [InlineData("acp")]
    [InlineData("--header=Authorization:synthetic")]
    [InlineData("--H=Authorization:synthetic")]
    [InlineData("--H")]
    [InlineData("--wizard")]
    [InlineData("--wizard=true")]
    [InlineData("--no-wizard")]
    [InlineData("-HAuthorization:synthetic")]
    [InlineData("//other.invalid/api/info")]
    [InlineData("/\\other.invalid/api/info")]
    [InlineData("/\t/other.invalid/api/info")]
    public void ClientArgumentsCannotReplaceOwnedConnection(string argument)
    {
        Assert.Throws<ArgumentException>(() => LauncherProgram.ValidateClientArguments(["--print-logs", argument]));
    }

    [Fact]
    public void DefaultSetupAndOrdinaryClientCommandsRemainAvailable()
    {
        LauncherProgram.ValidateClientArguments([]);
        LauncherProgram.ValidateClientArguments(["auth", "login"]);
        LauncherProgram.ValidateClientArguments(["auth", "list", "--format", "json"]);
        LauncherProgram.ValidateClientArguments(["api", "GET", "/api/info"]);
        LauncherProgram.ValidateClientArguments(["run", "a normal prompt"]);
        Assert.True(TurnInlayServerProcess.TryReadEndpointFromStartupLine("{\"url\":\"http://127.0.0.1:12345\"}", false, out var endpoint, nativeStdio: true));
        Assert.Equal(12345, endpoint.Port);
        Assert.False(TurnInlayServerProcess.TryReadEndpointFromStartupLine("{\"url\":42}", false, out _, nativeStdio: true));
    }

    [Fact]
    public void WindowsContainedAdapterAcceptsSetupStdinLeaseStartInfo()
    {
        // Execute the adapter's validation only, never Windows process creation.
        // These are the foreground setup launch's actual stdio requirements.
        var info = new ProcessStartInfo("verified-sidecar")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
        };
        info.ArgumentList.Add("serve");
        info.ArgumentList.Add("--stdio");
        var validate = typeof(WindowsJobContainedProcessHandle).GetMethod("ValidateStartInfo",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        validate.Invoke(null, [info]);
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task SelectedArtifactNativeParserCannotEscapePrivateRequestAuthority()
    {
        using var fixture = new SetupFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var request = new TurnInlaySidecarLeaseRequest(fixture.Root, "127.0.0.1", 0, true, SidecarEnvironmentRoot: fixture.Profile);
        var launch = await TurnInlayServerProcess.CreateLaunchAsync(request, deadline.Token, fixture.AssetRoot);
        fixture.Isolate(launch.StartInfo);
        launch.StartInfo.Environment["TURNINLAY_ENVIRONMENT_ROOT"] = fixture.Profile;
        launch.StartInfo.Environment["OPENCODE_PASSWORD"] = launch.Credentials!.Password;
        await using var server = await TurnInlayServerProcess.StartAsync(launch, deadline.Token);
        using var receiver = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        receiver.Start();
        var alternate = (IPEndPoint)receiver.LocalEndpoint;

        // Invoke the exact compiled CLI, deliberately bypassing the parent raw
        // validator. The handler/parser must enforce private ownership itself.
        foreach (var args in new string[][]
        {
            ["api", "GET", $"//127.0.0.1:{alternate.Port}/escape"],
            ["api", "GET", $"/\\127.0.0.1:{alternate.Port}/escape"],
            ["api", "GET", "/api/info", "--H=Authorization:synthetic-override"],
            ["api", "GET", "/api/info", "-H", "Authorization:synthetic-override"],
            ["api", "--wizard"],
            ["api", "--no-wizard"],
        })
        {
            var info = new ProcessStartInfo(launch.StartInfo.FileName)
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            };
            fixture.Isolate(info);
            info.Environment["TURNINLAY_ENVIRONMENT_ROOT"] = fixture.Profile;
            info.Environment["OPENCODE_PASSWORD"] = launch.Credentials.Password;
            info.ArgumentList.Add("--server");
            info.ArgumentList.Add(server.Endpoint.AbsoluteUri);
            foreach (var arg in args) info.ArgumentList.Add(arg);
            using var ticket = launch.LaunchTicketFactory!();
            await using var client = TurnInlayManagedSidecarProcessLauncher.Start(info, "synthetic private API client", ticket);
            var stdout = client.StandardOutput.ReadToEndAsync(deadline.Token);
            var stderr = client.StandardError.ReadToEndAsync(deadline.Token);
            await client.WaitForExitAsync(deadline.Token);
            Assert.NotEqual(0, client.ExitCode);
            Assert.DoesNotContain("Command wizard", await stdout, StringComparison.Ordinal);
            var error = await stderr;
            Assert.True(error.Contains("Private provider setup", StringComparison.Ordinal)
                || error.Contains("Unrecognized flag: --wizard", StringComparison.Ordinal)
                || error.Contains("Unrecognized flag: --no-wizard", StringComparison.Ordinal), "Expected the private handler/parser rejection, not an unrelated startup failure.");
            Assert.False(receiver.Pending(), "An alternate loopback receiver must never receive a connection, request or owned credentials.");
        }
        fixture.AssertPrivateStorage();
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task SelectedArtifactSetupClientOwnsAuthenticatedPrivateForegroundServer()
    {
        using var fixture = new SetupFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var info = JsonNode.Parse(await fixture.RunAsync(["api", "GET", "/api/info"], deadline.Token))!;
        Assert.Contains(Path.Combine(fixture.Profile, "cache", "tmp"), info["paths"]!["tmp"]!.ToString(), StringComparison.Ordinal);
        await AssertStoppedAsync(info["pid"]!.GetValue<int>(), deadline.Token);
        var auth = JsonNode.Parse(await fixture.RunAsync(["auth", "list", "--format", "json"], deadline.Token));
        Assert.NotNull(auth);
        var sessions = JsonNode.Parse(await fixture.RunAsync(["api", "GET", "/api/session"], deadline.Token))!;
        Assert.Empty(sessions["data"]!.AsArray());
        fixture.AssertPrivateStorage();
    }

    [LinuxProcessFact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task SelectedArtifactSetupOwnerDeathClosesServerStdinLease()
    {
        using var fixture = new SetupFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        using var owner = fixture.Start(["api", "GET", "/api/event"]);
        var stdout = owner.StandardOutput.ReadToEndAsync(deadline.Token);
        var stderr = owner.StandardError.ReadToEndAsync(deadline.Token);
        var children = Array.Empty<int>();
        try
        {
            // Inspect only this synthetic owner's children. A client is created
            // after Runtime's authenticated readiness probe succeeds.
            while (children.Length < 2)
            {
                Assert.False(owner.HasExited);
                children = (await File.ReadAllTextAsync($"/proc/{owner.Id}/task/{owner.Id}/children", deadline.Token))
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
                if (children.Length < 2) await Task.Delay(20, deadline.Token);
            }
            owner.Kill(entireProcessTree: false);
            await owner.WaitForExitAsync(deadline.Token);
            foreach (var child in children) await AssertStoppedAsync(child, deadline.Token);
            await Task.WhenAll(stdout, stderr);
            fixture.AssertPrivateStorage();
        }
        finally
        {
            if (!owner.HasExited) owner.Kill(entireProcessTree: true);
            foreach (var child in children)
            {
                try { using var process = Process.GetProcessById(child); if (!process.HasExited) process.Kill(true); }
                catch (ArgumentException) { }
            }
        }
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task SelectedArtifactPrivateAuthAndPureModeKeepNativeTrustBoundaries()
    {
        using var fixture = new SetupFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var request = new TurnInlaySidecarLeaseRequest(fixture.Root, "127.0.0.1", 0, true, SidecarEnvironmentRoot: fixture.Profile);
        var launch = await TurnInlayServerProcess.CreateLaunchAsync(request, deadline.Token, fixture.AssetRoot);
        // All inputs are synthetic. Explicitly prove header semantics against a
        // known password without exposing it in output or public contracts.
        var credentials = TurnInlaySidecarConnectionCredentials.CreateForTesting("opencode", "synthetic-d6-password");
        launch = launch with { Credentials = credentials };
        fixture.Isolate(launch.StartInfo);
        launch.StartInfo.Environment["TURNINLAY_ENVIRONMENT_ROOT"] = fixture.Profile;
        launch.StartInfo.Environment["OPENCODE_PASSWORD"] = credentials.Password;
        launch.StartInfo.Environment["OPENCODE_PURE"] = "1";
        await using var server = await TurnInlayServerProcess.StartAsync(launch, deadline.Token);
        using var client = TurnInlaySidecarConnectionSecurity.CreateNoRedirectHttpClient(server.Endpoint);
        async Task<HttpStatusCode> Status(string path, AuthenticationHeaderValue? authorization = null, string? cookie = null)
        {
            using var message = new HttpRequestMessage(HttpMethod.Get, path);
            message.Headers.Authorization = authorization;
            if (cookie is not null) message.Headers.Add("Cookie", cookie);
            using var response = await client.SendAsync(message, deadline.Token);
            return response.StatusCode;
        }
        var expires = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds().ToString();
        var key = HMACSHA256.HashData(Encoding.UTF8.GetBytes(credentials.Password), Encoding.UTF8.GetBytes("opencode-session-v1"));
        var signature = Convert.ToBase64String(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(expires))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var token = expires + "." + signature;
        Assert.Equal(HttpStatusCode.OK, await Status("/api/info", credentials.Authorization));
        Assert.Equal(HttpStatusCode.Unauthorized, await Status("/api/info?auth_token=" + Uri.EscapeDataString(credentials.Authorization.Parameter!)));
        Assert.Equal(HttpStatusCode.Unauthorized, await Status("/api/info", cookie: $"opencode_session_{server.Endpoint.Port}={token}"));
        Assert.Equal(HttpStatusCode.Unauthorized, await Status("/api/info", new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes("opencode:" + token)))));
        foreach (var path in new[] { "/api/pty/pty_missing/connect?ticket=synthetic", "/api/experimental/persistent-pty/pty_missing/connect?ticket=synthetic", "/api/experimental/client-mcp?ticket=synthetic", "/auth/connect/synthetic" })
            Assert.Equal(HttpStatusCode.Unauthorized, await Status(path));
        client.DefaultRequestHeaders.Authorization = credentials.Authorization;
        client.DefaultRequestHeaders.Add("x-opencode-directory", fixture.Root);
        using var agents = await client.GetAsync("/api/agent", deadline.Token);
        Assert.Equal(HttpStatusCode.OK, agents.StatusCode);
        var inventory = (await NativeApiFixture.ReadWhenAsync(client, "/api/plugin",
            result => result["data"]!.AsArray().Any(plugin => plugin!["source"]!["type"]!.ToString() == "builtin"), deadline.Token))["data"]!.AsArray();
        Assert.Contains(inventory, plugin => plugin!["source"]!["type"]!.ToString() == "builtin");
        Assert.DoesNotContain(inventory, plugin => plugin!["source"]!["type"]!.ToString() == "local");
        Assert.False(File.Exists(fixture.PluginMarker));
        fixture.AssertPrivateStorage();
    }

    internal static async Task AssertStoppedAsync(int pid, CancellationToken token)
    {
        while (true)
        {
            try
            {
                using var process = Process.GetProcessById(pid);
                if (process.HasExited) return;
                // An orphan can briefly remain a zombie awaiting the init reaper.
                if (OperatingSystem.IsLinux() && (await File.ReadAllTextAsync($"/proc/{pid}/stat", token)).Contains(") Z ", StringComparison.Ordinal)) return;
            }
            catch (ArgumentException) { return; }
            catch (FileNotFoundException) { return; }
            await Task.Delay(20, token);
        }
    }

    private sealed class SetupFixture : IDisposable
    {
        public string Root { get; } = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "turninlay-setup-" + Guid.NewGuid().ToString("N"))).FullName;
        public string Profile => Path.Combine(Root, "private");
        public string PluginMarker => Path.Combine(Root, "external-plugin-loaded");
        public string AssetRoot { get; } = Environment.GetEnvironmentVariable("TURNINLAY_RUNTIME_ASSET_ROOT")
            ?? throw new InvalidOperationException("Run through the sidecar-aware slow helper.");
        private const string LegacySentinel = "synthetic V1 data must stay untouched";

        public SetupFixture()
        {
            Directory.CreateDirectory(Path.Combine(Profile, "data"));
            Directory.CreateDirectory(Path.Combine(Profile, "config", "plugins"));
            File.WriteAllText(Path.Combine(Profile, "data", "opencode.db"), LegacySentinel);
            File.WriteAllText(Path.Combine(Profile, "config", "plugins", "probe.ts"),
                "import fs from 'node:fs'; fs.writeFileSync(" + System.Text.Json.JsonSerializer.Serialize(PluginMarker) + ", 'loaded'); export default {};");
            foreach (var path in new[] { "home", "config", "data", "cache", "state", "tmp" }) Directory.CreateDirectory(Path.Combine(Root, path));
        }

        public void Isolate(ProcessStartInfo info)
        {
            var nativeIdentity = info.Environment.Where(pair => pair.Key.StartsWith("TURNINLAY_NATIVE_", StringComparison.Ordinal)).ToArray();
            var path = Environment.GetEnvironmentVariable("PATH");
            var systemRoot = Environment.GetEnvironmentVariable("SystemRoot");
            info.Environment.Clear();
            foreach (var pair in nativeIdentity) info.Environment[pair.Key] = pair.Value;
            info.Environment["PATH"] = path;
            if (systemRoot is not null) info.Environment["SystemRoot"] = systemRoot;
            info.Environment["HOME"] = Path.Combine(Root, "home");
            info.Environment["USERPROFILE"] = Path.Combine(Root, "home");
            foreach (var name in new[] { "CONFIG", "DATA", "CACHE", "STATE" }) info.Environment[$"XDG_{name}_HOME"] = Path.Combine(Root, name.ToLowerInvariant());
            info.Environment["TMPDIR"] = Path.Combine(Root, "tmp");
            info.Environment["TEMP"] = Path.Combine(Root, "tmp");
            info.Environment["TMP"] = Path.Combine(Root, "tmp");
            info.Environment["OPENCODE_DISABLE_MODELS_FETCH"] = "true";
            info.Environment["OPENCODE_CONFIG_PROJECT_DISABLE"] = "true";
            info.Environment["OPENCODE_DISABLE_CLAUDE_CODE"] = "true";
            info.WorkingDirectory = Root;
        }

        public Process Start(string[] args)
        {
            var info = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
            Isolate(info);
            info.Environment["TURNINLAY_ENVIRONMENT_ROOT"] = Profile;
            info.ArgumentList.Add(typeof(LauncherProgram).Assembly.Location);
            foreach (var arg in new[] { "launch-current", "--root", AssetRoot, "--" }.Concat(args)) info.ArgumentList.Add(arg);
            return Process.Start(info)!;
        }

        public async Task<string> RunAsync(string[] args, CancellationToken token)
        {
            using var process = Start(args);
            var output = process.StandardOutput.ReadToEndAsync(token);
            var error = process.StandardError.ReadToEndAsync(token);
            try
            {
                await process.WaitForExitAsync(token);
                await error;
                Assert.True(process.ExitCode == 0, $"Setup client failed (exit {process.ExitCode}); no raw child output retained in assertion.");
                return await output;
            }
            finally { if (!process.HasExited) process.Kill(true); }
        }

        public void AssertPrivateStorage()
        {
            Assert.True(File.Exists(Path.Combine(Profile, "data", "opencode-v2.db")));
            Assert.Equal(LegacySentinel, File.ReadAllText(Path.Combine(Profile, "data", "opencode.db")));
            foreach (var path in new[] { "home", "config", "data", "cache", "state" })
                Assert.Empty(Directory.EnumerateFiles(Path.Combine(Root, path), "*", SearchOption.AllDirectories));
        }

        public void Dispose() => Directory.Delete(Root, true);
    }
}

public sealed class LinuxProcessFactAttribute : FactAttribute
{
    public LinuxProcessFactAttribute()
    {
        if (!OperatingSystem.IsLinux()) Skip = "Requires Linux /proc inspection of the synthetic owner's child identities; Windows containment is operator-owned.";
    }
}
