using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class OpenCodeServerProcessLaunchTests
{
    [Fact]
    public void BinaryLaunchUsesNeutralStartupDirectoryInsteadOfWorkspace()
    {
        var selectedWorkspace = Path.Combine(Path.GetTempPath(), "selected-workspace", Guid.NewGuid().ToString("N"));
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");

        var launch = OpenCodeServerProcess.CreateBinaryLaunch(
            CreateFakeExecutablePath(),
            "fake sidecar",
            "127.0.0.1",
            0,
            pureMode: false,
            credentials,
            streamDiagnosticsEnabled: false);

        var neutralStartupDirectory = OpenCodeServerProcess.ResolveNeutralSidecarStartupDirectory();
        Assert.Equal(neutralStartupDirectory, launch.StartInfo.WorkingDirectory);
        Assert.NotEqual(selectedWorkspace, launch.StartInfo.WorkingDirectory);
        Assert.DoesNotContain(selectedWorkspace, launch.StartInfo.ArgumentList);
    }

    [Theory]
    [InlineData("\\\\server\\share\\repo")]
    [InlineData("Z:\\repo")]
    public void BinaryLaunchDoesNotRejectOrCanonicalizeWindowsWorkspaceAliases(string selectedWorkspace)
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");

        var launch = OpenCodeServerProcess.CreateBinaryLaunch(
            CreateFakeExecutablePath(),
            "fake sidecar",
            "127.0.0.1",
            0,
            pureMode: false,
            credentials,
            streamDiagnosticsEnabled: false);

        Assert.NotEqual(selectedWorkspace, launch.StartInfo.WorkingDirectory);
        Assert.DoesNotContain(selectedWorkspace, launch.StartInfo.ArgumentList);
    }

    [Fact]
    public void ManagedWslLaunchUsesRunnerSupervisorAndDoesNotPutSecretsOnCommandLine()
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");
        var originalWslEnv = Environment.GetEnvironmentVariable("WSLENV");
        var originalConfigDir = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_DIR");
        try
        {
            Environment.SetEnvironmentVariable("WSLENV", "HOST_SECRET/p");
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_DIR", "/tmp/host-config");

            var launch = OpenCodeServerProcess.CreateManagedWslRunnerLaunch(
                "Ubuntu",
                "/home/operator/.opencode/bin/opencode",
                "managed WSL test sidecar",
                "127.0.0.1",
                0,
                pureMode: true,
                credentials,
                streamDiagnosticsEnabled: true,
                wslExecutablePath: "wsl.exe");

            Assert.Contains("--distribution", launch.StartInfo.ArgumentList);
            Assert.Contains("Ubuntu", launch.StartInfo.ArgumentList);
            Assert.Contains("--exec", launch.StartInfo.ArgumentList);
            Assert.Contains("/bin/sh", launch.StartInfo.ArgumentList);
            Assert.Contains("-lc", launch.StartInfo.ArgumentList);
            Assert.Contains("/home/operator/.opencode/bin/opencode", launch.StartInfo.ArgumentList);
            Assert.DoesNotContain("serve", launch.StartInfo.ArgumentList);
            var execIndex = launch.StartInfo.ArgumentList.IndexOf("--exec");
            var lcIndex = launch.StartInfo.ArgumentList.IndexOf("-lc");
            var scriptIndex = lcIndex + 1;
            var script = launch.StartInfo.ArgumentList[scriptIndex];
            var launchId = launch.StartInfo.ArgumentList[scriptIndex + 7];
            Assert.Equal("/bin/sh", launch.StartInfo.ArgumentList[execIndex + 1]);
            Assert.StartsWith("set -eu\n", script, StringComparison.Ordinal);
            Assert.DoesNotContain("\r", script, StringComparison.Ordinal);
            Assert.Equal("oca-managed-wsl-runner", launch.StartInfo.ArgumentList[scriptIndex + 1]);
            Assert.Equal("/home/operator/.opencode/bin/opencode", launch.StartInfo.ArgumentList[scriptIndex + 2]);
            Assert.Equal("127.0.0.1", launch.StartInfo.ArgumentList[scriptIndex + 3]);
            Assert.Equal("0", launch.StartInfo.ArgumentList[scriptIndex + 4]);
            Assert.Equal("1", launch.StartInfo.ArgumentList[scriptIndex + 5]);
            Assert.Equal("1", launch.StartInfo.ArgumentList[scriptIndex + 6]);
            Assert.Matches("^oca-[0-9a-f]{32}$", launchId);
            Assert.DoesNotContain(credentials.Password, launch.StartInfo.ArgumentList);
            Assert.DoesNotContain(credentials.Authorization.ToString(), launch.StartInfo.ArgumentList);
            Assert.Equal(credentials.Password, launch.StartInfo.Environment[OpenCodeSidecarConnectionSecurity.PasswordEnvironmentVariable]);
            Assert.Contains(OpenCodeSidecarConnectionSecurity.PasswordEnvironmentVariable + "/u", launch.StartInfo.Environment["WSLENV"], StringComparison.Ordinal);
            Assert.Contains(OpenCodeRuntimeStreamDiagnostics.EnvironmentVariableName + "/u", launch.StartInfo.Environment["WSLENV"], StringComparison.Ordinal);
            Assert.DoesNotContain("HOST_SECRET", launch.StartInfo.Environment["WSLENV"], StringComparison.Ordinal);
            Assert.False(launch.StartInfo.Environment.ContainsKey("OPENCODE_CONFIG_DIR"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("WSLENV", originalWslEnv);
            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_DIR", originalConfigDir);
        }
    }

    [Fact]
    public void ManagedWslRunnerScriptContainsTargetedReadinessAndCleanupShape()
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");

        var launch = OpenCodeServerProcess.CreateManagedWslRunnerLaunch(
            "Ubuntu-24.04",
            "/home/test/.cache/opencode-avalonia/sidecars/current/opencode",
            "managed WSL test sidecar",
            "127.0.0.1",
            18080,
            pureMode: true,
            credentials,
            streamDiagnosticsEnabled: true,
            wslExecutablePath: "wsl.exe");

        var script = launch.StartInfo.ArgumentList[launch.StartInfo.ArgumentList.IndexOf("-lc") + 1];
        Assert.StartsWith("set -eu\n", script, StringComparison.Ordinal);
        Assert.EndsWith("\n", script, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", script, StringComparison.Ordinal);
        Assert.Contains("$sidecar\" serve --hostname \"$hostname\" --port \"$port\" --print-logs", script, StringComparison.Ordinal);
        Assert.Contains("--pure", script, StringComparison.Ordinal);
        Assert.Contains(OpenCodeManagedWslRunnerSupervisor.ReadyMarker, script, StringComparison.Ordinal);
        Assert.Contains("validate_endpoint()", script, StringComparison.Ordinal);
        Assert.Contains("http://127.0.0.1:*", script, StringComparison.Ordinal);
        Assert.Contains("http://localhost:*", script, StringComparison.Ordinal);
        Assert.Contains("http://\\[::1\\]:*", script, StringComparison.Ordinal);
        Assert.DoesNotContain("http://[::1]:*", script, StringComparison.Ordinal);
        Assert.Contains("sidecar_path=%s", script, StringComparison.Ordinal);
        Assert.Contains("sidecar_pid=%s", script, StringComparison.Ordinal);
        Assert.Contains("sidecar_pgid=%s", script, StringComparison.Ordinal);
        Assert.Contains("sidecar_start=%s", script, StringComparison.Ordinal);
        Assert.Contains("verify_target_group()", script, StringComparison.Ordinal);
        Assert.Contains("kill -TERM -- -\"$sidecar_pgid\"", script, StringComparison.Ordinal);
        Assert.Contains("kill -KILL -- -\"$sidecar_pgid\"", script, StringComparison.Ordinal);
        Assert.Contains("while IFS= read -r _", script, StringComparison.Ordinal);
        Assert.DoesNotContain("wsl --terminate", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("wsl --shutdown", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("pkill", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("pkill opencode", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(credentials.Password, script, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Authorization.ToString(), script, StringComparison.Ordinal);
    }

    [Fact]
    public void ManagedWslRunnerLaunchRequestsParentGraceBudgetLongerThanRunnerKillBudget()
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");
        var key = OpenCodeManagedWslRunnerSupervisor.ParentGracefulShutdownTimeoutMillisecondsEnvironmentVariable;
        var originalGrace = Environment.GetEnvironmentVariable(key);

        try
        {
            Environment.SetEnvironmentVariable(key, "not-a-number");

            var launch = OpenCodeServerProcess.CreateManagedWslRunnerLaunch(
                "Ubuntu-24.04",
                "/home/test/.cache/opencode-avalonia/sidecars/current/opencode",
                "managed WSL test sidecar",
                "127.0.0.1",
                18080,
                pureMode: false,
                credentials,
                streamDiagnosticsEnabled: false,
                wslExecutablePath: "wsl.exe");

            Assert.True(
                OpenCodeManagedWslRunnerSupervisor.ParentGracefulShutdownTimeoutMilliseconds
                > OpenCodeManagedWslRunnerSupervisor.RunnerTerminateThenKillBudgetMilliseconds);
            Assert.Equal(
                OpenCodeManagedWslRunnerSupervisor.ParentGracefulShutdownTimeoutMilliseconds.ToString(),
                launch.StartInfo.Environment[key]);
            Assert.Equal(
                TimeSpan.FromMilliseconds(OpenCodeManagedWslRunnerSupervisor.ParentGracefulShutdownTimeoutMilliseconds),
                WindowsJobContainedProcessHandle.ResolveGracefulShutdownTimeout(launch.StartInfo));
        }
        finally
        {
            Environment.SetEnvironmentVariable(key, originalGrace);
        }
    }

    [Fact]
    public void BinaryLaunchIgnoresInheritedManagedWslParentGraceEnvironment()
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");
        var key = OpenCodeManagedWslRunnerSupervisor.ParentGracefulShutdownTimeoutMillisecondsEnvironmentVariable;
        var originalGrace = Environment.GetEnvironmentVariable(key);

        try
        {
            Environment.SetEnvironmentVariable(key, "not-a-number");

            var launch = OpenCodeServerProcess.CreateBinaryLaunch(
                CreateFakeExecutablePath(),
                "fake sidecar",
                "127.0.0.1",
                18080,
                pureMode: false,
                credentials,
                streamDiagnosticsEnabled: false);

            Assert.False(launch.StartInfo.Environment.ContainsKey(key));
            Assert.Equal(TimeSpan.Zero, WindowsJobContainedProcessHandle.ResolveGracefulShutdownTimeout(launch.StartInfo));

            launch.StartInfo.Environment[key] = "120000";
            Assert.Equal(TimeSpan.Zero, WindowsJobContainedProcessHandle.ResolveGracefulShutdownTimeout(launch.StartInfo));
        }
        finally
        {
            Environment.SetEnvironmentVariable(key, originalGrace);
        }
    }

    [Fact]
    public void ManagedWslRunnerReadinessParsesMachineReadableEndpoint()
    {
        var parsed = OpenCodeManagedWslRunnerSupervisor.TryParseReadiness(
            OpenCodeManagedWslRunnerSupervisor.ReadyMarker + " {\"endpoint\":\"http://127.0.0.1:18080/\"}",
            out var endpoint);

        Assert.True(parsed);
        Assert.Equal(new Uri("http://127.0.0.1:18080/"), endpoint);
        Assert.False(OpenCodeManagedWslRunnerSupervisor.TryParseReadiness("opencode server listening on http://127.0.0.1:18080/", out _));
    }

    [Fact]
    public void ManagedWslExecutableResolutionDoesNotFallBackToAmbientPath()
    {
        var exception = Assert.Throws<FileNotFoundException>(() =>
            OpenCodeRuntimeSidecarResolver.ResolveWslExecutablePath(
                "/Windows",
                static _ => false));

        Assert.Contains("System32", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Sysnative", exception.Message, StringComparison.Ordinal);
        Assert.Contains("ambient PATH lookup is not used", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ManagedWslExecutableResolutionSelectsSystem32BeforeSysnativeByDefault()
    {
        var expectedSystem32 = Path.Combine("/Windows", "System32", "wsl.exe");
        var expectedSysnative = Path.Combine("/Windows", "Sysnative", "wsl.exe");
        var resolved = OpenCodeRuntimeSidecarResolver.ResolveWslExecutablePath(
            "/Windows",
            path => string.Equals(path, expectedSystem32, StringComparison.Ordinal)
                    || string.Equals(path, expectedSysnative, StringComparison.Ordinal));

        Assert.Equal(expectedSystem32, resolved);
    }

    [Fact]
    public void ManagedWslExecutableResolutionCanPreferSysnativeForWow64Hosts()
    {
        var expectedSystem32 = Path.Combine("/Windows", "System32", "wsl.exe");
        var expectedSysnative = Path.Combine("/Windows", "Sysnative", "wsl.exe");
        var resolved = OpenCodeRuntimeSidecarResolver.ResolveWslExecutablePath(
            "/Windows",
            path => string.Equals(path, expectedSystem32, StringComparison.Ordinal)
                    || string.Equals(path, expectedSysnative, StringComparison.Ordinal),
            preferSysnative: true);

        Assert.Equal(expectedSysnative, resolved);
    }

    [Fact]
    public void ManagedWslExecutableResolutionFallsBackToSysnativeWhenSystem32IsMissing()
    {
        var expectedSysnative = Path.Combine("/Windows", "Sysnative", "wsl.exe");
        var resolved = OpenCodeRuntimeSidecarResolver.ResolveWslExecutablePath(
            "/Windows",
            path => string.Equals(path, expectedSysnative, StringComparison.Ordinal));

        Assert.Equal(expectedSysnative, resolved);
    }

    [Fact]
    public void NeutralStartupDirectoryResolvesToExistingNonWorkspaceDirectory()
    {
        var neutralStartupDirectory = OpenCodeServerProcess.ResolveNeutralSidecarStartupDirectory();

        Assert.False(string.IsNullOrWhiteSpace(neutralStartupDirectory));
        Assert.True(Directory.Exists(neutralStartupDirectory));
    }

    [Fact]
    public async Task CreateLaunchAsyncCancelledBeforeResolutionDoesNotWrapCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var request = new OpenCodeSidecarLeaseRequest(
            Path.Combine(Path.GetTempPath(), "cancelled-launch", Guid.NewGuid().ToString("N")),
            "127.0.0.1",
            0,
            PureMode: false);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => OpenCodeServerProcess.CreateLaunchAsync(request, cancellation.Token));
    }

    [Fact]
    public void WindowsProcessInformationUsesRawHandlesForCreateProcessMarshalling()
    {
        var launcherType = typeof(OpenCodeManagedSidecarProcessLauncher).Assembly.GetType("OpenCodeAvalonia.Runtime.WindowsJobContainedProcessHandle");
        Assert.NotNull(launcherType);
        var processInformationType = launcherType!.GetNestedType("PROCESS_INFORMATION", BindingFlags.NonPublic);
        Assert.NotNull(processInformationType);

        var handleFields = processInformationType!
            .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(static field => field.Name is "hProcess" or "hThread")
            .ToArray();

        Assert.Equal(2, handleFields.Length);
        Assert.All(handleFields, field =>
        {
            Assert.Equal(typeof(IntPtr), field.FieldType);
            Assert.False(typeof(SafeHandle).IsAssignableFrom(field.FieldType));
        });
    }

    [Fact]
    public async Task StartAsyncReadsEndpointAndDisposeStopsFakeSidecarProcess()
    {
        var launch = CreateFakeServerLaunch(new Uri("http://127.0.0.1:18080/"), expectedPort: 18080);

        var process = await OpenCodeServerProcess.StartAsync(launch, CancellationToken.None);

        Assert.True(process.IsRunning);

        await process.DisposeAsync();

        Assert.False(process.IsRunning);
    }

    [Fact]
    public async Task StartAsyncDisposesPartialProcessWhenEndpointValidationFails()
    {
        var launch = CreateFakeServerLaunch(new Uri("http://127.0.0.1:18081/"), expectedPort: 18080);

        await Assert.ThrowsAsync<InvalidOperationException>(() => OpenCodeServerProcess.StartAsync(launch, CancellationToken.None));
    }

    [Fact]
    public async Task StartAsyncEarlyExitIncludesExitCodeAndRedactedOutput()
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");
        var launch = CreateFakeServerLaunch(CreateEarlyExitStartInfo(credentials.Password), credentials, expectedPort: 18080);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => OpenCodeServerProcess.StartAsync(launch, CancellationToken.None));

        Assert.Contains("exited before startup completed", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Exit code:", exception.Message, StringComparison.Ordinal);
        Assert.Contains("<redacted>", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Password, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DisposeAsyncDelegatesToProcessHandleWithoutPreemptiveKill()
    {
        var handle = new RecordingManagedSidecarProcessHandle();
        var process = new OpenCodeServerProcess(handle, new Uri("http://127.0.0.1:18080/"));

        await process.DisposeAsync();

        Assert.False(handle.KillCalled);
        Assert.True(handle.DisposeCalled);
        Assert.Equal(new[] { "DisposeAsync" }, handle.Calls);
    }

    private static string CreateFakeExecutablePath()
    {
        return OperatingSystem.IsWindows()
            ? @"C:\opencode-test\opencode.exe"
            : "/opencode-test/opencode";
    }

    private static OpenCodeSidecarLaunch CreateFakeServerLaunch(Uri reportedEndpoint, int expectedPort)
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");
        var startInfo = CreateFakeServerStartInfo(reportedEndpoint);
        return CreateFakeServerLaunch(startInfo, credentials, expectedPort);
    }

    private static OpenCodeSidecarLaunch CreateFakeServerLaunch(
        ProcessStartInfo startInfo,
        OpenCodeSidecarConnectionCredentials credentials,
        int expectedPort)
    {
        var key = new OpenCodeSidecarLeaseKey(
            OpenCodeSharedSidecarLeaseManager.CreateTargetBucket(new OpenCodeSidecarLeaseRequest(Path.GetTempPath(), "127.0.0.1", expectedPort, PureMode: false)),
            "127.0.0.1",
            expectedPort,
            PureMode: false,
            "fake-contained-sidecar",
            OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
            OpenCodeRuntimeSidecarIdentityKind.Dev,
            OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit,
            StreamDiagnosticsEnabled: false,
            StreamDiagnosticsSchemaMarker: OpenCodeRuntimeStreamDiagnostics.SchemaMarker,
            "fake-launch-environment");
        return new OpenCodeSidecarLaunch(
            startInfo,
            "fake contained sidecar test process",
            key,
            OpenCodeRuntimeDiagnosticSidecarProvenance.Unknown(OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit, OpenCodeRuntimeStreamDiagnostics.SchemaMarker, false),
            credentials);
    }

    private static ProcessStartInfo CreateEarlyExitStartInfo(string secret)
    {
        if (OperatingSystem.IsWindows())
        {
            var startInfo = CreateCommonStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe"));
            startInfo.ArgumentList.Add("/c");
            startInfo.ArgumentList.Add($"echo startup failed {secret} 1>&2 & exit /b 7");
            return startInfo;
        }

        var shellStartInfo = CreateCommonStartInfo("/bin/sh");
        shellStartInfo.ArgumentList.Add("-c");
        shellStartInfo.ArgumentList.Add($"printf '%s\n' 'startup failed {secret}' >&2; exit 7");
        return shellStartInfo;
    }

    private static ProcessStartInfo CreateFakeServerStartInfo(Uri reportedEndpoint)
    {
        if (OperatingSystem.IsWindows())
        {
            var startInfo = CreateCommonStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe"));
            startInfo.ArgumentList.Add("/c");
            startInfo.ArgumentList.Add($"echo opencode server listening on {reportedEndpoint} & ping -n 30 127.0.0.1 > nul");
            return startInfo;
        }

        var shellStartInfo = CreateCommonStartInfo("/bin/sh");
        shellStartInfo.ArgumentList.Add("-c");
        shellStartInfo.ArgumentList.Add($"printf '%s\n' 'opencode server listening on {reportedEndpoint}'; sleep 30");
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

    private sealed class RecordingManagedSidecarProcessHandle : IOpenCodeManagedSidecarProcessHandle
    {
        private readonly List<string> _calls = [];

        public bool HasExited { get; private set; }

        public int? ExitCode => null;

        public StreamReader StandardOutput { get; } = new(Stream.Null);

        public StreamReader StandardError { get; } = new(Stream.Null);

        public bool KillCalled { get; private set; }

        public bool DisposeCalled { get; private set; }

        public IReadOnlyList<string> Calls => _calls;

        public void Kill()
        {
            KillCalled = true;
            _calls.Add(nameof(Kill));
        }

        public Task WaitForExitAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            DisposeCalled = true;
            HasExited = true;
            _calls.Add(nameof(DisposeAsync));
            return ValueTask.CompletedTask;
        }
    }
}
