using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using TurnInlay.Runtime;

namespace TurnInlay.Runtime.Tests;

public sealed class TurnInlaySidecarConnectionSecurityTests
{
    [Fact]
    public void DefaultProfileUsesThePlatformProductDirectory()
    {
        var root = TurnInlaySidecarConnectionSecurity.ResolvePrivateSidecarStateRoot(null);
        Assert.Equal("sidecar-state", Path.GetFileName(root));
        Assert.Equal(OperatingSystem.IsWindows() ? "TurnInlay" : "turninlay", Directory.GetParent(root)!.Name);
        Assert.Equal("TURNINLAY_ENVIRONMENT_ROOT", TurnInlaySidecarConnectionSecurity.SidecarEnvironmentRootEnvironmentVariable);
    }

    [Fact]
    public void BuiltInPrivateStateOverrideIsNormalizedAndOwnsLeaseIdentity()
    {
        var overrideRoot = Path.Combine(Path.GetTempPath(), "turninlay-private-state", "..", "turninlay-private-state", "profile");
        var request = new TurnInlaySidecarLeaseRequest(
            Path.GetTempPath(),
            "localhost",
            0,
            PureMode: false,
            SidecarEnvironmentRoot: overrideRoot);

        var normalized = TurnInlaySidecarConnectionSecurity.NormalizeBuiltInRequest(request);
        var alternate = TurnInlaySidecarConnectionSecurity.NormalizeBuiltInRequest(
            request with { SidecarEnvironmentRoot = Path.Combine(Path.GetTempPath(), "turninlay-private-state", "other") });
        var key = TurnInlaySidecarLeaseKeyFactory.Create(
            normalized,
            "selected-sidecar",
            TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
            TurnInlayRuntimeSidecarIdentityKind.Dev,
            TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit);
        var alternateKey = TurnInlaySidecarLeaseKeyFactory.Create(
            alternate,
            "selected-sidecar",
            TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
            TurnInlayRuntimeSidecarIdentityKind.Dev,
            TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit);

        Assert.Equal(Path.GetFullPath(overrideRoot), normalized.SidecarEnvironmentRoot);
        Assert.Equal(normalized.SidecarEnvironmentRoot, key.SidecarEnvironmentRoot);
        Assert.NotEqual(key, alternateKey);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(" profile")]
    [InlineData("profile ")]
    public void ExplicitProfileCannotFallBackOrAliasAnotherDirectory(string value)
    {
        Assert.Throws<ArgumentException>(() => TurnInlaySidecarConnectionSecurity.ResolvePrivateSidecarStateRoot(value));
    }

