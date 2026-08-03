using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenCodeAvalonia.Core;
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
    public void WslHostProcessWorkingDirectoryUsesExecutableDirectoryWhenAvailable()
    {
        var root = Path.Combine(Path.GetTempPath(), "oca-wsl-host-cwd-" + Guid.NewGuid().ToString("N"));
        var system32 = Path.Combine(root, "Windows", "System32");
        Directory.CreateDirectory(system32);
        var wslExe = Path.Combine(system32, "wsl.exe");
        File.WriteAllText(wslExe, string.Empty);
        try
        {
            Assert.Equal(system32, OpenCodeRuntimeSidecarResolver.ResolveWslHostWorkingDirectory(wslExe));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void BinaryLaunchUsesOnlyEnvironmentRootForOpenCodeOwnedStateIsolation()
    {
        var root = Path.Combine(Path.GetTempPath(), "oca-runtime-test-" + Guid.NewGuid().ToString("N"));
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");
        try
        {
            var launch = OpenCodeServerProcess.CreateBinaryLaunch(
                CreateFakeExecutablePath(),
                "fake sidecar",
                "127.0.0.1",
                0,
                pureMode: false,
                credentials,
                streamDiagnosticsEnabled: false,
                Path.Combine(root, "sidecar-state"));

            Assert.Equal(Path.Combine(root, "sidecar-state"), launch.StartInfo.Environment["OPENCODE_AVALONIA_ENVIRONMENT_ROOT"]);
            Assert.False(launch.StartInfo.Environment.ContainsKey("XDG_CONFIG_HOME"));
            Assert.False(launch.StartInfo.Environment.ContainsKey("XDG_DATA_HOME"));
            Assert.False(launch.StartInfo.Environment.ContainsKey("XDG_CACHE_HOME"));
            Assert.False(launch.StartInfo.Environment.ContainsKey("XDG_STATE_HOME"));
            Assert.False(launch.StartInfo.Environment.ContainsKey("OPENCODE_CONFIG_DIR"));
            Assert.False(launch.StartInfo.Environment.ContainsKey("OPENCODE_DB"));
            Assert.False(launch.StartInfo.Environment.ContainsKey("OPENCODE_PLUGIN_META_FILE"));
            Assert.True(Directory.Exists(Path.Combine(root, "sidecar-state")));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void LeaseKeyIncludesSidecarEnvironmentRootSoProfilesDoNotShareProcess()
    {
        var requestA = new OpenCodeSidecarLeaseRequest(
            "/repo",
            "127.0.0.1",
            0,
            PureMode: false,
            SidecarEnvironmentRoot: Path.Combine(Path.GetTempPath(), "oca-env-a"));
        var requestB = requestA with { SidecarEnvironmentRoot = Path.Combine(Path.GetTempPath(), "oca-env-b") };

        var keyA = OpenCodeSidecarLeaseKeyFactory.Create(
            requestA,
            "/tmp/opencode",
            OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
            OpenCodeRuntimeSidecarIdentityKind.Dev,
            OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit);
        var keyB = OpenCodeSidecarLeaseKeyFactory.Create(
            requestB,
            "/tmp/opencode",
            OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
            OpenCodeRuntimeSidecarIdentityKind.Dev,
            OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit);

        Assert.NotEqual(keyA, keyB);
        Assert.EndsWith("oca-env-a", keyA.SidecarEnvironmentRoot, StringComparison.Ordinal);
        Assert.EndsWith("oca-env-b", keyB.SidecarEnvironmentRoot, StringComparison.Ordinal);
    }

    [Fact]
    public void ManagedWslLeaseKeyIncludesStateLabelWithoutPathNormalizingWindowsStorage()
    {
        var scopeA = CreateManagedWslStateScope("source-dev");
        var scopeB = CreateManagedWslStateScope("main");
        var requestA = new OpenCodeSidecarLeaseRequest(
            "/repo",
            "127.0.0.1",
            0,
            PureMode: false,
            OpenCodeRuntimeAcquisitionKind.ManagedWsl,
            OpenCodeRuntimeTargetKind.WslDistro,
            "Ubuntu-24.04",
            ManagedWslStateScope: scopeA,
            SidecarEnvironmentRoot: @"C:\Users\operator\AppData\Local\OpenCodeAvalonia\source-dev\sidecar-state");
        var requestB = requestA with { ManagedWslStateScope = scopeB };

        var keyA = OpenCodeSidecarLeaseKeyFactory.Create(
            requestA,
            "/tmp/opencode",
            OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
            OpenCodeRuntimeSidecarIdentityKind.Dev,
            OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit);
        var keyB = OpenCodeSidecarLeaseKeyFactory.Create(
            requestB,
            "/tmp/opencode",
            OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
            OpenCodeRuntimeSidecarIdentityKind.Dev,
            OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit);

        Assert.NotEqual(keyA, keyB);
        Assert.Equal(string.Empty, keyA.SidecarEnvironmentRoot);
        Assert.Equal(scopeA.Identity, keyA.ManagedWslStateScope);
        Assert.Equal(scopeB.Identity, keyB.ManagedWslStateScope);
        Assert.Equal(scopeA.Identity, keyA.TargetBucket.ManagedWslStateScope);
        Assert.Equal(scopeB.Identity, keyB.TargetBucket.ManagedWslStateScope);
    }

    [Fact]
    public void LeaseKeyFingerprintIgnoresInheritedGenericMutableRoots()
    {
        var originalConfigHome = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        var originalDataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        var originalCacheHome = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
        var originalStateHome = Environment.GetEnvironmentVariable("XDG_STATE_HOME");
        var originalPluginMetaFile = Environment.GetEnvironmentVariable("OPENCODE_PLUGIN_META_FILE");
        try
        {
            var request = new OpenCodeSidecarLeaseRequest(
                "/repo",
                "127.0.0.1",
                0,
                PureMode: false);
            Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", "/tmp/oca-xdg-a/config");
            Environment.SetEnvironmentVariable("XDG_DATA_HOME", "/tmp/oca-xdg-a/data");
            Environment.SetEnvironmentVariable("XDG_CACHE_HOME", "/tmp/oca-xdg-a/cache");
            Environment.SetEnvironmentVariable("XDG_STATE_HOME", "/tmp/oca-xdg-a/state");
            Environment.SetEnvironmentVariable("OPENCODE_PLUGIN_META_FILE", "/tmp/oca-xdg-a/state/plugin-meta.json");
            var keyA = OpenCodeSidecarLeaseKeyFactory.Create(
                request,
                "/tmp/opencode",
                OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
                OpenCodeRuntimeSidecarIdentityKind.Dev,
                OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit);

            Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", "/tmp/oca-xdg-b/config");
            Environment.SetEnvironmentVariable("XDG_DATA_HOME", "/tmp/oca-xdg-b/data");
            Environment.SetEnvironmentVariable("XDG_CACHE_HOME", "/tmp/oca-xdg-b/cache");
            Environment.SetEnvironmentVariable("XDG_STATE_HOME", "/tmp/oca-xdg-b/state");
            Environment.SetEnvironmentVariable("OPENCODE_PLUGIN_META_FILE", "/tmp/oca-xdg-b/state/plugin-meta.json");
            var keyB = OpenCodeSidecarLeaseKeyFactory.Create(
                request,
                "/tmp/opencode",
                OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
                OpenCodeRuntimeSidecarIdentityKind.Dev,
                OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit);

            Assert.Equal(keyA.LaunchEnvironmentFingerprint, keyB.LaunchEnvironmentFingerprint);
            Assert.Equal(keyA, keyB);
        }
        finally
        {
            Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", originalConfigHome);
            Environment.SetEnvironmentVariable("XDG_DATA_HOME", originalDataHome);
            Environment.SetEnvironmentVariable("XDG_CACHE_HOME", originalCacheHome);
            Environment.SetEnvironmentVariable("XDG_STATE_HOME", originalStateHome);
            Environment.SetEnvironmentVariable("OPENCODE_PLUGIN_META_FILE", originalPluginMetaFile);
        }
    }

    [Theory]
    [InlineData("XDG_STATE_HOME", "/tmp/oca-state-a", "/tmp/oca-state-b")]
    [InlineData("OPENCODE_PLUGIN_META_FILE", "/tmp/oca-plugin-a/plugin-meta.json", "/tmp/oca-plugin-b/plugin-meta.json")]
    public void LeaseKeyFingerprintIgnoresInheritedStateAndPluginMetadataRoots(string variable, string valueA, string valueB)
    {
        var original = Environment.GetEnvironmentVariable(variable);
        try
        {
            var request = new OpenCodeSidecarLeaseRequest(
                "/repo",
                "127.0.0.1",
                0,
                PureMode: false);
            Environment.SetEnvironmentVariable(variable, valueA);
            var keyA = OpenCodeSidecarLeaseKeyFactory.Create(
                request,
                "/tmp/opencode",
                OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
                OpenCodeRuntimeSidecarIdentityKind.Dev,
                OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit);

            Environment.SetEnvironmentVariable(variable, valueB);
            var keyB = OpenCodeSidecarLeaseKeyFactory.Create(
                request,
                "/tmp/opencode",
                OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
                OpenCodeRuntimeSidecarIdentityKind.Dev,
                OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit);

            Assert.Equal(keyA.LaunchEnvironmentFingerprint, keyB.LaunchEnvironmentFingerprint);
            Assert.Equal(keyA, keyB);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, original);
        }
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
                18080,
                pureMode: true,
                credentials,
                streamDiagnosticsEnabled: true,
                wslExecutablePath: "wsl.exe",
                managedWslStateScope: CreateManagedWslStateScope());

            Assert.Contains("--distribution", launch.StartInfo.ArgumentList);
            Assert.Contains("Ubuntu", launch.StartInfo.ArgumentList);
            Assert.Contains("--exec", launch.StartInfo.ArgumentList);
            Assert.Contains("/bin/sh", launch.StartInfo.ArgumentList);
            Assert.Contains("-lc", launch.StartInfo.ArgumentList);
            Assert.Contains("/home/operator/.opencode/bin/opencode", launch.StartInfo.ArgumentList);
            Assert.False(launch.StartInfo.RedirectStandardInput);
            Assert.DoesNotContain("serve", launch.StartInfo.ArgumentList);
            var execIndex = launch.StartInfo.ArgumentList.IndexOf("--exec");
            var lcIndex = launch.StartInfo.ArgumentList.IndexOf("-lc");
            var scriptIndex = lcIndex + 1;
            var script = launch.StartInfo.ArgumentList[scriptIndex];
            var launchId = launch.StartInfo.ArgumentList[scriptIndex + 8];
            Assert.Equal("/bin/sh", launch.StartInfo.ArgumentList[execIndex + 1]);
            Assert.StartsWith("set -eu\n", script, StringComparison.Ordinal);
            Assert.DoesNotContain("\r", script, StringComparison.Ordinal);
            Assert.Equal("oca-managed-wsl-runner", launch.StartInfo.ArgumentList[scriptIndex + 1]);
            Assert.Equal("/home/operator/.opencode/bin/opencode", launch.StartInfo.ArgumentList[scriptIndex + 2]);
            Assert.Matches("^[A-Za-z0-9_-]+$", launch.StartInfo.ArgumentList[scriptIndex + 3]);
            Assert.Equal("127.0.0.1", launch.StartInfo.ArgumentList[scriptIndex + 4]);
            Assert.Equal("18080", launch.StartInfo.ArgumentList[scriptIndex + 5]);
            Assert.Equal("1", launch.StartInfo.ArgumentList[scriptIndex + 6]);
            Assert.Equal("1", launch.StartInfo.ArgumentList[scriptIndex + 7]);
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
    public void ManagedWslLaunchExportsStateScopeWithoutHostPathTranslation()
    {
        var root = Path.Combine(Path.GetTempPath(), "oca-wsl-runtime-test-" + Guid.NewGuid().ToString("N"));
        var scope = CreateManagedWslStateScope("source-dev");
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");
        try
        {
            var launch = OpenCodeServerProcess.CreateManagedWslRunnerLaunch(
                "Ubuntu-24.04",
                "/home/test/.cache/opencodeavalonia/sidecars/current/opencode",
                "managed WSL test sidecar",
                "127.0.0.1",
                18080,
                pureMode: false,
                credentials,
                streamDiagnosticsEnabled: false,
                wslExecutablePath: "wsl.exe",
                managedWslStateScope: scope);

            Assert.Equal(scope.EnvironmentLabel, launch.StartInfo.Environment[OpenCodeManagedWslRunnerSupervisor.StateEnvironmentLabelEnvironmentVariable]);
            Assert.False(launch.StartInfo.Environment.ContainsKey(OpenCodeManagedWslRunnerSupervisor.SidecarEnvironmentRootEnvironmentVariable));
            Assert.Contains(OpenCodeManagedWslRunnerSupervisor.StateEnvironmentLabelEnvironmentVariable + "/u", launch.StartInfo.Environment["WSLENV"], StringComparison.Ordinal);
            Assert.DoesNotContain("OPENCODE_AVALONIA_MANAGED_WSL_STATE_LAYOUT_VERSION", launch.StartInfo.Environment["WSLENV"], StringComparison.Ordinal);
            Assert.DoesNotContain("OPENCODE_AVALONIA_MANAGED_WSL_STATE_ENVIRONMENT_ROOT_HASH", launch.StartInfo.Environment["WSLENV"], StringComparison.Ordinal);
            Assert.DoesNotContain("/up", launch.StartInfo.Environment["WSLENV"], StringComparison.Ordinal);
            Assert.DoesNotContain(launch.StartInfo.Environment.Keys, static key => key.Contains('/', StringComparison.Ordinal));
            Assert.False(launch.StartInfo.Environment.ContainsKey("OPENCODE_CONFIG_DIR"));
            Assert.False(Directory.Exists(Path.Combine(root, "sidecar-state")));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void ManagedWslRuntimePortZeroResolvesToConcreteNonDefaultPortBeforeLaunch()
    {
        var request = new OpenCodeSidecarLeaseRequest(
            "/home/operator/source/repos/OpenCodeAvalonia",
            "127.0.0.1",
            0,
            PureMode: false,
            OpenCodeRuntimeAcquisitionKind.ManagedWsl,
            OpenCodeRuntimeTargetKind.WslDistro,
            "Ubuntu-24.04");

        var resolved = OpenCodeServerProcess.ResolveManagedWslPortIfNeeded(request);

        Assert.NotEqual(0, resolved.Port);
        Assert.NotEqual(4096, resolved.Port);
        Assert.Equal(request.AcquisitionKind, resolved.AcquisitionKind);
        Assert.Equal(request.TargetKind, resolved.TargetKind);
        Assert.Equal(request.TargetAuthority, resolved.TargetAuthority);

        var fixedPort = OpenCodeServerProcess.ResolveManagedWslPortIfNeeded(request with { Port = 18080 });
        var builtInPortZero = OpenCodeServerProcess.ResolveManagedWslPortIfNeeded(request with { AcquisitionKind = OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid });
        Assert.Equal(18080, fixedPort.Port);
        Assert.Equal(0, builtInPortZero.Port);
    }

    [Fact]
    public void ManagedWslRunnerLaunchReceivesConcreteResolvedPort()
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");
        var request = OpenCodeServerProcess.ResolveManagedWslPortIfNeeded(new OpenCodeSidecarLeaseRequest(
            "/home/operator/source/repos/OpenCodeAvalonia",
            "127.0.0.1",
            0,
            PureMode: false,
            OpenCodeRuntimeAcquisitionKind.ManagedWsl,
            OpenCodeRuntimeTargetKind.WslDistro,
            "Ubuntu-24.04"));

        var launch = OpenCodeServerProcess.CreateManagedWslRunnerLaunch(
            "Ubuntu-24.04",
            "/home/test/.cache/opencodeavalonia/sidecars/current/opencode",
            "managed WSL test sidecar",
            request.Hostname,
            request.Port,
            pureMode: false,
            credentials,
            streamDiagnosticsEnabled: false,
            wslExecutablePath: "wsl.exe",
            managedWslStateScope: CreateManagedWslStateScope());

        var scriptIndex = launch.StartInfo.ArgumentList.IndexOf("-lc") + 1;
        Assert.Equal(request.Port.ToString(), launch.StartInfo.ArgumentList[scriptIndex + 5]);
        Assert.NotEqual("0", launch.StartInfo.ArgumentList[scriptIndex + 5]);
        Assert.NotEqual("4096", launch.StartInfo.ArgumentList[scriptIndex + 5]);
    }

    [Fact]
    public void ManagedWslRunnerLaunchRejectsPortZeroAtBoundary()
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");

        var exception = Assert.Throws<InvalidOperationException>(() =>
            OpenCodeServerProcess.CreateManagedWslRunnerLaunch(
                "Ubuntu-24.04",
                "/home/test/.cache/opencodeavalonia/sidecars/current/opencode",
                "managed WSL test sidecar",
                "127.0.0.1",
                0,
                pureMode: false,
                credentials,
                streamDiagnosticsEnabled: false,
                wslExecutablePath: "wsl.exe"));

        Assert.Contains("concrete non-zero port", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ManagedWslRunnerLaunchRejectsMissingStateLabelAtBoundary()
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");

        var exception = Assert.Throws<InvalidOperationException>(() =>
            OpenCodeServerProcess.CreateManagedWslRunnerLaunch(
                "Ubuntu-24.04",
                "/home/test/.cache/opencodeavalonia/sidecars/current/opencode",
                "managed WSL test sidecar",
                "127.0.0.1",
                18080,
                pureMode: false,
                credentials,
                streamDiagnosticsEnabled: false,
                wslExecutablePath: "wsl.exe"));

        Assert.Contains("requires a state label", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ManagedWslRunnerScriptContainsTargetedReadinessAndCleanupShape()
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");

        var launch = OpenCodeServerProcess.CreateManagedWslRunnerLaunch(
            "Ubuntu-24.04",
            "/home/test/.cache/opencodeavalonia/sidecars/current/opencode",
            "managed WSL test sidecar",
            "127.0.0.1",
            18080,
            pureMode: true,
            credentials,
            streamDiagnosticsEnabled: true,
            wslExecutablePath: "wsl.exe",
            managedWslStateScope: CreateManagedWslStateScope());

        var script = launch.StartInfo.ArgumentList[launch.StartInfo.ArgumentList.IndexOf("-lc") + 1];
        Assert.StartsWith("set -eu\n", script, StringComparison.Ordinal);
        Assert.EndsWith("\n", script, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", script, StringComparison.Ordinal);
        Assert.Contains("/usr/bin/python3 -I -S -c \"$verifier\"", script, StringComparison.Ordinal);
        Assert.Contains("os.memfd_create", script, StringComparison.Ordinal);
        Assert.Contains("os.execve(sealed_path", script, StringComparison.Ordinal);
        Assert.Contains("--pure", script, StringComparison.Ordinal);
        Assert.Contains(OpenCodeManagedWslRunnerSupervisor.ReadyMarker, script, StringComparison.Ordinal);
        Assert.Contains(OpenCodeManagedWslRunnerSupervisor.ChildOutputPrefix, script, StringComparison.Ordinal);
        Assert.Contains("MAX_LINE = 8192", script, StringComparison.Ordinal);
        Assert.Contains("endpoint.rstrip(\"/\") in (\"http://127.0.0.1:\" + port", script, StringComparison.Ordinal);
        Assert.Contains("[sidecar output content omitted]", script, StringComparison.Ordinal);
        Assert.Contains("Managed WSL runner requires a concrete non-zero port.", script, StringComparison.Ordinal);
        Assert.DoesNotContain("[ \"$port\" -ge 0 ]", script, StringComparison.Ordinal);
        Assert.DoesNotContain("[ \"$port\" != \"0\" ]", script, StringComparison.Ordinal);
        Assert.Contains("sidecar_source_path=%s", script, StringComparison.Ordinal);
        Assert.Contains("sidecar_executable_identity=%s", script, StringComparison.Ordinal);
        Assert.Contains("sidecar_pid=%s", script, StringComparison.Ordinal);
        Assert.Contains("sidecar_pgid=%s", script, StringComparison.Ordinal);
        Assert.Contains("sidecar_start=%s", script, StringComparison.Ordinal);
        Assert.Contains("classify_target_group()", script, StringComparison.Ordinal);
        Assert.Contains("stop_owned_group()", script, StringComparison.Ordinal);
        Assert.Contains("cleanup_status=no-live-target", script, StringComparison.Ordinal);
        Assert.Contains("cleanup_status=cleanup-success", script, StringComparison.Ordinal);
        Assert.Contains("cleanup_status=uncertain", script, StringComparison.Ordinal);
        Assert.Contains("mark_cleanup_uncertain()", script, StringComparison.Ordinal);
        Assert.Contains("stdout_pipe=$runtime_root/$launch_id.stdout.pipe", script, StringComparison.Ordinal);
        Assert.Contains("stderr_pipe=$runtime_root/$launch_id.stderr.pipe", script, StringComparison.Ordinal);
        Assert.Contains("mkfifo \"$stdout_pipe\" \"$stderr_pipe\"", script, StringComparison.Ordinal);
        Assert.Contains("stop_log_readers()", script, StringComparison.Ordinal);
        Assert.Contains("cleanup_resources() { cleanup_succeeded=0; if stop_owned_group; then cleanup_succeeded=1; else mark_cleanup_uncertain; fi; stop_log_readers;", script, StringComparison.Ordinal);
        Assert.Contains("cleanup() { status=$?; set +e; trap - EXIT INT TERM HUP; cleanup_resources;", script, StringComparison.Ordinal);
        Assert.Contains("sidecar_is_verified_image()", script, StringComparison.Ordinal);
        Assert.DoesNotContain("sidecar_command_matches()", script, StringComparison.Ordinal);
        Assert.DoesNotContain("grep -qx \"sidecar_pgid=$sidecar_pgid\" \"$metadata\"", script, StringComparison.Ordinal);
        Assert.DoesNotContain("stop_verified_group", script, StringComparison.Ordinal);
        Assert.DoesNotContain("stop_owned_group; rm -f", script, StringComparison.Ordinal);
        Assert.Contains("kill -TERM -\"$sidecar_pgid\"", script, StringComparison.Ordinal);
        Assert.Contains("kill -KILL -\"$sidecar_pgid\"", script, StringComparison.Ordinal);
        Assert.DoesNotContain("kill -TERM -- -\"$sidecar_pgid\"", script, StringComparison.Ordinal);
        Assert.DoesNotContain("kill -KILL -- -\"$sidecar_pgid\"", script, StringComparison.Ordinal);
        Assert.Contains("kill-stopped-owned-group", script, StringComparison.Ordinal);
        Assert.Contains("case \"$cleanup_status\" in no-live-target) return 0 ;; uncertain) return 1 ;; esac", script, StringComparison.Ordinal);
        Assert.DoesNotContain("stopped-in-memory-group", script, StringComparison.Ordinal);
        Assert.Contains("while IFS= read -r _", script, StringComparison.Ordinal);
        Assert.DoesNotContain("while IFS= read -r _; do :; done; cleanup_resources", script, StringComparison.Ordinal);
        Assert.Contains("O_NONBLOCK | os.O_NOFOLLOW", script, StringComparison.Ordinal);
        Assert.Contains("MAX_DEPTH = 32", script, StringComparison.Ordinal);
        Assert.Contains("exec 3<&0", script, StringComparison.Ordinal);
        Assert.Contains("< \"$stdout_pipe\" & stdout_reader=$!", script, StringComparison.Ordinal);
        Assert.Contains("< \"$stderr_pipe\" & stderr_reader=$!", script, StringComparison.Ordinal);
        Assert.Contains("3<&- </dev/null >\"$stdout_pipe\" 2>\"$stderr_pipe\"", script, StringComparison.Ordinal);
        Assert.DoesNotContain("stdout_log", script, StringComparison.Ordinal);
        Assert.DoesNotContain("stderr_log", script, StringComparison.Ordinal);
        Assert.DoesNotContain("stdout_tail", script, StringComparison.Ordinal);
        Assert.DoesNotContain("stderr_tail", script, StringComparison.Ordinal);
        Assert.DoesNotContain("tail -n +1 -f", script, StringComparison.Ordinal);
        Assert.Contains("state_environment_label=${" + OpenCodeManagedWslRunnerSupervisor.StateEnvironmentLabelEnvironmentVariable + ":-}", script, StringComparison.Ordinal);
        Assert.Contains("unset OPENCODE_AVALONIA_MANAGED_WSL_STATE_ENVIRONMENT_LABEL", script, StringComparison.Ordinal);
        Assert.True(
            script.IndexOf("state_environment_label=${" + OpenCodeManagedWslRunnerSupervisor.StateEnvironmentLabelEnvironmentVariable + ":-}", StringComparison.Ordinal) <
            script.IndexOf("unset OPENCODE_AVALONIA_MANAGED_WSL_STATE_ENVIRONMENT_LABEL", StringComparison.Ordinal));
        Assert.Contains("sidecar_environment_root=$native_home/.local/state/opencodeavalonia/$state_environment_label/sidecar-state", script, StringComparison.Ordinal);
        Assert.Contains("runtime_root=${XDG_RUNTIME_DIR:-${TMPDIR:-/tmp}}/opencodeavalonia/managed-wsl-runner", script, StringComparison.Ordinal);
        Assert.DoesNotContain("/opencode-avalonia/", script, StringComparison.Ordinal);
        Assert.DoesNotContain("state_layout_version", script, StringComparison.Ordinal);
        Assert.DoesNotContain("state_environment_root_hash", script, StringComparison.Ordinal);
        Assert.DoesNotContain("managed-wsl/$state_layout_version", script, StringComparison.Ordinal);
        Assert.Contains("command -v realpath", script, StringComparison.Ordinal);
        Assert.Contains("command -v stat", script, StringComparison.Ordinal);
        Assert.Contains("verify_existing_state_ancestors \"$sidecar_environment_root\"", script, StringComparison.Ordinal);
        Assert.Contains("verify_native_state_path \"$sidecar_environment_root\" 'managed WSL state root'", script, StringComparison.Ordinal);
        Assert.DoesNotContain("sidecar_home=", script, StringComparison.Ordinal);
        Assert.DoesNotContain("export HOME=", script, StringComparison.Ordinal);
        Assert.DoesNotContain("export XDG_CONFIG_HOME", script, StringComparison.Ordinal);
        Assert.DoesNotContain("export OPENCODE_CONFIG_DIR", script, StringComparison.Ordinal);
        Assert.Contains("export OPENCODE_AVALONIA_ENVIRONMENT_ROOT=\"$sidecar_environment_root\"", script, StringComparison.Ordinal);
        Assert.Contains("setsid -- /usr/bin/python3 -I -S -c", script, StringComparison.Ordinal);
        Assert.True(
            script.IndexOf("export OPENCODE_AVALONIA_ENVIRONMENT_ROOT=\"$sidecar_environment_root\"", StringComparison.Ordinal) <
            script.IndexOf("setsid -- /usr/bin/python3 -I -S -c", StringComparison.Ordinal));
        Assert.Contains("verify_native_state_path \"$sidecar_config_root\" 'managed WSL config root'", script, StringComparison.Ordinal);
        Assert.Contains("verify_native_state_path \"$sidecar_data_root\" 'managed WSL data root'", script, StringComparison.Ordinal);
        Assert.Contains("verify_native_state_path \"$sidecar_cache_root\" 'managed WSL cache root'", script, StringComparison.Ordinal);
        Assert.Contains("verify_native_state_path \"$sidecar_state_root\" 'managed WSL state child root'", script, StringComparison.Ordinal);
        Assert.Contains("verify_native_state_path \"$sidecar_locks_root\" 'managed WSL locks root'", script, StringComparison.Ordinal);
        Assert.Contains("Managed WSL runner refuses to place mutable state under /mnt or DrvFs.", script, StringComparison.Ordinal);
        Assert.Contains("Managed WSL runner refuses to place mutable state on DrvFs/9p filesystems.", script, StringComparison.Ordinal);
        Assert.DoesNotContain("wslpath", script, StringComparison.Ordinal);
        Assert.Contains("kill \"$stdout_reader\"", script, StringComparison.Ordinal);
        Assert.Contains("wait \"$stdout_reader\"", script, StringComparison.Ordinal);
        Assert.Contains("( set +e; while IFS= read -r _", script, StringComparison.Ordinal);
        Assert.DoesNotContain("done; cleanup_resources; kill -TERM $$", script, StringComparison.Ordinal);
        Assert.Contains("done; kill -TERM $$", script, StringComparison.Ordinal);
        Assert.Contains(") <&3 & liveness_reader=$!", script, StringComparison.Ordinal);
        Assert.Contains("kill -TERM $$", script, StringComparison.Ordinal);
        Assert.DoesNotContain("wsl --terminate", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("wsl --shutdown", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("pkill", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("pkill opencode", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(credentials.Password, script, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Authorization.ToString(), script, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ManagedWslRunnerShellAppliesIsolatedSidecarEnvironmentRoot()
    {
        if (!CanRunLinuxShellProcessGroupTests())
        {
            return;
        }

        var root = CreateTemporaryDirectory();
        Process? runner = null;
        int? sidecarPid = null;
        const string launchId = "oca-envroot";
        try
        {
            var sidecarPidPath = Path.Combine(root, "sidecar.pid");
            var sidecarEnvPath = Path.Combine(root, "sidecar.env");
            var scope = CreateManagedWslStateScope("source-dev");
            var sidecarEnvironmentRoot = GetExpectedManagedWslStateRoot(root, scope);
            var sidecar = Path.Combine(root, "fake-opencode.sh");
            await WriteExecutableShellScriptAsync(sidecar,
                "#!/bin/sh\n" +
                "{\n" +
                "printf 'HOME=%s\\n' \"${HOME-__unset__}\"\n" +
                "printf 'XDG_CONFIG_HOME=%s\\n' \"${XDG_CONFIG_HOME-__unset__}\"\n" +
                "printf 'XDG_DATA_HOME=%s\\n' \"${XDG_DATA_HOME-__unset__}\"\n" +
                "printf 'XDG_CACHE_HOME=%s\\n' \"${XDG_CACHE_HOME-__unset__}\"\n" +
                "printf 'XDG_STATE_HOME=%s\\n' \"${XDG_STATE_HOME-__unset__}\"\n" +
                "printf 'OPENCODE_CONFIG_DIR=%s\\n' \"${OPENCODE_CONFIG_DIR-__unset__}\"\n" +
                "printf 'OPENCODE_DB=%s\\n' \"${OPENCODE_DB-__unset__}\"\n" +
                "printf 'OPENCODE_PLUGIN_META_FILE=%s\\n' \"${OPENCODE_PLUGIN_META_FILE-__unset__}\"\n" +
                "printf 'OPENCODE_AVALONIA_ENVIRONMENT_ROOT=%s\\n' \"${OPENCODE_AVALONIA_ENVIRONMENT_ROOT-__unset__}\"\n" +
                "printf '" + OpenCodeManagedWslRunnerSupervisor.StateEnvironmentLabelEnvironmentVariable + "=%s\\n' \"${" + OpenCodeManagedWslRunnerSupervisor.StateEnvironmentLabelEnvironmentVariable + "-__unset__}\"\n" +
                "printf 'OPENCODE_CONFIG=%s\\n' \"${OPENCODE_CONFIG-__unset__}\"\n" +
                "printf 'OPENCODE_CONFIG_CONTENT=%s\\n' \"${OPENCODE_CONFIG_CONTENT-__unset__}\"\n" +
                "} > \"$OCA_FAKE_ENV_FILE\"\n" +
                "printf '%s\\n' \"$$\" > \"$OCA_FAKE_PID_FILE\"\n" +
                "printf '%s\\n' 'opencode server listening on http://127.0.0.1:18080/'\n" +
                "trap 'exit 0' TERM\n" +
                "while :; do sleep 1; done\n");

            runner = StartGeneratedRunner(root, sidecar, sidecarPidPath, launchId, managedWslStateScope: scope, sidecarEnvPath: sidecarEnvPath);
            sidecarPid = await WaitForPidFileAsync(sidecarPidPath, TimeSpan.FromSeconds(5), runner);
            await WaitUntilAsync(() => File.Exists(sidecarEnvPath), TimeSpan.FromSeconds(5));

            var sidecarEnv = File.ReadAllLines(sidecarEnvPath)
                .Select(static line => line.Split('=', 2))
                .ToDictionary(static parts => parts[0], static parts => parts.Length == 2 ? parts[1] : string.Empty, StringComparer.Ordinal);
            Assert.Equal(root, sidecarEnv["HOME"]);
            Assert.DoesNotContain(sidecarEnvironmentRoot, sidecarEnv["XDG_CONFIG_HOME"], StringComparison.Ordinal);
            Assert.DoesNotContain(sidecarEnvironmentRoot, sidecarEnv["XDG_DATA_HOME"], StringComparison.Ordinal);
            Assert.DoesNotContain(sidecarEnvironmentRoot, sidecarEnv["XDG_CACHE_HOME"], StringComparison.Ordinal);
            Assert.DoesNotContain(sidecarEnvironmentRoot, sidecarEnv["XDG_STATE_HOME"], StringComparison.Ordinal);
            Assert.Equal("__unset__", sidecarEnv["OPENCODE_CONFIG_DIR"]);
            Assert.Equal("__unset__", sidecarEnv["OPENCODE_DB"]);
            Assert.Equal("__unset__", sidecarEnv["OPENCODE_PLUGIN_META_FILE"]);
            Assert.Equal(sidecarEnvironmentRoot, sidecarEnv["OPENCODE_AVALONIA_ENVIRONMENT_ROOT"]);
            Assert.Equal("__unset__", sidecarEnv[OpenCodeManagedWslRunnerSupervisor.StateEnvironmentLabelEnvironmentVariable]);
            Assert.Equal("__unset__", sidecarEnv["OPENCODE_CONFIG"]);
            Assert.Equal("__unset__", sidecarEnv["OPENCODE_CONFIG_CONTENT"]);
            Assert.True(Directory.Exists(Path.Combine(sidecarEnvironmentRoot, "config")));
            Assert.True(Directory.Exists(Path.Combine(sidecarEnvironmentRoot, "data")));
            Assert.True(Directory.Exists(Path.Combine(sidecarEnvironmentRoot, "cache")));
            Assert.True(Directory.Exists(Path.Combine(sidecarEnvironmentRoot, "state")));
            Assert.True(Directory.Exists(Path.Combine(sidecarEnvironmentRoot, "locks")));
        }
        finally
        {
            await DisposeGeneratedRunnerBestEffortAsync(runner, runner?.Id);
            if (sidecarPid is { } trackedSidecarPid)
            {
                KillLinuxProcessGroup(trackedSidecarPid, SigTerm);
                await WaitUntilBestEffortAsync(() => !HasLiveProcessInGroup(trackedSidecarPid), TimeSpan.FromSeconds(2));
                KillLinuxProcessGroup(trackedSidecarPid, SigKill);
            }

            DeleteDirectoryBestEffort(root);
        }
    }

    [Fact]
    public async Task ManagedWslRunnerRelaysReadinessWithoutPersistingOrForwardingChildOutput()
    {
        if (!CanRunLinuxShellProcessGroupTests())
        {
            return;
        }

        const string secret = "MANAGED_WSL_CHILD_OUTPUT_SECRET";
        const string launchId = "oca-output-relay";
        var root = CreateTemporaryDirectory();
        Process? runner = null;
        int? sidecarPid = null;
        try
        {
            var sidecarPidPath = Path.Combine(root, "sidecar.pid");
            var sidecar = Path.Combine(root, "fake-opencode.sh");
            await WriteExecutableShellScriptAsync(sidecar,
                "#!/bin/sh\n" +
                "printf '%s\\n' \"$$\" > \"$OCA_FAKE_PID_FILE\"\n" +
                "printf '%s\\n' 'opencode server listening on http://127.0.0.1:18080/'\n" +
                $"printf '%s\\n' '{secret}'\n" +
                "trap 'exit 0' TERM\n" +
                "while :; do sleep 1; done\n");

            runner = StartGeneratedRunner(root, sidecar, sidecarPidPath, launchId);
            sidecarPid = await WaitForPidFileAsync(sidecarPidPath, TimeSpan.FromSeconds(5), runner);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var lines = new[]
            {
                await runner.StandardOutput.ReadLineAsync(timeout.Token),
                await runner.StandardOutput.ReadLineAsync(timeout.Token),
                await runner.StandardOutput.ReadLineAsync(timeout.Token),
            };

            Assert.Contains(lines, line => line?.StartsWith(OpenCodeManagedWslRunnerSupervisor.ReadyMarker, StringComparison.Ordinal) == true);
            Assert.Equal(2, lines.Count(line => string.Equals(
                line,
                OpenCodeManagedWslRunnerSupervisor.ChildOutputPrefix + " [sidecar output content omitted]",
                StringComparison.Ordinal)));
            Assert.DoesNotContain(lines, line => line?.Contains(secret, StringComparison.Ordinal) == true);
            Assert.DoesNotContain(Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories), path =>
                path.EndsWith(".stdout", StringComparison.Ordinal) || path.EndsWith(".stderr", StringComparison.Ordinal));
        }
        finally
        {
            await DisposeGeneratedRunnerBestEffortAsync(runner, runner?.Id);
            if (sidecarPid is { } trackedSidecarPid)
            {
                KillLinuxProcessGroup(trackedSidecarPid, SigTerm);
                await WaitUntilBestEffortAsync(() => !HasLiveProcessInGroup(trackedSidecarPid), TimeSpan.FromSeconds(2));
                KillLinuxProcessGroup(trackedSidecarPid, SigKill);
            }

            DeleteDirectoryBestEffort(root);
        }
    }

    [Fact]
    public async Task ManagedWslRunnerShellIgnoresLegacyWindowsEnvironmentRootAndUsesNativeStateRoot()
    {
        if (!CanRunLinuxShellProcessGroupTests())
        {
            return;
        }

        var root = CreateTemporaryDirectory();
        Process? runner = null;
        int? sidecarPid = null;
        const string launchId = "oca-envroot-wslpath";
        try
        {
            var sidecarPidPath = Path.Combine(root, "sidecar.pid");
            var sidecarEnvPath = Path.Combine(root, "sidecar.env");
            var windowsRoot = "C:\\Users\\operator\\AppData\\Local\\OpenCode Avalonia\\source-dev\\runtime-storage\\sidecar-state";
            var scope = CreateManagedWslStateScope("source-dev");
            var sidecarEnvironmentRoot = GetExpectedManagedWslStateRoot(root, scope);
            var sidecar = Path.Combine(root, "fake-opencode.sh");
            await WriteExecutableShellScriptAsync(sidecar,
                "#!/bin/sh\n" +
                "{\n" +
                "printf 'HOME=%s\\n' \"${HOME-__unset__}\"\n" +
                "printf 'XDG_CONFIG_HOME=%s\\n' \"${XDG_CONFIG_HOME-__unset__}\"\n" +
                "printf 'XDG_DATA_HOME=%s\\n' \"${XDG_DATA_HOME-__unset__}\"\n" +
                "printf 'XDG_CACHE_HOME=%s\\n' \"${XDG_CACHE_HOME-__unset__}\"\n" +
                "printf 'XDG_STATE_HOME=%s\\n' \"${XDG_STATE_HOME-__unset__}\"\n" +
                "printf 'OPENCODE_CONFIG_DIR=%s\\n' \"${OPENCODE_CONFIG_DIR-__unset__}\"\n" +
                "printf 'OPENCODE_DB=%s\\n' \"${OPENCODE_DB-__unset__}\"\n" +
                "printf 'OPENCODE_PLUGIN_META_FILE=%s\\n' \"${OPENCODE_PLUGIN_META_FILE-__unset__}\"\n" +
                "printf 'OPENCODE_AVALONIA_ENVIRONMENT_ROOT=%s\\n' \"${OPENCODE_AVALONIA_ENVIRONMENT_ROOT-__unset__}\"\n" +
                "printf '" + OpenCodeManagedWslRunnerSupervisor.StateEnvironmentLabelEnvironmentVariable + "=%s\\n' \"${" + OpenCodeManagedWslRunnerSupervisor.StateEnvironmentLabelEnvironmentVariable + "-__unset__}\"\n" +
                "printf 'PWD_PHYSICAL=%s\\n' \"$(pwd -P)\"\n" +
                "printf '" + OpenCodeManagedWslRunnerSupervisor.SidecarEnvironmentRootEnvironmentVariable + "=%s\\n' \"${" + OpenCodeManagedWslRunnerSupervisor.SidecarEnvironmentRootEnvironmentVariable + "-__unset__}\"\n" +
                "} > \"$OCA_FAKE_ENV_FILE\"\n" +
                "printf '%s\\n' \"$$\" > \"$OCA_FAKE_PID_FILE\"\n" +
                "printf '%s\\n' 'opencode server listening on http://127.0.0.1:18080/'\n" +
                "trap 'exit 0' TERM\n" +
                "while :; do sleep 1; done\n");

            runner = StartGeneratedRunner(
                root,
                sidecar,
                sidecarPidPath,
                launchId,
                managedWslStateScope: scope,
                sidecarEnvPath: sidecarEnvPath,
                additionalEnvironment: new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    [OpenCodeManagedWslRunnerSupervisor.SidecarEnvironmentRootEnvironmentVariable] = windowsRoot,
                });
            sidecarPid = await WaitForPidFileAsync(sidecarPidPath, TimeSpan.FromSeconds(5));
            await WaitUntilAsync(() => File.Exists(sidecarEnvPath), TimeSpan.FromSeconds(5));

            var sidecarEnv = File.ReadAllLines(sidecarEnvPath)
                .Select(static line => line.Split('=', 2))
                .ToDictionary(static parts => parts[0], static parts => parts.Length == 2 ? parts[1] : string.Empty, StringComparer.Ordinal);
            Assert.Equal(root, sidecarEnv["HOME"]);
            Assert.DoesNotContain(sidecarEnvironmentRoot, sidecarEnv["XDG_CONFIG_HOME"], StringComparison.Ordinal);
            Assert.DoesNotContain(sidecarEnvironmentRoot, sidecarEnv["XDG_DATA_HOME"], StringComparison.Ordinal);
            Assert.DoesNotContain(sidecarEnvironmentRoot, sidecarEnv["XDG_CACHE_HOME"], StringComparison.Ordinal);
            Assert.DoesNotContain(sidecarEnvironmentRoot, sidecarEnv["XDG_STATE_HOME"], StringComparison.Ordinal);
            Assert.Equal("__unset__", sidecarEnv["OPENCODE_CONFIG_DIR"]);
            Assert.Equal("__unset__", sidecarEnv["OPENCODE_DB"]);
            Assert.Equal("__unset__", sidecarEnv["OPENCODE_PLUGIN_META_FILE"]);
            Assert.Equal(sidecarEnvironmentRoot, sidecarEnv["OPENCODE_AVALONIA_ENVIRONMENT_ROOT"]);
            Assert.Equal("__unset__", sidecarEnv[OpenCodeManagedWslRunnerSupervisor.StateEnvironmentLabelEnvironmentVariable]);
            Assert.Equal(root, sidecarEnv["PWD_PHYSICAL"]);
            Assert.Equal("__unset__", sidecarEnv[OpenCodeManagedWslRunnerSupervisor.SidecarEnvironmentRootEnvironmentVariable]);
            Assert.DoesNotContain("/mnt/c", sidecarEnv["OPENCODE_DB"], StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(windowsRoot, sidecarEnv["OPENCODE_DB"], StringComparison.Ordinal);
            Assert.True(Directory.Exists(Path.Combine(sidecarEnvironmentRoot, "config")));
            Assert.True(Directory.Exists(Path.Combine(sidecarEnvironmentRoot, "data")));
            Assert.True(Directory.Exists(Path.Combine(sidecarEnvironmentRoot, "cache")));
            Assert.True(Directory.Exists(Path.Combine(sidecarEnvironmentRoot, "state")));
            Assert.True(Directory.Exists(Path.Combine(sidecarEnvironmentRoot, "locks")));
        }
        finally
        {
            await DisposeGeneratedRunnerBestEffortAsync(runner, runner?.Id);
            if (sidecarPid is { } trackedSidecarPid)
            {
                KillLinuxProcessGroup(trackedSidecarPid, SigTerm);
                await WaitUntilBestEffortAsync(() => !HasLiveProcessInGroup(trackedSidecarPid), TimeSpan.FromSeconds(2));
                KillLinuxProcessGroup(trackedSidecarPid, SigKill);
            }

            DeleteDirectoryBestEffort(root);
        }
    }

    [Fact]
    public async Task ManagedWslRunnerShellFailsClosedWhenStateScopeIsMissing()
    {
        if (!CanRunLinuxShellProcessGroupTests())
        {
            return;
        }

        var root = CreateTemporaryDirectory();
        const string launchId = "oca-state-scope-missing";
        try
        {
            var sidecarPidPath = Path.Combine(root, "sidecar.pid");
            var sidecar = Path.Combine(root, "fake-opencode.sh");
            await WriteExecutableShellScriptAsync(sidecar,
                "#!/bin/sh\n" +
                "printf '%s\\n' \"$$\" > \"$OCA_FAKE_PID_FILE\"\n" +
                "while :; do sleep 1; done\n");

            var result = await BoundedTestProcess.RunAsync(
                CreateGeneratedRunnerStartInfo(
                    root,
                    sidecar,
                    sidecarPidPath,
                    launchId,
                    includeManagedWslStateScope: false),
                TimeSpan.FromSeconds(5),
                "generated managed WSL runner missing-state-scope failure");

            Assert.NotEqual(0, result.ExitCode);
            var stderr = result.StandardError;
            Assert.Contains("Managed WSL runner state environment label is invalid.", stderr, StringComparison.Ordinal);
            Assert.False(File.Exists(sidecarPidPath));
        }
        finally
        {
            DeleteDirectoryBestEffort(root);
        }
    }

    [Fact]
    public async Task ManagedWslRunnerShellFailsClosedWhenNativeStateBasisIsDrvFsMount()
    {
        if (!CanRunLinuxShellProcessGroupTests())
        {
            return;
        }

        var root = CreateTemporaryDirectory();
        const string launchId = "oca-state-home-mnt";
        try
        {
            var sidecarPidPath = Path.Combine(root, "sidecar.pid");
            var sidecar = Path.Combine(root, "fake-opencode.sh");
            await WriteExecutableShellScriptAsync(sidecar,
                "#!/bin/sh\n" +
                "printf '%s\\n' \"$$\" > \"$OCA_FAKE_PID_FILE\"\n" +
                "while :; do sleep 1; done\n");

            var result = await BoundedTestProcess.RunAsync(
                CreateGeneratedRunnerStartInfo(
                    root,
                    sidecar,
                    sidecarPidPath,
                    launchId,
                    homeRoot: "/mnt/c/Users/operator"),
                TimeSpan.FromSeconds(5),
                "generated managed WSL runner DrvFs-state failure");

            Assert.NotEqual(0, result.ExitCode);
            var stderr = result.StandardError;
            Assert.Contains("refuses to place mutable state under /mnt or DrvFs", stderr, StringComparison.Ordinal);
            Assert.False(File.Exists(sidecarPidPath));
        }
        finally
        {
            DeleteDirectoryBestEffort(root);
        }
    }

    [Fact]
    public async Task ManagedWslRunnerShellFailsClosedWhenExistingStateAncestorResolvesUnderMnt()
    {
        if (!CanRunLinuxShellProcessGroupTests() || !Directory.Exists("/mnt"))
        {
            return;
        }

        var root = CreateTemporaryDirectory();
        const string launchId = "oca-state-ancestor-mnt";
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(root, ".local"), "/mnt");
            var sidecarPidPath = Path.Combine(root, "sidecar.pid");
            var sidecar = Path.Combine(root, "fake-opencode.sh");
            await WriteExecutableShellScriptAsync(sidecar,
                "#!/bin/sh\n" +
                "printf '%s\\n' \"$$\" > \"$OCA_FAKE_PID_FILE\"\n" +
                "while :; do sleep 1; done\n");

            var result = await BoundedTestProcess.RunAsync(
                CreateGeneratedRunnerStartInfo(
                    root,
                    sidecar,
                    sidecarPidPath,
                    launchId),
                TimeSpan.FromSeconds(5),
                "generated managed WSL runner linked-state-ancestor failure");

            Assert.NotEqual(0, result.ExitCode);
            var stderr = result.StandardError;
            Assert.Contains("refuses to place mutable state under /mnt or DrvFs", stderr, StringComparison.Ordinal);
            Assert.False(File.Exists(sidecarPidPath));
        }
        finally
        {
            DeleteDirectoryBestEffort(root);
        }
    }

    [Fact]
    public async Task ManagedWslRunnerShellFailsClosedWhenExportedChildRootResolvesUnderMnt()
    {
        if (!CanRunLinuxShellProcessGroupTests() || !Directory.Exists("/mnt"))
        {
            return;
        }

        var root = CreateTemporaryDirectory();
        const string launchId = "oca-state-child-mnt";
        try
        {
            var scope = CreateManagedWslStateScope("source-dev");
            var sidecarEnvironmentRoot = GetExpectedManagedWslStateRoot(root, scope);
            Directory.CreateDirectory(sidecarEnvironmentRoot);
            var mntTarget = Directory.Exists("/mnt/c") ? "/mnt/c" : "/mnt";
            Directory.CreateSymbolicLink(Path.Combine(sidecarEnvironmentRoot, "config"), mntTarget);
            var sidecarPidPath = Path.Combine(root, "sidecar.pid");
            var sidecar = Path.Combine(root, "fake-opencode.sh");
            await WriteExecutableShellScriptAsync(sidecar,
                "#!/bin/sh\n" +
                "printf '%s\\n' \"$$\" > \"$OCA_FAKE_PID_FILE\"\n" +
                "while :; do sleep 1; done\n");

            var result = await BoundedTestProcess.RunAsync(
                CreateGeneratedRunnerStartInfo(
                    root,
                    sidecar,
                    sidecarPidPath,
                    launchId,
                    managedWslStateScope: scope),
                TimeSpan.FromSeconds(5),
                "generated managed WSL runner linked-child-root failure");

            Assert.NotEqual(0, result.ExitCode);
            var stderr = result.StandardError;
            Assert.Contains("refuses to place mutable state under /mnt or DrvFs", stderr, StringComparison.Ordinal);
            Assert.Contains("managed WSL config root", stderr, StringComparison.Ordinal);
            Assert.False(File.Exists(sidecarPidPath));
        }
        finally
        {
            DeleteDirectoryBestEffort(root);
        }
    }

    [Fact]
    public async Task ManagedWslRunnerShellLivenessCleanupStopsFakeSidecarGroupAndPreservesUnrelatedGroup()
    {
        if (!CanRunLinuxShellProcessGroupTests())
        {
            return;
        }

        var root = CreateTemporaryDirectory();
        Process? runner = null;
        Process? unrelated = null;
        int? runnerProcessGroupId = null;
        int? sidecarPid = null;
        int? unrelatedPid = null;
        const string launchId = "oca-livenesscleanup";
        try
        {
            var sidecarPidPath = Path.Combine(root, "sidecar.pid");
            var unrelatedPidPath = Path.Combine(root, "unrelated.pid");
            var sidecar = Path.Combine(root, "fake-opencode.sh");
            var unrelatedScript = Path.Combine(root, "unrelated.sh");
            await WriteExecutableShellScriptAsync(sidecar,
                "#!/bin/sh\n" +
                "printf '%s\\n' \"$$\" > \"$OCA_FAKE_PID_FILE\"\n" +
                "printf '%s\\n' 'opencode server listening on http://127.0.0.1:18080/'\n" +
                "trap 'exit 0' TERM\n" +
                "while :; do sleep 1; done\n");
            await WriteExecutableShellScriptAsync(unrelatedScript,
                "#!/bin/sh\n" +
                "printf '%s\\n' \"$$\" > \"$OCA_FAKE_PID_FILE\"\n" +
                "trap 'exit 0' TERM\n" +
                "while :; do sleep 1; done\n");

            unrelated = StartSetsidShellScript(unrelatedScript, unrelatedPidPath);
            unrelatedPid = await WaitForPidFileAsync(unrelatedPidPath, TimeSpan.FromSeconds(5));
            Assert.True(HasLiveProcessInGroup(unrelatedPid.Value));

            runner = StartGeneratedRunner(root, sidecar, sidecarPidPath, launchId);
            runnerProcessGroupId = runner.Id;
            sidecarPid = await WaitForPidFileAsync(sidecarPidPath, TimeSpan.FromSeconds(5));
            Assert.True(HasLiveProcessInGroup(runnerProcessGroupId.Value));
            Assert.True(HasLiveProcessInGroup(sidecarPid.Value));

            runner.StandardInput.Close();

            await runner.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(20));
            await WaitUntilAsync(() => !HasLiveProcessInGroup(sidecarPid.Value), TimeSpan.FromSeconds(5));
            await WaitUntilAsync(() => !HasLiveProcessInGroup(runnerProcessGroupId.Value), TimeSpan.FromSeconds(5));
            Assert.True(HasLiveProcessInGroup(unrelatedPid.Value));
            var runtimeRoot = Path.Combine(root, "opencodeavalonia", "managed-wsl-runner");
            Assert.False(HasLiveProcessCommandLineContaining(runtimeRoot));
            var metadataPath = Path.Combine(runtimeRoot, launchId + ".metadata");
            Assert.False(File.Exists(metadataPath), File.Exists(metadataPath) ? await File.ReadAllTextAsync(metadataPath) : string.Empty);
        }
        finally
        {
            await DisposeGeneratedRunnerBestEffortAsync(runner, runnerProcessGroupId);

            if (sidecarPid is { } trackedSidecarPid)
            {
                KillLinuxProcessGroup(trackedSidecarPid, SigTerm);
                await WaitUntilBestEffortAsync(() => !HasLiveProcessInGroup(trackedSidecarPid), TimeSpan.FromSeconds(2));
                KillLinuxProcessGroup(trackedSidecarPid, SigKill);
            }

            if (unrelatedPid is { } trackedUnrelatedPid)
            {
                KillLinuxProcessGroup(trackedUnrelatedPid, SigTerm);
                await WaitUntilBestEffortAsync(() => !HasLiveProcessInGroup(trackedUnrelatedPid), TimeSpan.FromSeconds(2));
                KillLinuxProcessGroup(trackedUnrelatedPid, SigKill);
            }

            await DisposeProcessBestEffortAsync(unrelated);
            DeleteDirectoryBestEffort(root);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeWslLifecycle")]
    public async Task LiveManagedWslRunnerLivenessCleanupStopsLaunchScopedFakeSidecarWhenExplicitlyEnabled()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_LIVE_WSL_RUNNER_TESTS"), "1", StringComparison.Ordinal))
        {
            return;
        }

        if (!OperatingSystem.IsWindows())
        {
            throw new InvalidOperationException("Live managed WSL runner lifecycle tests require a Windows host process with wsl.exe.");
        }

        var distro = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_LIVE_WSL_DISTRO");
        if (string.IsNullOrWhiteSpace(distro))
        {
            throw new InvalidOperationException("Set OPENCODE_AVALONIA_LIVE_WSL_DISTRO to an explicit Ubuntu WSL distro before enabling live runner tests.");
        }

        var wslExecutablePath = OpenCodeRuntimeSidecarResolver.ResolveWslExecutablePath();
        var liveRoot = await CreateLiveWslFakeSidecarAsync(wslExecutablePath, distro).ConfigureAwait(false);
        IOpenCodeManagedSidecarProcessHandle? runner = null;
        try
        {
            var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");
            var launch = OpenCodeServerProcess.CreateManagedWslRunnerLaunch(
                distro,
                liveRoot.SidecarPath,
                "live managed WSL fake sidecar lifecycle test",
                "127.0.0.1",
                18080,
                pureMode: false,
                credentials,
                streamDiagnosticsEnabled: false,
                wslExecutablePath,
                CreateManagedWslStateScope());

            runner = OpenCodeManagedSidecarProcessLauncher.Start(launch.StartInfo, launch.Description);
            var ready = await WaitForRunnerReadyLineAsync(runner.StandardOutput, TimeSpan.FromSeconds(20)).ConfigureAwait(false);
            Assert.True(OpenCodeManagedWslRunnerSupervisor.TryParseReadiness(ready, out var endpoint));
            Assert.Equal(new Uri("http://127.0.0.1:18080/"), endpoint);

            await runner.DisposeAsync().ConfigureAwait(false);
            runner = null;
            await AssertLiveWslSidecarGroupStoppedAsync(wslExecutablePath, distro, liveRoot.PidPath).ConfigureAwait(false);
        }
        finally
        {
            if (runner is not null)
            {
                await DisposeManagedSidecarHandleBestEffortAsync(runner).ConfigureAwait(false);
            }

            await DeleteLiveWslDirectoryBestEffortAsync(wslExecutablePath, distro, liveRoot.RootPath).ConfigureAwait(false);
        }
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
                "/home/test/.cache/opencodeavalonia/sidecars/current/opencode",
                "managed WSL test sidecar",
                "127.0.0.1",
                18080,
                pureMode: false,
                credentials,
                streamDiagnosticsEnabled: false,
                wslExecutablePath: "wsl.exe",
                managedWslStateScope: CreateManagedWslStateScope());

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
    public void StartupReadinessParsingIsRunnerMarkerAuthoritativeForManagedWsl()
    {
        var readyLine = OpenCodeManagedWslRunnerSupervisor.ReadyMarker + " {\"endpoint\":\"http://127.0.0.1:18080/\"}";
        var rawReadyLine = "opencode server listening on http://127.0.0.1:18080/";
        var spoofedChildLine = OpenCodeManagedWslRunnerSupervisor.ChildOutputPrefix + " " + readyLine;

        Assert.True(OpenCodeServerProcess.TryReadEndpointFromStartupLine(readyLine, managedWslRunnerLaunch: true, out var runnerEndpoint));
        Assert.Equal(new Uri("http://127.0.0.1:18080/"), runnerEndpoint);
        Assert.False(OpenCodeServerProcess.TryReadEndpointFromStartupLine(rawReadyLine, managedWslRunnerLaunch: true, out _));
        Assert.False(OpenCodeServerProcess.TryReadEndpointFromStartupLine(spoofedChildLine, managedWslRunnerLaunch: true, out _));
        Assert.True(OpenCodeServerProcess.TryReadEndpointFromStartupLine(rawReadyLine, managedWslRunnerLaunch: false, out var rawEndpoint));
        Assert.Equal(new Uri("http://127.0.0.1:18080/"), rawEndpoint);
        Assert.False(OpenCodeServerProcess.TryReadEndpointFromStartupLine(readyLine, managedWslRunnerLaunch: false, out _));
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
    public async Task StartupHealthServerDisposalCancelsHeldHeaderReadAndDrainsHandler()
    {
        var server = await StartupHealthServer.StartAsync(HttpStatusCode.OK, expectedAuthorization: null);
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, server.Endpoint.Port);
        var stream = client.GetStream();
        await stream.WriteAsync(Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\nAuthorization: Basic held"));
        await stream.FlushAsync();
        await server.WaitForHandlerAsync().WaitAsync(TimeSpan.FromSeconds(2));

        await server.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(6));

        Assert.Equal(0, server.ActiveHandlerCount);
        try
        {
            var read = await stream.ReadAsync(new byte[1]).AsTask().WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal(0, read);
        }
        catch (IOException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    [Fact]
    public async Task StartAsyncReadsEndpointAndDisposeStopsFakeSidecarProcess()
    {
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");
        await using var server = await StartupHealthServer.StartAsync(HttpStatusCode.OK, credentials.Authorization.ToString());
        var launch = CreateFakeServerLaunch(CreateFakeServerStartInfo(server.Endpoint), credentials, server.Endpoint.Port);

        var process = await OpenCodeServerProcess.StartAsync(launch, CancellationToken.None);

        Assert.True(process.IsRunning);
        Assert.Equal(credentials.Authorization.ToString(), Assert.Single(server.AuthorizationHeaders));

        await process.DisposeAsync();

        Assert.False(process.IsRunning);
    }

    [Fact]
    public async Task StartAsyncRejectsUnauthorizedStartupHealthAndDisposesPartialProcess()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");
        var encodedAuthorization = LowercasePercentHex(Uri.EscapeDataString(credentials.Authorization.ToString()));
        var formAuthorization = "Basic+" + LowercasePercentHex(Uri.EscapeDataString(credentials.Authorization.Parameter!));
        await using var server = await StartupHealthServer.StartAsync(
            HttpStatusCode.Unauthorized,
            expectedAuthorization: credentials.Authorization.ToString(),
            body: $"Unauthorized {credentials.Password} {credentials.Authorization} {credentials.Authorization.Parameter} {encodedAuthorization} {formAuthorization}");
        var root = CreateTemporaryDirectory();
        try
        {
            var pidPath = Path.Combine(root, "fake-server.pid");
            var launch = CreateFakeServerLaunch(CreateFakeServerStartInfo(server.Endpoint, pidPath), credentials, server.Endpoint.Port);

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => OpenCodeServerProcess.StartAsync(launch, CancellationToken.None));

            Assert.Contains("startup health probe failed with status 401", exception.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(credentials.Password, exception.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(credentials.Authorization.ToString(), exception.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(credentials.Authorization.Parameter!, exception.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(encodedAuthorization, exception.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(formAuthorization, exception.Message, StringComparison.Ordinal);
            Assert.Equal(credentials.Authorization.ToString(), Assert.Single(server.AuthorizationHeaders));
            var pid = await WaitForPidFileAsync(pidPath, TimeSpan.FromSeconds(3));
            await WaitUntilAsync(() => !HasLiveProcess(pid), TimeSpan.FromSeconds(3));
        }
        finally
        {
            DeleteDirectoryBestEffort(root);
        }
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
        Assert.Contains("[sidecar output content omitted]", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(credentials.Password, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StartAsyncBoundsAndOmitsOversizedSensitiveProcessOutput()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        const string sentinel = "PROMPT_TOOL_PROVIDER_SECRET_SENTINEL";
        var startInfo = CreateCommonStartInfo("/usr/bin/python3");
        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add($"import sys; sys.stderr.write('{sentinel}' + ('x' * 1000000)); sys.exit(9)");
        var credentials = OpenCodeSidecarConnectionCredentials.CreateForTesting("opencodeavalonia", "test-password");
        var launch = CreateFakeServerLaunch(startInfo, credentials, expectedPort: 18080);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => OpenCodeServerProcess.StartAsync(launch, CancellationToken.None));

        Assert.DoesNotContain(sentinel, exception.Message, StringComparison.Ordinal);
        Assert.Contains("[sidecar output content omitted]", exception.Message, StringComparison.Ordinal);
        Assert.True(exception.Message.Length < 4096);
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

    private static OpenCodeManagedWslStateScope CreateManagedWslStateScope(
        string environmentLabel = "source-dev")
    {
        return new OpenCodeManagedWslStateScope(environmentLabel);
    }

    private static string GetExpectedManagedWslStateRoot(string homeRoot, OpenCodeManagedWslStateScope scope)
    {
        return Path.Combine(
            homeRoot,
            ".local",
            "state",
            "opencodeavalonia",
            scope.EnvironmentLabel,
            "sidecar-state");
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

    private static ProcessStartInfo CreateFakeServerStartInfo(Uri reportedEndpoint, string? pidPath = null)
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
        var pidCommand = string.IsNullOrWhiteSpace(pidPath)
            ? string.Empty
            : $"printf '%s\\n' $$ > '{pidPath}'; ";
        shellStartInfo.ArgumentList.Add($"{pidCommand}printf '%s\n' 'opencode server listening on {reportedEndpoint}'; sleep 30");
        return shellStartInfo;
    }

    private static string LowercasePercentHex(string value)
    {
        var builder = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == '%' && i + 2 < value.Length)
            {
                builder.Append('%');
                builder.Append(char.ToLowerInvariant(value[i + 1]));
                builder.Append(char.ToLowerInvariant(value[i + 2]));
                i += 2;
                continue;
            }

            builder.Append(value[i]);
        }

        return builder.ToString();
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

    private const int SigTerm = 15;

    private const int SigKill = 9;

    private static bool CanRunLinuxShellProcessGroupTests()
    {
        return OperatingSystem.IsLinux()
            && Directory.Exists("/proc")
            && File.Exists("/bin/sh")
            && File.Exists("/bin/sleep")
            && ResolveUtilityPath("realpath") is not null
            && ResolveUtilityPath("stat") is not null
            && ResolveSetsidPath() is not null;
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "oca-runner-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static async Task WriteExecutableShellScriptAsync(string path, string content)
    {
        if (!OperatingSystem.IsLinux())
        {
            throw new PlatformNotSupportedException("Linux shell tests require Unix file modes.");
        }

        await File.WriteAllTextAsync(path, content);
        File.SetUnixFileMode(path,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
            UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
            UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
    }

    private static async Task<LiveWslFakeSidecarRoot> CreateLiveWslFakeSidecarAsync(string wslExecutablePath, string distro)
    {
        const string command =
            "set -eu; " +
            "root=$(mktemp -d \"${XDG_RUNTIME_DIR:-/tmp}/oca-live-runner.XXXXXX\"); " +
            "sidecar=\"$root/fake-opencode\"; pid=\"$root/sidecar.pid\"; " +
            "cat > \"$sidecar\" <<'OCAEOF'\n" +
            "#!/bin/sh\n" +
            "printf '%s\\n' \"$$\" > \"__OCA_PID_PATH__\"\n" +
            "printf '%s\\n' 'opencode server listening on http://127.0.0.1:18080/'\n" +
            "trap 'exit 0' TERM\n" +
            "while :; do sleep 1; done\n" +
            "OCAEOF\n" +
            "sed -i \"s#__OCA_PID_PATH__#$pid#g\" \"$sidecar\"; " +
            "chmod 700 \"$sidecar\"; " +
            "printf '%s\\n%s\\n%s\\n' \"$root\" \"$sidecar\" \"$pid\"";
        var result = await RunWslShellCommandAsync(wslExecutablePath, distro, command, TimeSpan.FromSeconds(20)).ConfigureAwait(false);
        var lines = result.StandardOutput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        Assert.True(lines.Length >= 3, result.StandardOutput + result.StandardError);
        return new LiveWslFakeSidecarRoot(lines[0], lines[1], lines[2]);
    }

    private static async Task<string> WaitForRunnerReadyLineAsync(StreamReader standardOutput, TimeSpan timeout)
    {
        using var cancellation = new CancellationTokenSource(timeout);
        while (!cancellation.IsCancellationRequested)
        {
            var lineTask = standardOutput.ReadLineAsync(cancellation.Token).AsTask();
            string? line;
            try
            {
                line = await lineTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (line is null)
            {
                break;
            }

            if (line.StartsWith(OpenCodeManagedWslRunnerSupervisor.ReadyMarker + " ", StringComparison.Ordinal))
            {
                return line;
            }
        }

        throw new InvalidOperationException("Timed out waiting for live managed WSL runner readiness.");
    }

    private static async Task AssertLiveWslSidecarGroupStoppedAsync(string wslExecutablePath, string distro, string pidPath)
    {
        var command =
            "set -eu; " +
            "pid=$(cat " + QuoteShell(pidPath) + "); " +
            "awk -v pgid=\"$pid\" 'BEGIN { found=0 } { rest=$0; sub(/^[0-9]+ \\([^)]*\\) /, \"\", rest); split(rest, f, \" \" ); if (f[1] != \"Z\" && f[3] == pgid) found=1 } END { exit found ? 3 : 0 }' /proc/[0-9]*/stat 2>/dev/null";
        await RunWslShellCommandAsync(wslExecutablePath, distro, command, TimeSpan.FromSeconds(10)).ConfigureAwait(false);
    }

    private static async Task DeleteLiveWslDirectoryBestEffortAsync(string wslExecutablePath, string distro, string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            return;
        }

        try
        {
            await RunWslShellCommandAsync(wslExecutablePath, distro, "rm -rf -- " + QuoteShell(rootPath), TimeSpan.FromSeconds(10)).ConfigureAwait(false);
        }
        catch
        {
        }
    }

    private static async Task<(string StandardOutput, string StandardError)> RunWslShellCommandAsync(
        string wslExecutablePath,
        string distro,
        string command,
        TimeSpan timeout)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = wslExecutablePath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("--distribution");
        startInfo.ArgumentList.Add(distro);
        startInfo.ArgumentList.Add("--exec");
        startInfo.ArgumentList.Add("/bin/sh");
        startInfo.ArgumentList.Add("-lc");
        startInfo.ArgumentList.Add(command);

        var result = await BoundedTestProcess.RunAsync(
            startInfo,
            timeout,
            "wsl.exe live runner test setup").ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"wsl.exe live runner test command failed with exit code {result.ExitCode}. stdout: {result.StandardOutput} stderr: {result.StandardError}");
        }

        return (result.StandardOutput, result.StandardError);
    }

    private static async Task DisposeManagedSidecarHandleBestEffortAsync(IOpenCodeManagedSidecarProcessHandle? process)
    {
        if (process is null)
        {
            return;
        }

        try
        {
            await process.DisposeAsync().ConfigureAwait(false);
        }
        catch
        {
        }
    }

    private static string QuoteShell(string value)
    {
        return "'" + value.Replace("'", "'\\''", StringComparison.Ordinal) + "'";
    }

    private sealed record LiveWslFakeSidecarRoot(string RootPath, string SidecarPath, string PidPath);

    private static ProcessStartInfo CreateGeneratedRunnerStartInfo(
        string runtimeRoot,
        string sidecarPath,
        string sidecarPidPath,
        string launchId,
        OpenCodeManagedWslStateScope? managedWslStateScope = null,
        string? sidecarEnvPath = null,
        string? pathPrefix = null,
        IReadOnlyDictionary<string, string>? additionalEnvironment = null,
        string? homeRoot = null,
        bool includeManagedWslStateScope = true)
    {
        var setsidPath = ResolveSetsidPath() ?? throw new InvalidOperationException("setsid is required for this Linux shell test.");
        var startInfo = new ProcessStartInfo
        {
            FileName = setsidPath,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        startInfo.Environment["XDG_RUNTIME_DIR"] = runtimeRoot;
        startInfo.Environment["OCA_FAKE_PID_FILE"] = sidecarPidPath;
        startInfo.Environment["HOME"] = homeRoot ?? runtimeRoot;
        startInfo.Environment["PATH"] = string.IsNullOrWhiteSpace(pathPrefix)
            ? "/usr/bin:/bin"
            : pathPrefix + ":/usr/bin:/bin";
        if (includeManagedWslStateScope)
        {
            var scope = managedWslStateScope ?? CreateManagedWslStateScope();
            startInfo.Environment[OpenCodeManagedWslRunnerSupervisor.StateEnvironmentLabelEnvironmentVariable] = scope.EnvironmentLabel;
        }

        if (!string.IsNullOrWhiteSpace(sidecarEnvPath))
        {
            startInfo.Environment["OCA_FAKE_ENV_FILE"] = sidecarEnvPath;
            startInfo.Environment["OPENCODE_CONFIG"] = "/tmp/inherited-opencode.json";
            startInfo.Environment["OPENCODE_CONFIG_CONTENT"] = "{\"provider\":{}}";
        }

        if (additionalEnvironment is not null)
        {
            foreach (var item in additionalEnvironment)
            {
                startInfo.Environment[item.Key] = item.Value;
            }
        }

        startInfo.ArgumentList.Add("/bin/sh");
        startInfo.ArgumentList.Add("-lc");
        startInfo.ArgumentList.Add(OpenCodeManagedWslRunnerSupervisor.CreateRunnerScript());
        startInfo.ArgumentList.Add("oca-managed-wsl-runner");
        startInfo.ArgumentList.Add(sidecarPath);
        var sidecarHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(sidecarPath)));
        var executableName = Path.GetFileName(sidecarPath);
        var stamp = JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            identity = new
            {
                devVersion = OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
                runtimeIdentifier = "linux-x64",
                parentGitlink = OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit,
                upstreamCommit = OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit,
                executableName,
            },
            appLocal = new { executableSha256 = sidecarHash },
        });
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(sidecarPath)!, "opencode-dev-sidecar.stamp.json"), stamp);
        var stampHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(stamp)));
        startInfo.ArgumentList.Add(OpenCodeManagedWslRunnerSupervisor.EncodeExpectedFacts(1, sidecarHash, stampHash, executableName));
        startInfo.ArgumentList.Add("127.0.0.1");
        startInfo.ArgumentList.Add("18080");
        startInfo.ArgumentList.Add("0");
        startInfo.ArgumentList.Add("0");
        startInfo.ArgumentList.Add(launchId);

        return startInfo;
    }

    private static Process StartGeneratedRunner(
        string runtimeRoot,
        string sidecarPath,
        string sidecarPidPath,
        string launchId,
        OpenCodeManagedWslStateScope? managedWslStateScope = null,
        string? sidecarEnvPath = null,
        string? pathPrefix = null,
        IReadOnlyDictionary<string, string>? additionalEnvironment = null,
        string? homeRoot = null,
        bool includeManagedWslStateScope = true)
    {
        return Process.Start(CreateGeneratedRunnerStartInfo(
            runtimeRoot,
            sidecarPath,
            sidecarPidPath,
            launchId,
            managedWslStateScope,
            sidecarEnvPath,
            pathPrefix,
            additionalEnvironment,
            homeRoot,
            includeManagedWslStateScope))
            ?? throw new InvalidOperationException("Failed to start generated managed WSL runner shell test process.");
    }

    private static Process StartSetsidShellScript(string scriptPath, string pidPath)
    {
        var setsidPath = ResolveSetsidPath() ?? throw new InvalidOperationException("setsid is required for this Linux shell test.");
        var startInfo = new ProcessStartInfo
        {
            FileName = setsidPath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        startInfo.Environment["OCA_FAKE_PID_FILE"] = pidPath;
        startInfo.ArgumentList.Add(scriptPath);

        return Process.Start(startInfo) ?? throw new InvalidOperationException("Failed to start unrelated process group test process.");
    }

    private static string? ResolveSetsidPath()
    {
        return File.Exists("/usr/bin/setsid")
            ? "/usr/bin/setsid"
            : File.Exists("/bin/setsid")
                ? "/bin/setsid"
                : null;
    }

    private static string? ResolveUtilityPath(string executableName)
    {
        var usrBinPath = Path.Combine("/usr/bin", executableName);
        if (File.Exists(usrBinPath))
        {
            return usrBinPath;
        }

        var binPath = Path.Combine("/bin", executableName);
        return File.Exists(binPath) ? binPath : null;
    }

    private static async Task<int> WaitForPidFileAsync(string path, TimeSpan timeout, Process? owningProcess = null)
    {
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < timeout && !File.Exists(path))
        {
            if (owningProcess?.HasExited == true)
            {
                var error = await owningProcess.StandardError.ReadToEndAsync();
                Assert.Fail($"Runner exited before publishing its sidecar pid. Exit={owningProcess.ExitCode}; stderr={error}");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50));
        }

        Assert.True(File.Exists(path), "Timed out waiting for sidecar pid file.");
        var text = await File.ReadAllTextAsync(path);
        var pid = int.Parse(text.Trim());
        Assert.True(pid > 1, "Linux process-group tests require a concrete non-system process id.");
        return pid;
    }

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
    {
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < timeout)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50));
        }

        Assert.True(condition(), "Timed out waiting for expected condition.");
    }

    private static async Task WaitUntilBestEffortAsync(Func<bool> condition, TimeSpan timeout)
    {
        try
        {
            await WaitUntilAsync(condition, timeout);
        }
        catch
        {
        }
    }

    private static bool HasLiveProcessCommandLineContaining(string needle)
    {
        foreach (var directory in Directory.EnumerateDirectories("/proc"))
        {
            var name = Path.GetFileName(directory);
            if (string.IsNullOrWhiteSpace(name) || !name.All(char.IsDigit))
            {
                continue;
            }

            var statPath = Path.Combine(directory, "stat");
            if (!TryReadProcessState(statPath, out var state) || state == "Z")
            {
                continue;
            }

            try
            {
                var commandLine = File.ReadAllText(Path.Combine(directory, "cmdline")).Replace('\0', ' ');
                if (commandLine.Contains(needle, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            catch
            {
            }
        }

        return false;
    }

    private static bool HasLiveProcessInGroup(int processGroupId)
    {
        foreach (var directory in Directory.EnumerateDirectories("/proc"))
        {
            var name = Path.GetFileName(directory);
            if (string.IsNullOrWhiteSpace(name) || !name.All(char.IsDigit))
            {
                continue;
            }

            var path = Path.Combine(directory, "stat");
            if (!TryReadProcessGroupStat(path, out var groupId, out var state))
            {
                continue;
            }

            if (groupId == processGroupId && state != "Z")
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryReadProcessGroupStat(string path, out int processGroupId, out string state)
    {
        processGroupId = 0;
        if (!TryReadProcessStateAndFields(path, out state, out var fields) || fields.Length < 3)
        {
            return false;
        }

        return int.TryParse(fields[2], out processGroupId);
    }

    private static bool HasLiveProcess(int processId)
    {
        var path = Path.Combine("/proc", processId.ToString(), "stat");
        return TryReadProcessState(path, out var state) && state != "Z";
    }

    private static bool TryReadProcessState(string path, out string state)
    {
        return TryReadProcessStateAndFields(path, out state, out _);
    }

    private static bool TryReadProcessStateAndFields(string path, out string state, out string[] fields)
    {
        state = string.Empty;
        fields = [];
        try
        {
            var text = File.ReadAllText(path);
            var closeParen = text.LastIndexOf(')');
            if (closeParen < 0 || closeParen + 2 >= text.Length)
            {
                return false;
            }

            fields = text[(closeParen + 2)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length == 0)
            {
                return false;
            }

            state = fields[0];
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void KillLinuxProcessGroup(int processGroupId, int signal)
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        if (processGroupId <= 1)
        {
            return;
        }

        _ = kill(-processGroupId, signal);
    }

    private static async Task DisposeGeneratedRunnerBestEffortAsync(Process? process, int? processGroupId)
    {
        if (process is null)
        {
            return;
        }

        try
        {
            if (!process.HasExited)
            {
                try
                {
                    process.StandardInput.Close();
                }
                catch
                {
                }

                try
                {
                    await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(7));
                }
                catch
                {
                }
            }

            if (processGroupId is { } trackedProcessGroupId && HasLiveProcessInGroup(trackedProcessGroupId))
            {
                KillLinuxProcessGroup(trackedProcessGroupId, SigTerm);
                await WaitUntilBestEffortAsync(() => !HasLiveProcessInGroup(trackedProcessGroupId), TimeSpan.FromSeconds(2));
                if (HasLiveProcessInGroup(trackedProcessGroupId))
                {
                    KillLinuxProcessGroup(trackedProcessGroupId, SigKill);
                    await WaitUntilBestEffortAsync(() => !HasLiveProcessInGroup(trackedProcessGroupId), TimeSpan.FromSeconds(2));
                }
            }
        }
        finally
        {
            process.Dispose();
        }
    }

    private static async Task DisposeProcessBestEffortAsync(Process? process)
    {
        if (process is null)
        {
            return;
        }

        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: false);
                await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(2));
            }
        }
        catch
        {
        }
        finally
        {
            process.Dispose();
        }
    }

    private static void DeleteDirectoryBestEffort(string path)
    {
        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch
        {
        }
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int kill(int pid, int sig);

    private sealed class StartupHealthServer : IAsyncDisposable
    {
        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _cancellation = new();
        private static readonly TimeSpan HandlerCleanupTimeout = TimeSpan.FromSeconds(5);
        private readonly Task _acceptTask;
        private readonly object _sync = new();
        private readonly List<string?> _authorizationHeaders = [];
        private readonly HashSet<TcpClient> _activeClients = [];
        private readonly HashSet<Task> _handlerTasks = [];
        private readonly TaskCompletionSource _handlerAccepted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool _disposed;
        private readonly string? _expectedAuthorization;
        private readonly HttpStatusCode _statusCode;
        private readonly string _body;

        private StartupHealthServer(
            TcpListener listener,
            Uri endpoint,
            HttpStatusCode statusCode,
            string? expectedAuthorization,
            string body)
        {
            _listener = listener;
            Endpoint = endpoint;
            _statusCode = statusCode;
            _expectedAuthorization = expectedAuthorization;
            _body = body;
            _acceptTask = AcceptAsync();
        }

        public Uri Endpoint { get; }

        public IReadOnlyList<string?> AuthorizationHeaders
        {
            get
            {
                lock (_sync)
                {
                    return _authorizationHeaders.ToArray();
                }
            }
        }

        public int ActiveHandlerCount
        {
            get
            {
                lock (_sync)
                {
                    return _handlerTasks.Count;
                }
            }
        }

        public Task WaitForHandlerAsync() => _handlerAccepted.Task;

        public static Task<StartupHealthServer> StartAsync(
            HttpStatusCode statusCode,
            string? expectedAuthorization,
            string body = "OK")
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var endpoint = listener.LocalEndpoint is IPEndPoint address
                ? new Uri($"http://127.0.0.1:{address.Port}/")
                : throw new InvalidOperationException("Failed to start startup health test server.");
            return Task.FromResult(new StartupHealthServer(listener, endpoint, statusCode, expectedAuthorization, body));
        }

        public async ValueTask DisposeAsync()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _cancellation.Cancel();
            _listener.Stop();
            TcpClient[] clients;
            lock (_sync)
            {
                clients = _activeClients.ToArray();
            }
            foreach (var client in clients)
            {
                client.Dispose();
            }

            await _acceptTask.WaitAsync(HandlerCleanupTimeout).ConfigureAwait(false);
            Task[] handlers;
            lock (_sync)
            {
                handlers = _handlerTasks.ToArray();
            }
            try
            {
                await Task.WhenAll(handlers).WaitAsync(HandlerCleanupTimeout).ConfigureAwait(false);
                lock (_sync)
                {
                    _handlerTasks.Clear();
                    _activeClients.Clear();
                }
            }
            catch (OperationCanceledException) when (_cancellation.IsCancellationRequested)
            {
            }
            catch (TimeoutException exception)
            {
                throw new TimeoutException(
                    $"Startup health server handler cleanup exceeded {HandlerCleanupTimeout}; {ActiveHandlerCount} handler(s) remain active.",
                    exception);
            }
            finally
            {
                _cancellation.Dispose();
            }
        }

        private async Task AcceptAsync()
        {
            while (!_cancellation.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync(_cancellation.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                catch (SocketException) when (_cancellation.IsCancellationRequested)
                {
                    return;
                }

                StartHandler(client);
            }
        }

        private void StartHandler(TcpClient client)
        {
            Task handler;
            lock (_sync)
            {
                _activeClients.Add(client);
                handler = Task.Run(() => HandleAsync(client));
                _handlerTasks.Add(handler);
            }
            _handlerAccepted.TrySetResult();
            _ = handler.ContinueWith(
                completed =>
                {
                    lock (_sync)
                    {
                        _activeClients.Remove(client);
                        _handlerTasks.Remove(completed);
                    }
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        private async Task HandleAsync(TcpClient client)
        {
            using var _ = client;
            try
            {
                var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
                string? authorization = null;
                while (await reader.ReadLineAsync(_cancellation.Token).ConfigureAwait(false) is { } line && line.Length > 0)
                {
                    const string authorizationPrefix = "Authorization:";
                    if (line.StartsWith(authorizationPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        authorization = line[authorizationPrefix.Length..].Trim();
                    }
                }

                lock (_sync)
                {
                    _authorizationHeaders.Add(authorization);
                }

                var statusCode = string.IsNullOrWhiteSpace(_expectedAuthorization)
                                 || string.Equals(authorization, _expectedAuthorization, StringComparison.Ordinal)
                    ? _statusCode
                    : HttpStatusCode.Unauthorized;
                var responseBody = Encoding.UTF8.GetBytes(_body);
                var response = Encoding.ASCII.GetBytes(
                    $"HTTP/1.1 {(int)statusCode} {statusCode}\r\nContent-Length: {responseBody.Length}\r\nContent-Type: text/plain; charset=utf-8\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(response, _cancellation.Token).ConfigureAwait(false);
                await stream.WriteAsync(responseBody, _cancellation.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_cancellation.IsCancellationRequested)
            {
            }
            catch (ObjectDisposedException) when (_cancellation.IsCancellationRequested)
            {
            }
            catch (IOException) when (_cancellation.IsCancellationRequested)
            {
            }
        }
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
