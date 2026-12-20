using System.Diagnostics;
using System.Text;
using System.Security.Cryptography;
using System.Text.Json;
using TurnInlay.Runtime;

namespace TurnInlay.Runtime.Tests;

public sealed class TurnInlayRuntimeSidecarResolverIsolationTests : IDisposable
{
    private readonly string root;

    public TurnInlayRuntimeSidecarResolverIsolationTests()
    {
        root = Path.Combine(Path.GetTempPath(), "TurnInlay", "resolver-isolation-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
    }

    [Theory]
    [InlineData(@"\\?\C:\runtime\opencode.exe", @"C:\runtime\opencode.exe")]
    [InlineData(@"\\?\d:\folder with spaces\opencode.exe", @"d:\folder with spaces\opencode.exe")]
    public void WindowsLaunchTicketUsesProcessCompatibleLocalDosPath(string handleDerivedPath, string expected)
    {
        Assert.Equal(expected, VerifiedSidecarLaunchTicket.NormalizeWindowsProcessApplicationName(handleDerivedPath));
    }

    [Theory]
    [InlineData(@"\\?\Volume{4f41e808-4d7c-4c3a-b099-18f5990e3b0d}\runtime\opencode.exe")]
    [InlineData(@"\\?\UNC\server\share\opencode.exe")]
    [InlineData(@"C:\runtime\opencode.exe")]
    [InlineData(@"\\.\Volume{4f41e808-4d7c-4c3a-b099-18f5990e3b0d}\runtime\opencode.exe")]
    public void WindowsLaunchTicketRejectsUnsupportedProcessApplicationNames(string handleDerivedPath)
    {
        Assert.Throws<PlatformNotSupportedException>(() =>
            VerifiedSidecarLaunchTicket.NormalizeWindowsProcessApplicationName(handleDerivedPath));
    }

    [Fact]
    public void WindowsLaunchTicketRejectsEmptyProcessApplicationName()
    {
        Assert.Throws<ArgumentException>(() =>
            VerifiedSidecarLaunchTicket.NormalizeWindowsProcessApplicationName(string.Empty));
    }

    [Fact]
    public void WindowsLaunchTicketRejectsProcessApplicationNameAtMaxPath()
    {
        var handleDerivedPath = @"\\?\C:\" + new string('a', 257);

        Assert.Throws<PlatformNotSupportedException>(() =>
            VerifiedSidecarLaunchTicket.NormalizeWindowsProcessApplicationName(handleDerivedPath));
    }

    [Fact]
    public async Task WindowsLaunchTicketDerivesProcessCompatiblePathFromPinnedFile()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        Assert.True(TurnInlayRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));
        var executablePath = Path.Combine(root, asset.ExecutableName);
        await File.WriteAllBytesAsync(executablePath, [0x4D, 0x5A, 0x00, 0x00]);
        await WriteStampAsync(executablePath, asset);
        using var ticket = VerifiedSidecarLaunchTicket.Create(
            asset,
            executablePath,
            TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
            GetExecutableSha256(executablePath));

        var applicationName = ticket.ConsumeApplicationName();

        Assert.Equal(Path.GetFullPath(executablePath), applicationName, ignoreCase: true);
        Assert.False(applicationName.StartsWith(@"\\?\", StringComparison.Ordinal));
        ticket.CompleteProcessCreation();
    }

    [Fact]
    public async Task WindowsLaunchTicketStartsOnlyThePinnedProcessImage()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        Assert.True(TurnInlayRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));
        var executablePath = Path.Combine(root, asset.ExecutableName);
        File.Copy(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe"), executablePath);
        await WriteStampAsync(executablePath, asset);
        using var ticket = VerifiedSidecarLaunchTicket.Create(
            asset,
            executablePath,
            TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
            GetExecutableSha256(executablePath));
        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = root,
        };
        startInfo.ArgumentList.Add("/d");
        startInfo.ArgumentList.Add("/c");
        startInfo.ArgumentList.Add("exit");
        startInfo.ArgumentList.Add("0");

        await using var process = TurnInlayManagedSidecarProcessLauncher.Start(startInfo, "Windows pinned-image test", ticket);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await process.WaitForExitAsync(timeout.Token);

