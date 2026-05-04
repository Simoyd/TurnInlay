using System.Diagnostics;
using System.Net;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class OpenCodeSidecarConnectionSecurityTests
{
    [Fact]
    public void CredentialRedactionRemovesPasswordBasicHeaderAndAuthorizationParameterForms()
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting(
            "opencodeavalonia",
            "test-password/with+symbols=");
        var authorization = credentials.Authorization.ToString();
        var token = credentials.Authorization.Parameter!;
        var encodedAuthorization = Uri.EscapeDataString(authorization);
        var encodedToken = Uri.EscapeDataString(token);
        var encodedPassword = Uri.EscapeDataString(credentials.Password);

        var text = string.Join(
            '\n',
            $"password={credentials.Password}",
            $"Authorization: {authorization}",
            $"authorization={encodedAuthorization}",
            $"authParameter={token}",
            $"authParameterEncoded={encodedToken}",
            $"passwordEncoded={encodedPassword}");

        var redacted = OpenCodeSidecarConnectionSecurity.RedactSensitiveText(text, credentials)!;

        Assert.DoesNotContain(credentials.Password, redacted, StringComparison.Ordinal);
        Assert.DoesNotContain(authorization, redacted, StringComparison.Ordinal);
        Assert.DoesNotContain(token, redacted, StringComparison.Ordinal);
        Assert.DoesNotContain(encodedAuthorization, redacted, StringComparison.Ordinal);
        Assert.DoesNotContain(encodedToken, redacted, StringComparison.Ordinal);
        Assert.DoesNotContain(encodedPassword, redacted, StringComparison.Ordinal);
        Assert.Contains("Basic <redacted>", redacted, StringComparison.Ordinal);
        Assert.Contains("Basic%20<redacted>", redacted, StringComparison.Ordinal);
        Assert.Contains("<redacted>", credentials.Redact(text), StringComparison.Ordinal);
    }

    [Fact]
    public async Task StartupFailureRedactsCredentialsFromChildOutput()
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "startup-secret");
        var startInfo = CreateCredentialEchoStartInfo(credentials);
        var launch = new OpenCodeSidecarLaunch(
            startInfo,
            "credential echo test process",
            new OpenCodeSidecarLeaseKey(
                "127.0.0.1",
                0,
                PureMode: false,
                "credential-echo-test",
                OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
                OpenCodeRuntimeSidecarIdentityKind.Dev,
                OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit,
                "credential-echo-test"),
            credentials);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => OpenCodeServerProcess.StartAsync(launch, CancellationToken.None));

        Assert.Contains("Output:", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Basic <redacted>", exception.Message, StringComparison.Ordinal);
        Assert.Contains("<redacted>", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Password, exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Authorization.ToString(), exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Authorization.Parameter!, exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(Uri.EscapeDataString(credentials.Authorization.Parameter!), exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GlobalEventStartupFailureRedactsCredentialsFromReasonPhrase()
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "event-secret");
        var reasonPhrase = $"Unauthorized {credentials.Password} {credentials.Authorization} {credentials.Authorization.Parameter}";
        await using var hub = new OpenCodeGlobalEventHub(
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

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => hub.SubscribeAsync(
            Path.GetTempPath(),
            "ses_redaction",
            static (_, _) => Task.CompletedTask,
            CancellationToken.None));

        Assert.Contains("401", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Basic <redacted>", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Password, exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Authorization.ToString(), exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Authorization.Parameter!, exception.Message, StringComparison.Ordinal);
    }

    private static ProcessStartInfo CreateCredentialEchoStartInfo(OpenCodeSidecarConnectionCredentials credentials)
    {
        var authorization = credentials.Authorization.ToString();
        var token = credentials.Authorization.Parameter!;
        var encodedToken = Uri.EscapeDataString(token);

        if (OperatingSystem.IsWindows())
        {
            var startInfo = CreateCommonStartInfo("cmd.exe");
            startInfo.ArgumentList.Add("/c");
            startInfo.ArgumentList.Add(
                $"echo password {credentials.Password} & echo Authorization: {authorization} & echo encoded {encodedToken} 1>&2 & ping -n 2 127.0.0.1 > nul & exit /b 17");
            return startInfo;
        }

        var shellStartInfo = CreateCommonStartInfo("/bin/sh");
        shellStartInfo.ArgumentList.Add("-c");
        shellStartInfo.ArgumentList.Add(
            $"printf '%s\n' 'password {credentials.Password}' 'Authorization: {authorization}' 'encoded {encodedToken}' >&2; sleep 0.2; exit 17");
        return shellStartInfo;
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
