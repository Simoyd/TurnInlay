using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using TurnInlay.Runtime;
using TurnInlay.SampleHostCommon;
using TurnInlay.Testing;
using System.Diagnostics;
using System.Globalization;

namespace TurnInlay.DebugHost.Tests;

[Collection(DebugHostHeadlessCollection.Name)]
public sealed class DebugHostManagedWslTests
{
    private readonly SharedHeadlessTestSession _session;

    public DebugHostManagedWslTests(DebugHostHeadlessFixture fixture)
    {
        _session = fixture.Headless;
    }

    [Theory]
    [InlineData(@"\\wsl.localhost\Ubuntu", "Ubuntu", "/")]
    [InlineData(@"\\wsl$\Ubuntu-24.04\home\user\repo\", "Ubuntu-24.04", "/home/user/repo")]
    [InlineData(@"\\?\UNC\WSL.LocalHost\Ubuntu\Home\User Space\Repo%20Name", "Ubuntu", "/Home/User Space/Repo%20Name")]
    public void WslUncParserAcceptsSupportedShapesWithoutUrlDecoding(string path, string expectedDistro, string expectedLinuxPath)
    {
        Assert.True(TurnInlayWslUncPath.TryParse(path, out var parsed, out var errorMessage), errorMessage);

        Assert.Equal(expectedDistro, parsed.Distro);
        Assert.Equal(expectedLinuxPath, parsed.LinuxPath);
    }

    [Theory]
    [InlineData(@"C:\Users\me\repo")]
    [InlineData("file://wsl.localhost/Ubuntu/home/me/repo")]
    [InlineData("https://wsl.localhost/Ubuntu/home/me/repo")]
    [InlineData(@"\\server\share\repo")]
    [InlineData(@"\\wsl.localhost\")]
    [InlineData(@"\\wsl.localhost\Ubuntu\\home")]
    [InlineData("\\\\wsl.localhost\\Ubuntu\\home\\\u0001repo")]
    [InlineData(@"\\wsl.localhost\Ubuntu\home\\repo")]
    public void WslUncParserRejectsUnsafeOrNonWslShapes(string path)
    {
        Assert.False(TurnInlayWslUncPath.TryParse(path, out _, out var errorMessage));
        Assert.False(string.IsNullOrWhiteSpace(errorMessage));
    }

    [Fact]
    public async Task RealManagedWslServiceDiscoversOnlyValidatedUbuntuDistroNamesFromCommandOutput()
    {
        var runner = new FakeWslProcessRunner(arguments =>
        {
            if (arguments is ["--list", "--quiet"])
            {
                return new TurnInlayManagedWslWorkspaceCommandResult(0, "Ubuntu\nDebian\nImported Ubuntu\nUbuntu-24.04\n", string.Empty, TimedOut: false);
            }

            if (arguments is ["--list", "--verbose"])
            {
                return new TurnInlayManagedWslWorkspaceCommandResult(0, "  NAME            STATE           VERSION\n* Ubuntu          Running         2\n  Debian          Stopped         2\n  Ubuntu-24.04    Running         2\n", string.Empty, TimedOut: false);
            }

            if (arguments.Contains("printf '%s\\n' \"$(id -u 2>/dev/null)\"; if [ -r /etc/os-release ]; then . /etc/os-release; printf '%s\\n' \"${ID:-}\"; fi"))
            {
                return new TurnInlayManagedWslWorkspaceCommandResult(0, "1000\nubuntu\n", string.Empty, TimedOut: false);
            }

            return TurnInlayManagedWslWorkspaceCommandResult.Failed("unexpected command");
        });
        var service = CreateRealService(runner);

        var distros = await service.DiscoverUbuntuDistroNamesAsync(CancellationToken.None);

        Assert.Equal(new[] { "Ubuntu", "Ubuntu-24.04" }, distros);
        Assert.Equal(5, runner.Calls.Count);
        AssertNoSidecarOrProvisioningCommands(runner);
    }

    [Fact]
    public async Task RealManagedWslServiceRejectsWsl1DistroBeforeIdentityCommand()
    {
        var runner = new FakeWslProcessRunner(arguments =>
        {
            if (arguments is ["--list", "--verbose"])
            {
                return new TurnInlayManagedWslWorkspaceCommandResult(0, "  NAME      STATE           VERSION\n* Ubuntu    Running         1\n", string.Empty, TimedOut: false);
            }

            return TurnInlayManagedWslWorkspaceCommandResult.Failed("unexpected command");
        });
        var service = CreateRealService(runner);

        var result = await service.ValidateDistroAsync("Ubuntu", CancellationToken.None);

        Assert.False(result.IsValid);
        Assert.Contains("WSL2", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Single(runner.Calls);
        AssertNoSidecarOrProvisioningCommands(runner);
    }

    [Theory]
    [InlineData("0\nubuntu\n", "non-root")]
    [InlineData("1000\ndebian\n", "Ubuntu")]
    public async Task RealManagedWslServiceRejectsRootDefaultUserOrNonUbuntuIdentity(string identityOutput, string expectedMessage)
    {
        var runner = new FakeWslProcessRunner(arguments =>
        {
            if (arguments is ["--list", "--verbose"])
            {
                return new TurnInlayManagedWslWorkspaceCommandResult(0, "  NAME      STATE           VERSION\n* Ubuntu    Running         2\n", string.Empty, TimedOut: false);
            }

            if (arguments.Contains("printf '%s\\n' \"$(id -u 2>/dev/null)\"; if [ -r /etc/os-release ]; then . /etc/os-release; printf '%s\\n' \"${ID:-}\"; fi"))
            {
                return new TurnInlayManagedWslWorkspaceCommandResult(0, identityOutput, string.Empty, TimedOut: false);
            }

            return TurnInlayManagedWslWorkspaceCommandResult.Failed("unexpected command");
        });
        var service = CreateRealService(runner);

        var result = await service.ValidateDistroAsync("Ubuntu", CancellationToken.None);

        Assert.False(result.IsValid);
        Assert.Contains(expectedMessage, result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, runner.Calls.Count);
        AssertNoSidecarOrProvisioningCommands(runner);
    }

    [Theory]
    [InlineData(10, false)]
    [InlineData(-1, true)]
    public async Task RealManagedWslServiceRejectsMissingOrTimedOutWorkspacePath(int exitCode, bool timedOut)
    {
        var runner = new FakeWslProcessRunner(arguments =>
        {
            Assert.Contains("--distribution", arguments);
            Assert.Contains("Ubuntu", arguments);
            Assert.Contains("/home/user/missing", arguments);
            return new TurnInlayManagedWslWorkspaceCommandResult(exitCode, string.Empty, timedOut ? "timeout" : "missing", timedOut);
        });
        var service = CreateRealService(runner);

        var result = await service.ValidatePathAsync("Ubuntu", "/home/user/missing/", CancellationToken.None);

        Assert.False(result.IsValid);
        Assert.Null(result.CanonicalPath);
        Assert.Single(runner.Calls);
        AssertNoSidecarOrProvisioningCommands(runner);
    }

    [Fact]
    public async Task RealManagedWslServiceCanonicalizesValidPathAndWarnsForMountedWindowsPath()
    {
        var runner = new FakeWslProcessRunner(arguments =>
        {
            Assert.Contains("/mnt/c/repo", arguments);
            return new TurnInlayManagedWslWorkspaceCommandResult(0, "/mnt/c/repo-real\n", string.Empty, TimedOut: false);
        });
        var service = CreateRealService(runner);

        var result = await service.ValidatePathAsync("Ubuntu", "/mnt/c/repo/", CancellationToken.None);

        Assert.True(result.IsValid, result.Message);
        Assert.Equal("/mnt/c/repo-real", result.CanonicalPath);
        Assert.Contains("mounted Windows filesystem", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Single(runner.Calls);
        AssertNoSidecarOrProvisioningCommands(runner);
    }

    [Fact]
    public async Task RealManagedWslServiceResolvesDefaultUserHomeWithoutProvisioningCommands()
    {
        var runner = new FakeWslProcessRunner(arguments =>
        {
            Assert.Contains("--distribution", arguments);
            Assert.Contains("Ubuntu", arguments);
            Assert.Contains(arguments, argument => argument.Contains("pwd -P", StringComparison.Ordinal));
            return new TurnInlayManagedWslWorkspaceCommandResult(0, "/home/operator\n", string.Empty, TimedOut: false);
        });
        var service = CreateRealService(runner);

        var result = await service.ResolveDefaultUserHomePathAsync("Ubuntu", CancellationToken.None);

        Assert.True(result.IsValid, result.Message);
        Assert.Equal("/home/operator", result.HomePath);
        Assert.Single(runner.Calls);
        AssertNoSidecarOrProvisioningCommands(runner);
    }

    [Theory]
    [InlineData("\nUbuntu")]
    [InlineData("Ubuntu\t")]
    public void ManagedWslDistroInputRejectsControlCharactersBeforeTrim(string distro)
    {
        Assert.False(TurnInlayManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(distro));
    }

    [Theory]
    [InlineData("\t/home/user/repo")]
    [InlineData("/home/user/repo\n")]
    public void ManagedWslPathInputRejectsControlCharactersBeforeTrim(string linuxPath)
    {
        Assert.False(TurnInlayManagedWslWorkspaceInput.TryNormalizeLinuxWorkspacePath(linuxPath, out _));
    }

    [Fact]
    public async Task RefreshWslDistrosPopulatesFilteredDropdownWithoutBlockingManualEntry()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var service = new FakeManagedWslWorkspaceService
            {
                DiscoveredDistros = ["Ubuntu", "Ubuntu-24.04", "Debian", "Imported Ubuntu"],
            };
            var window = CreateWindow(workspace.Path, storage.Path, service);
            window.WslDistro = string.Empty;

            await FindPicker(window).RefreshDistrosAsync();

            Assert.Equal(new[] { "Ubuntu", "Ubuntu-24.04" }, FindPicker(window).DistroOptions);
            Assert.Equal("Ubuntu", window.WslDistro);
            Assert.Equal(1, service.DiscoveryCallCount);
            Assert.Equal(0, service.PickCallCount);

            window.WslDistro = "Ubuntu-Manual";
            await FindPicker(window).RefreshDistrosAsync();

            Assert.Equal("Ubuntu-Manual", window.WslDistro);
            Assert.Equal(new[] { "Ubuntu", "Ubuntu-24.04" }, FindPicker(window).DistroOptions);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task BrowseWslWorkspaceAppliesParsedValidatedPickerResultAtomically()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var service = new FakeManagedWslWorkspaceService
            {
                PickResult = ManagedWslWorkspacePickerFolderPickResult.Picked(@"\\wsl.localhost\Ubuntu\home\user\repo"),
            };
            service.PathResults[("Ubuntu", "/home/user/repo")] = ManagedWslWorkspacePickerPathValidationResult.Valid("/home/user/repo");
            var window = CreateWindow(workspace.Path, storage.Path, service);
            window.ManagedUbuntuWslEnabled = true;
            window.WslDistro = "Ubuntu";
            window.LinuxWorkspacePath = "/home/user/old";

            await FindPicker(window).BrowseWorkspaceAsync();

            Assert.Equal("Ubuntu", window.WslDistro);
            Assert.Equal("/home/user/repo", window.LinuxWorkspacePath);
            Assert.Contains("Ubuntu", FindPicker(window).DistroOptions);
            Assert.Equal(1, service.PickCallCount);
            Assert.Equal(new[] { @"\\wsl.localhost\Ubuntu\home\user\old", @"\\wsl.localhost\Ubuntu\home\user" }, service.LastSuggestedUncPaths);
            Assert.Equal(1, service.ValidateDistroCallCount);
            Assert.Equal(1, service.ValidatePathCallCount);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task BrowseWslWorkspaceUsesSelectedDistroHomeWhenLinuxTextIsInvalidOrWindowsPath()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var service = new FakeManagedWslWorkspaceService
            {
                DefaultUserHomePath = "/home/operator",
                PickResult = ManagedWslWorkspacePickerFolderPickResult.Picked(@"\\wsl.localhost\Ubuntu\home\operator\repo"),
            };
            service.PathResults[("Ubuntu", "/home/operator/repo")] = ManagedWslWorkspacePickerPathValidationResult.Valid("/home/operator/repo");
            var window = CreateWindow(workspace.Path, storage.Path, service);
            window.ManagedUbuntuWslEnabled = true;
            window.WslDistro = "Ubuntu";
            window.LinuxWorkspacePath = @"C:\Users\operator\repo";

            await FindPicker(window).BrowseWorkspaceAsync();

            Assert.Equal(new[] { @"\\wsl.localhost\Ubuntu\home\operator" }, service.LastSuggestedUncPaths);
            Assert.Equal("/home/operator/repo", window.LinuxWorkspacePath);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task BrowseWslWorkspaceFailsClosedWhenNoWslStartCandidateExists()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var service = new FakeManagedWslWorkspaceService
            {
                DefaultUserHomePath = null,
                PickResult = ManagedWslWorkspacePickerFolderPickResult.Failed("picker should not open unseeded"),
            };
            var window = CreateWindow(workspace.Path, storage.Path, service);
            window.ManagedUbuntuWslEnabled = true;
            window.WslDistro = "Ubuntu";
            window.LinuxWorkspacePath = @"C:\Users\operator\repo";

            await FindPicker(window).BrowseWorkspaceAsync();

            Assert.Empty(service.LastSuggestedUncPaths);
            Assert.Equal(1, service.PickCallCount);
            Assert.Equal(@"C:\Users\operator\repo", window.LinuxWorkspacePath);
            Assert.Contains("no WSL start folder", GetNamed<TextBlock>(window, "SampleStatusText").Text, StringComparison.OrdinalIgnoreCase);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task BrowseWslWorkspaceUpdatesDropdownWhenDifferentValidDistroIsSelected()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var service = new FakeManagedWslWorkspaceService
            {
                PickResult = ManagedWslWorkspacePickerFolderPickResult.Picked(@"\\wsl$\Ubuntu-24.04\home\user\repo"),
            };
            service.PathResults[("Ubuntu-24.04", "/home/user/repo")] = ManagedWslWorkspacePickerPathValidationResult.Valid("/home/user/repo");
            var window = CreateWindow(workspace.Path, storage.Path, service);
            window.ManagedUbuntuWslEnabled = true;
            window.WslDistro = "Ubuntu";
            window.LinuxWorkspacePath = "/home/user/old";

            await FindPicker(window).BrowseWorkspaceAsync();

            Assert.Equal("Ubuntu-24.04", window.WslDistro);
            Assert.Equal("/home/user/repo", window.LinuxWorkspacePath);
            Assert.Contains("Ubuntu-24.04", FindPicker(window).DistroOptions);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData("cancel")]
    [InlineData("no-path")]
    [InlineData("non-wsl")]
    [InlineData("unsupported-distro")]
    public async Task BrowseWslWorkspaceKeepsExistingFieldsWhenPickerResultIsNotUsable(string caseName)
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var service = new FakeManagedWslWorkspaceService
            {
                PickResult = caseName switch
                {
                    "cancel" => ManagedWslWorkspacePickerFolderPickResult.Cancelled(),
                    "no-path" => ManagedWslWorkspacePickerFolderPickResult.NoLocalPath(),
                    "non-wsl" => ManagedWslWorkspacePickerFolderPickResult.Picked(@"C:\Users\me\repo"),
                    _ => ManagedWslWorkspacePickerFolderPickResult.Picked(@"\\wsl.localhost\Kali\home\me\repo"),
                },
            };
            var window = CreateWindow(workspace.Path, storage.Path, service);
            window.ManagedUbuntuWslEnabled = true;
            window.WslDistro = "Ubuntu";
            window.LinuxWorkspacePath = "/home/user/old";

            await FindPicker(window).BrowseWorkspaceAsync();

            Assert.Equal("Ubuntu", window.WslDistro);
            Assert.Equal("/home/user/old", window.LinuxWorkspacePath);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CheckWslPathValidatesAndCanonicalizesThroughFakeService()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var service = new FakeManagedWslWorkspaceService();
            service.PathResults[("Ubuntu", "/home/user/repo")] = ManagedWslWorkspacePickerPathValidationResult.Valid("/home/user/repo-real");
            var window = CreateWindow(workspace.Path, storage.Path, service);
            window.ManagedUbuntuWslEnabled = true;
            window.WslDistro = "Ubuntu";
            window.LinuxWorkspacePath = "/home/user/repo/";

            await FindPicker(window).CheckPathAsync();

            Assert.Equal("/home/user/repo-real", window.LinuxWorkspacePath);
            Assert.Equal(1, service.ValidateDistroCallCount);
            Assert.Equal(1, service.ValidatePathCallCount);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData("Imported Ubuntu", "/home/user/repo")]
    [InlineData("\nUbuntu", "/home/user/repo")]
    [InlineData("Ubuntu\t", "/home/user/repo")]
    [InlineData("Ubuntu\u0001", "/home/user/repo")]
    [InlineData("Ubuntu", "/home/user/\u0001repo")]
    [InlineData("Ubuntu", "\t/home/user/repo")]
    [InlineData("Ubuntu", "/home/user/repo\n")]
    public async Task ManagedWslConfigurationRejectsUnsupportedOrControlCharacterInputs(string distro, string linuxPath)
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(() =>
        {
            var window = CreateWindow(workspace.Path, storage.Path, new FakeManagedWslWorkspaceService());
            window.ManagedUbuntuWslEnabled = true;
            window.WslDistro = distro;
            window.LinuxWorkspacePath = linuxPath;

            Assert.False(window.TryConfigureControlForStart(out var errorMessage));
            Assert.False(string.IsNullOrWhiteSpace(errorMessage));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RealManagedWslServiceRejectsRawControlDistroWithoutRunningWslCommand()
    {
        var runner = new FakeWslProcessRunner(_ => TurnInlayManagedWslWorkspaceCommandResult.Failed("unexpected command"));
        var service = CreateRealService(runner);

        var result = await service.ValidateDistroAsync("\nUbuntu", CancellationToken.None);

        Assert.False(result.IsValid);
        Assert.Contains("Ubuntu", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(runner.Calls);
    }

    [Fact]
    public async Task WslProcessRunnerKillsSpawnedProcessOnCallerCancellation()
    {
        if (!OperatingSystem.IsLinux() || !Directory.Exists("/proc"))
        {
            return;
        }

        using var systemRoot = TemporaryDirectory.Create();
        var system32 = Path.Combine(systemRoot.Path, "System32");
        Directory.CreateDirectory(system32);
        var wslPath = Path.Combine(system32, "wsl.exe");
        var pidPath = Path.Combine(systemRoot.Path, "wsl.pid");
        await File.WriteAllTextAsync(wslPath, "#!/usr/bin/env bash\nprintf '%s\\n' \"$$\" > \"$1\"\nsleep 30\n");
        File.SetUnixFileMode(wslPath,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
            UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
            UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        var previousSystemRoot = Environment.GetEnvironmentVariable("SystemRoot");
        Environment.SetEnvironmentVariable("SystemRoot", systemRoot.Path);
        try
        {
            using var cancellation = new CancellationTokenSource();
            var runner = new TurnInlayManagedWslWorkspaceProcessRunner();
            var runTask = runner.RunAsync([pidPath], TimeSpan.FromSeconds(30), cancellation.Token);
            await WaitUntilAsync(() => File.Exists(pidPath), TimeSpan.FromSeconds(5));
            var pid = int.Parse((await File.ReadAllTextAsync(pidPath)).Trim(), CultureInfo.InvariantCulture);

            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => runTask);
            await WaitUntilAsync(() => !IsProcessAlive(pid), TimeSpan.FromSeconds(5));
        }
        finally
        {
            Environment.SetEnvironmentVariable("SystemRoot", previousSystemRoot);
        }
    }

    [Fact]
    public async Task SlowBrowseResultCannotMutateOrReenableControlsAfterConfigurationIsDisabled()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var service = new FakeManagedWslWorkspaceService { DelayPicker = true };
            var window = CreateDelayedNavigationWindow(workspace.Path, storage.Path, service);
            var browseButton = GetNamed<Button>(window, "BrowseWslWorkspaceButton");
            window.ManagedUbuntuWslEnabled = true;
            window.WslDistro = "Ubuntu";
            window.LinuxWorkspacePath = "/home/user/old";

            var browseTask = FindPicker(window).BrowseWorkspaceAsync();
            await service.PickStarted.Task;
            var navigationTask = window.NavigateForTestAsync("session-for-disabled-config");
            await window.NavigationResetStarted;

            service.CompletePick(ManagedWslWorkspacePickerFolderPickResult.Picked(@"\\wsl.localhost\Ubuntu\home\user\repo"));
            await browseTask;

            Assert.Equal("/home/user/old", window.LinuxWorkspacePath);
            Assert.False(browseButton.IsEnabled);
            Assert.Equal(0, service.ValidateDistroCallCount);
            Assert.Equal(0, service.ValidatePathCallCount);

            window.CompleteNavigationReset();
            await navigationTask;
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SlowBrowseResultCannotOverwriteNewerManualEdits()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var service = new FakeManagedWslWorkspaceService { DelayPicker = true };
            service.PathResults[("Ubuntu", "/home/user/repo")] = ManagedWslWorkspacePickerPathValidationResult.Valid("/home/user/repo");
            var window = CreateWindow(workspace.Path, storage.Path, service);
            window.ManagedUbuntuWslEnabled = true;
            window.WslDistro = "Ubuntu";
            window.LinuxWorkspacePath = "/home/user/old";

            var browseTask = FindPicker(window).BrowseWorkspaceAsync();
            await service.PickStarted.Task;
            window.LinuxWorkspacePath = "/home/user/manual";
            service.CompletePick(ManagedWslWorkspacePickerFolderPickResult.Picked(@"\\wsl.localhost\Ubuntu\home\user\repo"));
            await browseTask;

            Assert.Equal("Ubuntu", window.WslDistro);
            Assert.Equal("/home/user/manual", window.LinuxWorkspacePath);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SlowDiscoveryCannotOverwriteNewerManualDistroEntry()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var service = new FakeManagedWslWorkspaceService
            {
                DelayDiscovery = true,
                DiscoveredDistros = ["Ubuntu-24.04"],
            };
            var window = CreateWindow(workspace.Path, storage.Path, service);
            window.WslDistro = string.Empty;

            var refreshTask = FindPicker(window).RefreshDistrosAsync();
            await service.DiscoveryStarted.Task;
            window.WslDistro = "Ubuntu-Manual";
            service.CompleteDiscovery();
            await refreshTask;

            Assert.Equal("Ubuntu-Manual", window.WslDistro);
            Assert.Equal(new[] { "Ubuntu-24.04" }, FindPicker(window).DistroOptions);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    private static MainWindow CreateWindow(string workspacePath, string storagePath, FakeManagedWslWorkspaceService service)
    {
        var window = new MainWindow(new DebugHostSettings(workspacePath, storagePath, AutosaveEnabled: false) { AutoStartEnabled = false }, service);
        window.Show();
        AssertManagedWslControlsExist(window);
        return window;
    }

    private static DelayedNavigationMainWindow CreateDelayedNavigationWindow(string workspacePath, string storagePath, FakeManagedWslWorkspaceService service)
    {
        var window = new DelayedNavigationMainWindow(new DebugHostSettings(workspacePath, storagePath, AutosaveEnabled: false) { AutoStartEnabled = false }, service);
        window.Show();
        AssertManagedWslControlsExist(window);
        return window;
    }

    private static TurnInlayManagedWslWorkspaceService CreateRealService(FakeWslProcessRunner runner)
    {
        return new TurnInlayManagedWslWorkspaceService(runner);
    }

    private static T GetNamed<T>(Window window, string name)
        where T : Control
    {
        return window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);
    }

    private static void AssertManagedWslControlsExist(Window window)
    {
        Assert.Contains(window.GetVisualDescendants().OfType<ComboBox>(), comboBox => comboBox.Name == "WslDistroSelector");
        var browseButton = GetNamed<Button>(window, "BrowseWslWorkspaceButton");
        var checkButton = GetNamed<Button>(window, "CheckWslPathButton");
        Assert.Equal("Browse WSL workspace", AutomationProperties.GetName(browseButton));
        Assert.Equal("Check WSL workspace path", AutomationProperties.GetName(checkButton));
    }

    private static void AssertNoSidecarOrProvisioningCommands(FakeWslProcessRunner runner)
    {
        Assert.All(runner.Calls, call =>
        {
            Assert.DoesNotContain(call.Arguments, argument => argument.Contains("sidecar", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(call.Arguments, argument => argument.Contains("opencode", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(call.Arguments, argument => argument.Contains("provision", StringComparison.OrdinalIgnoreCase));
        });
    }

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = Stopwatch.GetTimestamp() + (long)(timeout.TotalSeconds * Stopwatch.Frequency);
        while (Stopwatch.GetTimestamp() < deadline)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(50);
        }

        Assert.True(condition(), "Condition was not satisfied before the timeout.");
    }

    private static bool IsProcessAlive(int pid)
    {
        return Directory.Exists($"/proc/{pid.ToString(CultureInfo.InvariantCulture)}");
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        private TemporaryDirectory(string path)
        {
            Path = path;
            Directory.CreateDirectory(path);
        }

        internal string Path { get; }

        internal static TemporaryDirectory Create()
        {
            return new TemporaryDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "turninlay-debughost-wsl-tests-" + Guid.NewGuid().ToString("N")));
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch
            {
            }
        }
    }

    private sealed class FakeManagedWslWorkspaceService : IManagedWslWorkspacePickerService
    {
        private readonly TaskCompletionSource<ManagedWslWorkspacePickerFolderPickResult> _pickCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _discoveryCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal IReadOnlyList<string> DiscoveredDistros { get; init; } = ["Ubuntu"];

        internal ManagedWslWorkspacePickerFolderPickResult PickResult { get; init; } = ManagedWslWorkspacePickerFolderPickResult.Cancelled();

        internal string? DefaultUserHomePath { get; init; } = "/home/user";

        internal Dictionary<(string Distro, string Path), ManagedWslWorkspacePickerPathValidationResult> PathResults { get; } = new();

        internal IReadOnlyList<string> LastSuggestedUncPaths { get; private set; } = Array.Empty<string>();

        internal bool DelayPicker { get; init; }

        internal bool DelayDiscovery { get; init; }

        internal TaskCompletionSource PickStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal TaskCompletionSource DiscoveryStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal int DiscoveryCallCount { get; private set; }

        internal int PickCallCount { get; private set; }

        internal int ValidateDistroCallCount { get; private set; }

        internal int ValidatePathCallCount { get; private set; }

        public async Task<IReadOnlyList<string>> DiscoverUbuntuDistroNamesAsync(CancellationToken cancellationToken)
        {
            DiscoveryCallCount++;
            if (DelayDiscovery)
            {
                DiscoveryStarted.SetResult();
                await _discoveryCompletion.Task.WaitAsync(cancellationToken);
            }

            return DiscoveredDistros;
        }

        public Task<ManagedWslWorkspacePickerValidationResult> ValidateDistroAsync(string distro, CancellationToken cancellationToken)
        {
            ValidateDistroCallCount++;
            var result = TurnInlayManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(distro)
                ? ManagedWslWorkspacePickerValidationResult.Valid()
                : ManagedWslWorkspacePickerValidationResult.Invalid("invalid distro");
            return Task.FromResult(result);
        }

        public Task<ManagedWslWorkspacePickerPathValidationResult> ValidatePathAsync(string distro, string linuxPath, CancellationToken cancellationToken)
        {
            ValidatePathCallCount++;
            return Task.FromResult(PathResults.TryGetValue((distro, linuxPath), out var result)
                ? result
                : ManagedWslWorkspacePickerPathValidationResult.Valid(linuxPath));
        }

        public Task<string?> ResolveDefaultUserHomePathAsync(string distro, CancellationToken cancellationToken)
        {
            return Task.FromResult(DefaultUserHomePath);
        }

        public async Task<ManagedWslWorkspacePickerFolderPickResult> PickFolderAsync(TopLevel? owner, IReadOnlyList<string> suggestedUncPaths, CancellationToken cancellationToken)
        {
            PickCallCount++;
            LastSuggestedUncPaths = suggestedUncPaths.ToArray();
            if (LastSuggestedUncPaths.Count == 0)
            {
                return ManagedWslWorkspacePickerFolderPickResult.Failed("No WSL start folder resolved; manual Linux path entry is unchanged.");
            }

            if (!DelayPicker)
            {
                return PickResult;
            }

            PickStarted.SetResult();
            return await _pickCompletion.Task.WaitAsync(cancellationToken);
        }

        internal void CompletePick(ManagedWslWorkspacePickerFolderPickResult result)
        {
            _pickCompletion.SetResult(result);
        }

        internal void CompleteDiscovery()
        {
            _discoveryCompletion.SetResult();
        }
    }

    private sealed class FakeWslProcessRunner : ITurnInlayManagedWslWorkspaceCommandRunner
    {
        private readonly Func<IReadOnlyList<string>, TurnInlayManagedWslWorkspaceCommandResult> _handler;

        internal FakeWslProcessRunner(Func<IReadOnlyList<string>, TurnInlayManagedWslWorkspaceCommandResult> handler)
        {
            _handler = handler;
        }

        internal List<FakeWslCommandCall> Calls { get; } = new();

        public Task<TurnInlayManagedWslWorkspaceCommandResult> RunAsync(IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken)
        {
            Calls.Add(new FakeWslCommandCall(arguments.ToArray(), timeout));
            return Task.FromResult(_handler(arguments));
        }
    }

    private sealed record FakeWslCommandCall(IReadOnlyList<string> Arguments, TimeSpan Timeout);

    private static ManagedWslWorkspacePicker FindPicker(MainWindow window) =>
        Assert.IsType<ManagedWslWorkspacePicker>(window.FindControl<ManagedWslWorkspacePicker>("ManagedWslWorkspacePicker"));

    private sealed class DelayedNavigationMainWindow : MainWindow
    {
        private readonly TaskCompletionSource _navigationResetStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _navigationResetCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal DelayedNavigationMainWindow(DebugHostSettings settings, IManagedWslWorkspacePickerService managedWslWorkspaceService)
            : base(settings, managedWslWorkspaceService)
        {
        }

        internal Task NavigationResetStarted => _navigationResetStarted.Task;

        internal Task NavigateForTestAsync(string sessionId)
        {
            return NavigateToExistingSessionAsync(sessionId, pushCurrent: false);
        }

        internal void CompleteNavigationReset()
        {
            _navigationResetCompletion.SetResult();
        }

        protected override async Task ResetControlAsync()
        {
            _navigationResetStarted.SetResult();
            await _navigationResetCompletion.Task;
        }

        protected override Task StartControlAsync()
        {
            return Task.CompletedTask;
        }
    }
}
