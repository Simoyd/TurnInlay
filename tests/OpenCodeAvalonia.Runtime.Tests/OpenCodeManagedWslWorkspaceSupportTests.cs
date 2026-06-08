using System.Diagnostics;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class OpenCodeManagedWslWorkspaceSupportTests
{
    [Theory]
    [InlineData("Ubuntu", true)]
    [InlineData("Ubuntu-24.04", true)]
    [InlineData("Imported Ubuntu", false)]
    [InlineData("\nUbuntu", false)]
    public void ManagedWslDistroInputKeepsFirstSlicePolicy(string distro, bool expected)
    {
        Assert.Equal(expected, OpenCodeManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(distro));
    }

    [Theory]
    [InlineData(@"\\wsl.localhost\Ubuntu\home\user\repo", "Ubuntu", "/home/user/repo")]
    [InlineData(@"\\wsl$\Ubuntu-24.04", "Ubuntu-24.04", "/")]
    public void WslUncParserConvertsSupportedUncToLinuxPath(string path, string expectedDistro, string expectedLinuxPath)
    {
        Assert.True(OpenCodeWslUncPath.TryParse(path, out var parsed, out var errorMessage), errorMessage);

        Assert.Equal(expectedDistro, parsed.Distro);
        Assert.Equal(expectedLinuxPath, parsed.LinuxPath);
    }

    [Fact]
    public async Task WorkspaceServiceDiscoversOnlyValidatedUbuntuDistroNamesWithoutProvisioningCommands()
    {
        var runner = new FakeWorkspaceCommandRunner(arguments =>
        {
            if (arguments is ["--list", "--quiet"])
            {
                return new OpenCodeManagedWslWorkspaceCommandResult(0, "Ubuntu\nDebian\nUbuntu-24.04\n", string.Empty, TimedOut: false);
            }

            if (arguments is ["--list", "--verbose"])
            {
                return new OpenCodeManagedWslWorkspaceCommandResult(0, "  NAME            STATE           VERSION\n* Ubuntu          Running         2\n  Debian          Stopped         2\n  Ubuntu-24.04    Running         2\n", string.Empty, TimedOut: false);
            }

            if (arguments.Contains("printf '%s\\n' \"$(id -u 2>/dev/null)\"; if [ -r /etc/os-release ]; then . /etc/os-release; printf '%s\\n' \"${ID:-}\"; fi"))
            {
                return new OpenCodeManagedWslWorkspaceCommandResult(0, "1000\nubuntu\n", string.Empty, TimedOut: false);
            }

            return OpenCodeManagedWslWorkspaceCommandResult.Failed("unexpected command");
        });
        var service = new OpenCodeManagedWslWorkspaceService(runner);

        var distros = await service.DiscoverUbuntuDistroNamesAsync(CancellationToken.None);

        Assert.Equal(new[] { "Ubuntu", "Ubuntu-24.04" }, distros);
        Assert.All(runner.Calls, call =>
        {
            Assert.DoesNotContain(call, argument => argument.Contains("sidecar", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(call, argument => argument.Contains("opencode", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(call, argument => argument.Contains("provision", StringComparison.OrdinalIgnoreCase));
        });
    }

    [Fact]
    public void WorkspaceProcessRunnerPreparesPickerValidationCommandsWithWslHostAllowlist()
    {
        var startInfo = new ProcessStartInfo("wsl.exe");
        startInfo.Environment.Clear();
        startInfo.Environment["SystemRoot"] = @"C:\Windows";
        startInfo.Environment["WINDIR"] = @"C:\Windows";
        startInfo.Environment["PATH"] = @"C:\Windows\System32";
        startInfo.Environment["WSLENV"] = "UNKNOWN_SECRET/u:PATH/p";
        startInfo.Environment["CUSTOM_CREDENTIAL"] = "secret";
        startInfo.Environment["NPM_TOKEN"] = "token";

        OpenCodeManagedWslWorkspaceProcessRunner.PrepareStartInfo(startInfo, ["--list", "--verbose"]);

        Assert.Equal(new[] { "PATH", "SystemRoot", "WINDIR" }, startInfo.Environment.Keys.Order(StringComparer.Ordinal).ToArray());
        Assert.Equal(@"C:\Windows", startInfo.Environment["SystemRoot"]);
        Assert.Equal(@"C:\Windows", startInfo.Environment["WINDIR"]);
        Assert.Equal(@"C:\Windows\System32", startInfo.Environment["PATH"]);
        Assert.False(startInfo.Environment.ContainsKey("WSLENV"));
        Assert.False(startInfo.Environment.ContainsKey("CUSTOM_CREDENTIAL"));
        Assert.False(startInfo.Environment.ContainsKey("NPM_TOKEN"));
        Assert.Equal(new[] { "--list", "--verbose" }, startInfo.ArgumentList);
    }

    [Fact]
    public void WorkspaceProcessRunnerUsesHostLocalWslWorkingDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), "oca-workspace-wsl-cwd-" + Guid.NewGuid().ToString("N"));
        var system32 = Path.Combine(root, "Windows", "System32");
        Directory.CreateDirectory(system32);
        var wslExe = Path.Combine(system32, "wsl.exe");
        File.WriteAllText(wslExe, string.Empty);
        try
        {
            var startInfo = OpenCodeManagedWslWorkspaceProcessRunner.CreateStartInfo(wslExe, ["--list", "--verbose"]);

            Assert.Equal(system32, startInfo.WorkingDirectory);
            Assert.Equal(new[] { "--list", "--verbose" }, startInfo.ArgumentList);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private sealed class FakeWorkspaceCommandRunner : IOpenCodeManagedWslWorkspaceCommandRunner
    {
        private readonly Func<IReadOnlyList<string>, OpenCodeManagedWslWorkspaceCommandResult> _handler;

        internal FakeWorkspaceCommandRunner(Func<IReadOnlyList<string>, OpenCodeManagedWslWorkspaceCommandResult> handler)
        {
            _handler = handler;
        }

        internal List<IReadOnlyList<string>> Calls { get; } = new();

        public Task<OpenCodeManagedWslWorkspaceCommandResult> RunAsync(IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken)
        {
            Calls.Add(arguments.ToArray());
            return Task.FromResult(_handler(arguments));
        }
    }
}