    [Fact]
    public async Task ProductionHttpClientDoesNotFollow307OrForwardPostBody()
    {
        using var source = new TcpListener(IPAddress.Loopback, 0);
        using var target = new TcpListener(IPAddress.Loopback, 0);
        source.Start();
        target.Start();
        var sourceEndpoint = Assert.IsType<IPEndPoint>(source.LocalEndpoint);
        var targetEndpoint = Assert.IsType<IPEndPoint>(target.LocalEndpoint);
        var targetUri = new Uri($"http://127.0.0.1:{targetEndpoint.Port}/capture");
        using var sourceTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var sourceTask = Task.Run(async () =>
        {
            using var accepted = await source.AcceptTcpClientAsync(sourceTimeout.Token);
            var stream = accepted.GetStream();
            var requestBuffer = new byte[8 * 1024];
            _ = await stream.ReadAsync(requestBuffer, sourceTimeout.Token);
            var responseBytes = Encoding.ASCII.GetBytes(
                $"HTTP/1.1 307 Temporary Redirect\r\nLocation: {targetUri}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(responseBytes, sourceTimeout.Token);
        });

        using var client = TurnInlaySidecarConnectionSecurity.CreateNoRedirectHttpClient(
            new Uri($"http://127.0.0.1:{sourceEndpoint.Port}/"));
        using var response = await client.PostAsync(
            "prompt",
            new StringContent("must-not-forward", Encoding.UTF8, "application/json"),
            sourceTimeout.Token);
        await sourceTask;

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        using var targetTimeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(250));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            using var unexpected = await target.AcceptTcpClientAsync(targetTimeout.Token);
        });
    }

    [Theory]
    [InlineData("https://127.0.0.1:18080/")]
    [InlineData("http://user:pass@127.0.0.1:18080/")]
    [InlineData("http://127.0.0.1:18080/?debug=true")]
    [InlineData("http://127.0.0.1:18080/#fragment")]
    [InlineData("http://127.0.0.1:18080/status")]
    [InlineData("http://127.0.0.1:0/")]
    [InlineData("http://127.0.0.1/")]
    [InlineData("http://localhost/")]
    [InlineData("http://[::1]/")]
    [InlineData("http://192.0.2.10:18080/")]
    [InlineData("http://0.0.0.0:18080/")]
    [InlineData("http://[::2]:18080/")]
    [InlineData("http://example.test:18080/")]
    public void BuiltInReportedEndpointRejectsUnsafeShapes(string endpoint)
    {
        Assert.ThrowsAny<ArgumentException>(
            () => TurnInlaySidecarConnectionSecurity.ValidateBuiltInEndpoint(new Uri(endpoint), "127.0.0.1", configuredPort: 0));
    }

    [Fact]
    public void BuiltInReportedEndpointRejectsFixedPortMismatch()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => TurnInlaySidecarConnectionSecurity.ValidateBuiltInEndpoint(
                new Uri("http://127.0.0.1:18081/"),
                "127.0.0.1",
                configuredPort: 18080));

        Assert.Contains("configured port is 18080", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("http://127.0.0.1:18080/", "127.0.0.1", 0)]
    [InlineData("http://localhost:18080/", "localhost", 0)]
    [InlineData("http://[::1]:18080/", "::1", 0)]
    [InlineData("http://127.0.0.1:18081/", "127.0.0.1", 0)]
    [InlineData("http://localhost:18080/", "localhost", 18080)]
    [InlineData("http://127.0.0.1:80/", "127.0.0.1", 0)]
    public void BuiltInReportedEndpointAcceptsAllowedLoopbackRootHttpEndpoints(
        string endpoint,
        string configuredHostname,
        int configuredPort)
    {
        var uri = new Uri(endpoint);

        var validated = TurnInlaySidecarConnectionSecurity.ValidateBuiltInEndpoint(uri, configuredHostname, configuredPort);

        Assert.Same(uri, validated);
    }

    [Theory]
    [InlineData("\\\\server\\share\\repo")]
    [InlineData("Z:\\repo")]
    public void BuiltInRequestNormalizationPreservesSelectedWorkspacePath(string workspacePath)
    {
        var request = new TurnInlaySidecarLeaseRequest(workspacePath, "LOCALHOST", 0, PureMode: false);

        var normalized = TurnInlaySidecarConnectionSecurity.NormalizeBuiltInRequest(request);

        Assert.Equal(workspacePath, normalized.NormalizedWorkspacePath);
        Assert.Equal("localhost", normalized.Hostname);
    }

    [Fact]
    public void CredentialRedactionRemovesPasswordBasicHeaderAndAuthorizationParameterForms()
    {
        var credentials = TurnInlaySidecarConnectionCredentials.CreateForTesting(
            "turninlay",
            "test-password/with+symbols=");
        var authorization = credentials.Authorization.ToString();
        var token = credentials.Authorization.Parameter!;
        var encodedAuthorization = Uri.EscapeDataString(authorization);
        var encodedToken = Uri.EscapeDataString(token);
        var encodedPassword = Uri.EscapeDataString(credentials.Password);
        var encodedAuthorizationLowerHex = LowercasePercentHex(encodedAuthorization);
        var encodedTokenLowerHex = LowercasePercentHex(encodedToken);
        var encodedPasswordLowerHex = LowercasePercentHex(encodedPassword);
        var formAuthorization = "Basic+" + encodedTokenLowerHex;
        var caseChangedPassword = credentials.Password.ToUpperInvariant();

        var text = string.Join(
            '\n',
            $"password={credentials.Password}",
            $"Authorization: {authorization}",
            $"authorization={encodedAuthorization}",
            $"authorizationLowerHex={encodedAuthorizationLowerHex}",
            $"authorizationForm={formAuthorization}",
            $"authParameter={token}",
            $"authParameterEncoded={encodedToken}",
            $"authParameterEncodedLowerHex={encodedTokenLowerHex}",
            $"passwordEncoded={encodedPassword}",
            $"passwordEncodedLowerHex={encodedPasswordLowerHex}",
            $"caseChangedPassword={caseChangedPassword}");

        var redacted = TurnInlaySidecarConnectionSecurity.RedactSensitiveText(text, credentials)!;

        Assert.DoesNotContain(credentials.Password, redacted, StringComparison.Ordinal);
        Assert.DoesNotContain(authorization, redacted, StringComparison.Ordinal);
        Assert.DoesNotContain(token, redacted, StringComparison.Ordinal);
        Assert.DoesNotContain(encodedAuthorization, redacted, StringComparison.Ordinal);
        Assert.DoesNotContain(encodedAuthorizationLowerHex, redacted, StringComparison.Ordinal);
        Assert.DoesNotContain(formAuthorization, redacted, StringComparison.Ordinal);
        Assert.DoesNotContain(encodedToken, redacted, StringComparison.Ordinal);
        Assert.DoesNotContain(encodedTokenLowerHex, redacted, StringComparison.Ordinal);
        Assert.DoesNotContain(encodedPassword, redacted, StringComparison.Ordinal);
        Assert.DoesNotContain(encodedPasswordLowerHex, redacted, StringComparison.Ordinal);
        Assert.Contains(caseChangedPassword, redacted, StringComparison.Ordinal);
        Assert.Contains("Basic <redacted>", redacted, StringComparison.Ordinal);
        Assert.Contains("Basic%20<redacted>", redacted, StringComparison.Ordinal);
        Assert.Contains("Basic+<redacted>", redacted, StringComparison.Ordinal);
        Assert.Contains("<redacted>", credentials.Redact(text), StringComparison.Ordinal);
    }

    [Fact]
    public void BuiltInLaunchEnvironmentAppliesNativeAuthWithoutUnsupportedAmbientState()
    {
        var credentials = TurnInlaySidecarConnectionCredentials.CreateForTesting("turninlay", "env-secret");
        var startInfo = CreateCommonStartInfo("opencode");
        startInfo.Environment["OPENCODE_AUTO_SHARE"] = "1";
        startInfo.Environment["OPENCODE_CONFIG_DIR"] = "/tmp/host-config";
        startInfo.Environment["OPENCODE_DB"] = "/tmp/host-db.sqlite";
        startInfo.Environment["OPENCODE_PLUGIN_META_FILE"] = "/tmp/plugin-meta.json";
        startInfo.Environment["OPENCODE_CONFIG"] = "/tmp/config.json";
        startInfo.Environment["OPENCODE_CONFIG_CONTENT"] = "{}";
        startInfo.Environment["OPENCODE_CLI_CONFIG_CONTENT"] = "{}";
        startInfo.Environment["TURNINLAY_FUTURE_SETTING"] = "private";
        startInfo.Environment["OPENCODE_AUTH_CONTENT"] = "{}";
        startInfo.Environment["OPENCODE_API_KEY"] = "provider-key";
        startInfo.Environment["OPENCODE_EXPERIMENTAL"] = "1";
        startInfo.Environment["OPENCODE_FLAGS"] = "all";
        startInfo.Environment["OPENCODE_EXPERIMENTAL_BACKGROUND_SUBAGENTS"] = "1";
        startInfo.Environment["OPENCODE_WORKSPACE_ID"] = "workspace-from-host";
        startInfo.Environment["OPENCODE_EXPERIMENTAL_WORKSPACES"] = "1";
        startInfo.Environment["OPENCODE_PERMISSION"] = "allow";
        startInfo.Environment["OPENCODE_PURE"] = "1";

        TurnInlaySidecarConnectionSecurity.ApplyLaunchEnvironment(startInfo, credentials);

        Assert.False(startInfo.Environment.ContainsKey(TurnInlaySidecarConnectionSecurity.UsernameEnvironmentVariable));
        Assert.Equal(credentials.Password, startInfo.Environment[TurnInlaySidecarConnectionSecurity.PasswordEnvironmentVariable]);
        Assert.False(startInfo.Environment.ContainsKey(TurnInlaySidecarConnectionSecurity.DisableWorkspaceRoutingEnvironmentVariable));
        Assert.False(startInfo.Environment.ContainsKey("OPENCODE_AUTO_SHARE"));
        Assert.False(startInfo.Environment.ContainsKey("OPENCODE_CONFIG_DIR"));
        Assert.False(startInfo.Environment.ContainsKey("OPENCODE_DB"));
        Assert.False(startInfo.Environment.ContainsKey("OPENCODE_PLUGIN_META_FILE"));
        Assert.False(startInfo.Environment.ContainsKey("OPENCODE_CONFIG"));
        Assert.False(startInfo.Environment.ContainsKey("OPENCODE_CONFIG_CONTENT"));
        Assert.False(startInfo.Environment.ContainsKey("OPENCODE_CLI_CONFIG_CONTENT"));
        Assert.False(startInfo.Environment.ContainsKey("TURNINLAY_FUTURE_SETTING"));
        Assert.False(startInfo.Environment.ContainsKey("OPENCODE_AUTH_CONTENT"));
        Assert.Equal("provider-key", startInfo.Environment["OPENCODE_API_KEY"]);
        Assert.False(startInfo.Environment.ContainsKey("OPENCODE_EXPERIMENTAL"));
        Assert.False(startInfo.Environment.ContainsKey("OPENCODE_FLAGS"));
        Assert.False(startInfo.Environment.ContainsKey("OPENCODE_EXPERIMENTAL_BACKGROUND_SUBAGENTS"));
        Assert.False(startInfo.Environment.ContainsKey("OPENCODE_WORKSPACE_ID"));
        Assert.False(startInfo.Environment.ContainsKey("OPENCODE_EXPERIMENTAL_WORKSPACES"));
        Assert.False(startInfo.Environment.ContainsKey("OPENCODE_PERMISSION"));
        Assert.False(startInfo.Environment.ContainsKey("OPENCODE_PURE"));
    }

    [Fact]
    public void WslHostEnvironmentAllowlistDoesNotInheritWslEnvOrTurnInlayState()
    {
        var startInfo = CreateCommonStartInfo("wsl.exe");
        startInfo.Environment["WSLENV"] = "HOST_SECRET/p";
        startInfo.Environment["OPENCODE_CONFIG_DIR"] = "/tmp/host-config";

        TurnInlaySidecarConnectionSecurity.ApplyWslHostEnvironmentAllowlist(startInfo);

        Assert.False(startInfo.Environment.ContainsKey("WSLENV"));
        Assert.False(startInfo.Environment.ContainsKey("OPENCODE_CONFIG_DIR"));
    }

    [Fact]
    public async Task StartupFailureRedactsCredentialsFromChildOutput()
    {
        var credentials = TurnInlaySidecarConnectionCredentials.CreateForTesting("turninlay", "startup-secret");
        var startInfo = CreateCredentialEchoStartInfo(credentials);
        var launch = new TurnInlaySidecarLaunch(
            startInfo,
            "credential echo test process",
            new TurnInlaySidecarLeaseKey(
                TurnInlaySharedSidecarLeaseManager.CreateTargetBucket(new TurnInlaySidecarLeaseRequest(Path.GetTempPath(), "127.0.0.1", 0, PureMode: false)),
                "127.0.0.1",
                0,
                PureMode: false,
                "credential-echo-test",
                TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
                TurnInlayRuntimeSidecarIdentityKind.Dev,
                TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
                "credential-echo-test"),
            TurnInlayRuntimeDiagnosticSidecarProvenance.Unknown(TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit),
            credentials);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => TurnInlayServerProcess.StartAsync(launch, CancellationToken.None));

        Assert.Contains("Redacted startup output:", exception.Message, StringComparison.Ordinal);
        Assert.Contains("[sidecar output content omitted]", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Password, exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Authorization.ToString(), exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Authorization.Parameter!, exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(LowercasePercentHex(Uri.EscapeDataString(credentials.Authorization.ToString())), exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Basic+" + LowercasePercentHex(Uri.EscapeDataString(credentials.Authorization.Parameter!)), exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(Uri.EscapeDataString(credentials.Authorization.Parameter!), exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GlobalEventStartupFailureRedactsCredentialsFromReasonPhrase()
    {
        var credentials = TurnInlaySidecarConnectionCredentials.CreateForTesting("turninlay", "event-secret");
        var encodedAuthorization = LowercasePercentHex(Uri.EscapeDataString(credentials.Authorization.ToString()));
        var formAuthorization = "Basic+" + LowercasePercentHex(Uri.EscapeDataString(credentials.Authorization.Parameter!));
        var reasonPhrase = $"Unauthorized {credentials.Password} {credentials.Authorization} {credentials.Authorization.Parameter} {encodedAuthorization} {formAuthorization}";
        await using var hub = new TurnInlayGlobalEventHub(
            new Uri("http://127.0.0.1:19080/"),
            endpoint => new HttpClient(new FixedResponseHandler(new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                ReasonPhrase = reasonPhrase,
                Content = new StringContent("ignored body"),
            }))
            {
                BaseAddress = endpoint,
            },
            credentials);

        var exception = await Assert.ThrowsAsync<IOException>(() => hub.SubscribeAsync(
            Path.GetTempPath(),
            "ses_redaction",
            static (_, _) => Task.CompletedTask,
            CancellationToken.None));

        Assert.Contains("401", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Basic <redacted>", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Basic+<redacted>", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Password, exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Authorization.ToString(), exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Authorization.Parameter!, exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(encodedAuthorization, exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(formAuthorization, exception.Message, StringComparison.Ordinal);
    }

    private static ProcessStartInfo CreateCredentialEchoStartInfo(TurnInlaySidecarConnectionCredentials credentials)
    {
        var authorization = credentials.Authorization.ToString();
        var token = credentials.Authorization.Parameter!;
        var encodedToken = Uri.EscapeDataString(token);
        var encodedAuthorization = LowercasePercentHex(Uri.EscapeDataString(authorization));
        var formAuthorization = "Basic+" + LowercasePercentHex(encodedToken);

        if (OperatingSystem.IsWindows())
        {
            var startInfo = CreateCommonStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe"));
            startInfo.ArgumentList.Add("/c");
            startInfo.ArgumentList.Add(
                $"echo password {credentials.Password} & echo Authorization: {authorization} & echo encoded {encodedAuthorization} & echo form {formAuthorization} & echo token {encodedToken} 1>&2 & ping -n 2 127.0.0.1 > nul & exit /b 17");
            return startInfo;
        }

        var shellStartInfo = CreateCommonStartInfo("/bin/sh");
        shellStartInfo.ArgumentList.Add("-c");
        shellStartInfo.ArgumentList.Add(
            $"printf '%s\n' 'password {credentials.Password}' 'Authorization: {authorization}' 'encoded {encodedAuthorization}' 'form {formAuthorization}' 'token {encodedToken}' >&2; sleep 0.2; exit 17");
        return shellStartInfo;
    }

    private static string LowercasePercentHex(string value)
    {
        return value
            .Replace("%2B", "%2b", StringComparison.Ordinal)
            .Replace("%2F", "%2f", StringComparison.Ordinal)
            .Replace("%3D", "%3d", StringComparison.Ordinal);
    }

    private static ProcessStartInfo CreateCommonStartInfo(string fileName)
    {
        return new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
    }

    private sealed class FixedResponseHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(response);
        }
    }
}