        Assert.Equal(0, process.ExitCode);
    }

    [Fact]
    public async Task WindowsLaunchTicketRejectsDifferentCreatedProcessImage()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        Assert.True(TurnInlayRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));
        var executablePath = Path.Combine(root, asset.ExecutableName);
        File.Copy(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe"), executablePath);
        await WriteStampAsync(executablePath, asset);
        using var ticket = VerifiedSidecarLaunchTicket.Create(
            asset,
            executablePath,
            TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
            GetExecutableSha256(executablePath));
        _ = ticket.ConsumeApplicationName();
        using var currentProcess = Process.GetCurrentProcess();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            ticket.ValidateCreatedWindowsProcess(currentProcess.SafeHandle));

        Assert.Contains("does not match", exception.Message, StringComparison.Ordinal);
        ticket.CompleteProcessCreation();
    }

    [Fact]
    public async Task WindowsInteractiveLaunchValidatesPinnedImageBeforeResume()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        Assert.True(TurnInlayRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));
        var executablePath = Path.Combine(root, asset.ExecutableName);
        File.Copy(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe"), executablePath);
        await WriteStampAsync(executablePath, asset);
        using var ticket = VerifiedSidecarLaunchTicket.Create(
            asset,
            executablePath,
            TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
            GetExecutableSha256(executablePath));
        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            UseShellExecute = false,
            WorkingDirectory = root,
        };
        startInfo.ArgumentList.Add("/d");
        startInfo.ArgumentList.Add("/c");
        startInfo.ArgumentList.Add("exit");
        startInfo.ArgumentList.Add("0");

        using var process = TurnInlayManagedSidecarProcessLauncher.StartInteractive(startInfo, ticket);
        try
        {
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
        }
        catch (TimeoutException)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
            throw;
        }

        Assert.Equal(0, process.ExitCode);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task ResolveFromRootRejectsSelfAttestedCandidateWithoutExecutingIt()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        Assert.True(TurnInlayRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));
        var sidecarRoot = Path.Combine(root, "package");
        var executablePath = Path.Combine(sidecarRoot, "runtimes", asset.RuntimeIdentifier, "native", asset.ExecutableName);
        Directory.CreateDirectory(Path.GetDirectoryName(executablePath)!);
        var capturePath = Path.Combine(root, "version-env.txt");
        await File.WriteAllTextAsync(
            executablePath,
            "#!/bin/sh\nprintf 'candidate executed' > '" + capturePath.Replace("'", "'\\''", StringComparison.Ordinal) + "'\n",
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)).ConfigureAwait(false);
        File.SetUnixFileMode(
            executablePath,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        var executableHash = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(executablePath)));
        var stampPath = Path.Combine(Path.GetDirectoryName(executablePath)!, "turninlay-dev-sidecar.stamp.json");
        await File.WriteAllTextAsync(stampPath, CreateCompleteStampJson(asset, executableHash));
        await WriteAuthorityAsync(Path.GetDirectoryName(executablePath)!, asset, executableHash);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TurnInlayRuntimeSidecarResolver.ResolveFromRootAsync(
                sidecarRoot,
                Path.Combine(root, "state", "sidecar-state"),
                CancellationToken.None)).ConfigureAwait(false);

        Assert.Contains("No detached trusted sidecar authority", exception.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(capturePath));
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task ResolveFromRootAcceptsCandidateOnlyWhenDetachedAuthorityMatches()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        Assert.True(TurnInlayRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));
        var sidecarRoot = Path.Combine(root, "trusted-package");
        var executablePath = Path.Combine(sidecarRoot, "runtimes", asset.RuntimeIdentifier, "native", asset.ExecutableName);
        Directory.CreateDirectory(Path.GetDirectoryName(executablePath)!);
        await WriteExecutableAsync(executablePath, "#!/bin/sh\nexit 0\n");
        var executableHash = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(executablePath)));
        await WriteStampAsync(executablePath, asset, executableHash);
        await WriteAuthorityAsync(sidecarRoot, asset, executableHash);

        var resolved = await TurnInlayRuntimeSidecarResolver.ResolveFromRootAsync(
            sidecarRoot,
            Path.Combine(root, "state", "trusted-sidecar-state"),
            CancellationToken.None);

        Assert.Equal(executablePath, resolved.ExecutablePath);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task LaunchTicketRejectsSelfConsistentCandidateSwapAfterAuthorityResolution()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        Assert.True(TurnInlayRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));
        var sidecarRoot = Path.Combine(root, "swapped-package");
        var executablePath = Path.Combine(sidecarRoot, "runtimes", asset.RuntimeIdentifier, "native", asset.ExecutableName);
        Directory.CreateDirectory(Path.GetDirectoryName(executablePath)!);
        await WriteExecutableAsync(executablePath, "#!/bin/sh\nexit 0\n");
        var trustedHash = GetExecutableSha256(executablePath);
        await WriteStampAsync(executablePath, asset, trustedHash);
        await WriteAuthorityAsync(sidecarRoot, asset, trustedHash);
        var resolved = await TurnInlayRuntimeSidecarResolver.ResolveFromRootAsync(
            sidecarRoot,
            Path.Combine(root, "state", "swapped-sidecar-state"),
            CancellationToken.None);

        await WriteExecutableAsync(executablePath, "#!/bin/sh\nprintf swapped\n");
        await WriteStampAsync(executablePath, asset, GetExecutableSha256(executablePath));

        var error = Assert.Throws<InvalidOperationException>(() => VerifiedSidecarLaunchTicket.Create(
            resolved.Asset,
            resolved.ExecutablePath,
            resolved.Version,
            resolved.ExecutableSha256));
        Assert.Contains("detached trusted build authority", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task LinuxLaunchTicketExecutesSealedVerifiedBytesAfterSourceMutation()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        Assert.True(TurnInlayRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));
        var executablePath = Path.Combine(root, asset.ExecutableName);
        var resultPath = Path.Combine(root, "result.txt");
        await WriteExecutableAsync(executablePath, "#!/bin/sh\nprintf 'verified' > \"$1\"\n");
        await WriteStampAsync(executablePath, asset);

        using var ticket = VerifiedSidecarLaunchTicket.Create(
            asset,
            executablePath,
            TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
            GetExecutableSha256(executablePath));

        await WriteExecutableAsync(executablePath, "#!/bin/sh\nprintf 'mutated' > \"$1\"\n");
        var startInfo = new System.Diagnostics.ProcessStartInfo
        {
            FileName = executablePath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        startInfo.ArgumentList.Add(resultPath);

        await using var process = TurnInlayManagedSidecarProcessLauncher.Start(startInfo, "sealed ticket test", ticket);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await process.WaitForExitAsync(timeout.Token);

        Assert.Equal(0, process.ExitCode);
        Assert.Equal("verified", await File.ReadAllTextAsync(resultPath));
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task LinuxLaunchTicketRejectsSymlinkedAncestorWithoutExecutingCandidate()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        Assert.True(TurnInlayRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));
        var realDirectory = Path.Combine(root, "real");
        var linkedDirectory = Path.Combine(root, "linked");
        Directory.CreateDirectory(realDirectory);
        Directory.CreateSymbolicLink(linkedDirectory, realDirectory);
        var executablePath = Path.Combine(realDirectory, asset.ExecutableName);
        var markerPath = Path.Combine(root, "executed.txt");
        await WriteExecutableAsync(executablePath, "#!/bin/sh\nprintf 'executed' > '" + markerPath.Replace("'", "'\\''", StringComparison.Ordinal) + "'\n");
        await WriteStampAsync(executablePath, asset);

        Assert.ThrowsAny<Exception>(() => VerifiedSidecarLaunchTicket.Create(
            asset,
            Path.Combine(linkedDirectory, asset.ExecutableName),
            TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
            GetExecutableSha256(executablePath)));
        Assert.False(File.Exists(markerPath));
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task LinuxLaunchTicketRejectsDuplicateStampPropertiesWithoutExecutingCandidate()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        Assert.True(TurnInlayRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));
        var executablePath = Path.Combine(root, asset.ExecutableName);
        var markerPath = Path.Combine(root, "duplicate-stamp-executed.txt");
        await WriteExecutableAsync(executablePath, "#!/bin/sh\nprintf 'executed' > '" + markerPath.Replace("'", "'\\''", StringComparison.Ordinal) + "'\n");
        var executableHash = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(executablePath)));
        await File.WriteAllTextAsync(
            Path.Combine(root, "turninlay-dev-sidecar.stamp.json"),
            $$"""
              {
                "schemaVersion": 1,
                "identity": {
                  "devVersion": "{{TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion}}",
                  "runtimeIdentifier": "{{asset.RuntimeIdentifier}}",
                  "parentGitlink": "{{TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit}}",
                  "upstreamCommit": "{{TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit}}",
                  "executableName": "{{asset.ExecutableName}}",
                  "executableName": "{{asset.ExecutableName}}"
                },
                "appLocal": { "executableSha256": "{{executableHash}}" }
              }
              """);

        var error = Assert.Throws<InvalidOperationException>(() => VerifiedSidecarLaunchTicket.Create(
            asset,
            executablePath,
            TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
            GetExecutableSha256(executablePath)));

        Assert.Contains("duplicate", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(markerPath));
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task LinuxLaunchTicketRejectsOversizedStampWithoutExecutingCandidate()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        Assert.True(TurnInlayRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));
        var executablePath = Path.Combine(root, asset.ExecutableName);
        var markerPath = Path.Combine(root, "oversized-stamp-executed.txt");
        await WriteExecutableAsync(executablePath, "#!/bin/sh\nprintf 'executed' > '" + markerPath.Replace("'", "'\\''", StringComparison.Ordinal) + "'\n");
        await File.WriteAllBytesAsync(
            Path.Combine(root, "turninlay-dev-sidecar.stamp.json"),
            new byte[TurnInlayRuntimeSidecarResolver.MaxStampBytes + 1]);

        var error = Assert.Throws<InvalidOperationException>(() => VerifiedSidecarLaunchTicket.Create(
            asset,
            executablePath,
            TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
            GetExecutableSha256(executablePath)));

        Assert.Contains("safe size limit", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(markerPath));
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task LinuxLaunchTicketRejectsWrongExecutableHashWithoutExecutingCandidate()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        Assert.True(TurnInlayRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));
        var executablePath = Path.Combine(root, asset.ExecutableName);
        var markerPath = Path.Combine(root, "wrong-hash-executed.txt");
        await WriteExecutableAsync(executablePath, "#!/bin/sh\nprintf 'executed' > '" + markerPath.Replace("'", "'\\''", StringComparison.Ordinal) + "'\n");
        await WriteStampAsync(executablePath, asset, executableHash: new string('0', 64));

        var error = Assert.Throws<InvalidOperationException>(() => VerifiedSidecarLaunchTicket.Create(
            asset,
            executablePath,
            TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
            GetExecutableSha256(executablePath)));

        Assert.Contains("does not match", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(markerPath));
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task LinuxLaunchTicketCanBeConsumedOnlyOnce()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        Assert.True(TurnInlayRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));
        var executablePath = Path.Combine(root, asset.ExecutableName);
        await WriteExecutableAsync(executablePath, "#!/bin/sh\nexit 0\n");
        await WriteStampAsync(executablePath, asset);
        using var ticket = VerifiedSidecarLaunchTicket.Create(
            asset,
            executablePath,
            TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
            GetExecutableSha256(executablePath));

        var applicationName = ticket.ConsumeApplicationName();
        var error = Assert.Throws<InvalidOperationException>(ticket.ConsumeApplicationName);

        Assert.StartsWith("/proc/self/fd/", applicationName, StringComparison.Ordinal);
        Assert.Contains("only once", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task LinuxLaunchTicketRejectsIncompleteBuildIdentityAndConflictingHashes()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        Assert.True(TurnInlayRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));
        var executablePath = Path.Combine(root, asset.ExecutableName);
        await WriteExecutableAsync(executablePath, "#!/bin/sh\nexit 0\n");
        var executableHash = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(executablePath)));
        var stampPath = Path.Combine(root, "turninlay-dev-sidecar.stamp.json");
        await File.WriteAllTextAsync(stampPath, JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            identity = new
            {
                devVersion = TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
                runtimeIdentifier = asset.RuntimeIdentifier,
                parentGitlink = TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
                upstreamCommit = TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
                executableName = asset.ExecutableName,
            },
            appLocal = new { executableSha256 = executableHash },
        }));

        var incomplete = Assert.Throws<InvalidOperationException>(() => VerifiedSidecarLaunchTicket.Create(
            asset,
            executablePath,
            TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
            GetExecutableSha256(executablePath)));
        Assert.Contains("build identity", incomplete.Message, StringComparison.OrdinalIgnoreCase);

        using var complete = JsonDocument.Parse(CreateCompleteStampJson(asset, executableHash));
        var completeRoot = JsonSerializer.Deserialize<Dictionary<string, object?>>(complete.RootElement.GetRawText())!;
        completeRoot["cache"] = new
        {
            version = TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
            executableSha256 = new string('0', 64),
        };
        await File.WriteAllTextAsync(stampPath, JsonSerializer.Serialize(completeRoot));

        var conflict = Assert.Throws<InvalidOperationException>(() => VerifiedSidecarLaunchTicket.Create(
            asset,
            executablePath,
            TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
            GetExecutableSha256(executablePath)));
        Assert.Contains("conflicting", conflict.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task WriteExecutableAsync(string path, string content)
    {
        if (!OperatingSystem.IsLinux())
        {
            throw new PlatformNotSupportedException();
        }

        await File.WriteAllTextAsync(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private static string GetExecutableSha256(string path) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    private static async Task WriteStampAsync(
        string executablePath,
        TurnInlayRuntimeSidecarAsset asset,
        string? executableHash = null)
    {
        executableHash ??= Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(executablePath)));
        await File.WriteAllTextAsync(
            Path.Combine(Path.GetDirectoryName(executablePath)!, "turninlay-dev-sidecar.stamp.json"),
            CreateCompleteStampJson(asset, executableHash));
    }

    private static Task WriteAuthorityAsync(string authorityRoot, TurnInlayRuntimeSidecarAsset asset, string executableHash)
    {
        return File.WriteAllTextAsync(
            Path.Combine(
                authorityRoot,
                TurnInlayRuntimeSidecarResolver.DevSidecarAuthorityFilePrefix
                + asset.RuntimeIdentifier
                + TurnInlayRuntimeSidecarResolver.DevSidecarAuthorityFileSuffix),
            JsonSerializer.Serialize(new
            {
                schemaVersion = 1,
                devVersion = TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
                runtimeIdentifier = asset.RuntimeIdentifier,
                sourceCommit = TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
                executableSha256 = executableHash,
            }));
    }

    private static string CreateCompleteStampJson(TurnInlayRuntimeSidecarAsset asset, string executableHash)
    {
        var sha = new string('A', 64);
        var identity = new
        {
            schemaVersion = 1,
            devVersion = TurnInlayRuntimeSidecarResolver.ExpectedCustomDevVersion,
            runtimeIdentifier = asset.RuntimeIdentifier,
            configuration = "Release",
            parentGitlink = TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
            upstreamCommit = TurnInlayRuntimeSidecarResolver.ExpectedForkSourceCommit,
            upstreamPackageVersion = "1.18.13",
            distName = "cli-linux-x64",
            executableName = asset.ExecutableName,
            installCommand = "bun install --frozen-lockfile",
            buildCommand = "bun run build",
            normalization = new
            {
                schemaVersion = 1,
                sourceLockSha256 = sha,
                planFingerprint = sha,
                normalizerSourceSha256 = sha,
                pins = Array.Empty<object>(),
                sourceManifests = Array.Empty<object>(),
                changedFiles = Array.Empty<object>(),
            },
            inputs = new
            {
                rootPackageJsonSha256 = sha,
                cliPackageJsonSha256 = sha,
                bunLockSha256 = sha,
                upstreamBuildScriptSha256 = sha,
                ensureScriptSha256 = sha,
                ensureToolProjectSha256 = sha,
            },
        };
        var identityElement = JsonSerializer.Deserialize<JsonElement>(JsonSerializer.Serialize(identity));
        var identityHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(identityElement))));
        return JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            identityHash,
            identity = identityElement,
            appLocal = new { executableSha256 = executableHash },
        });
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
        catch
        {
        }
    }
}
