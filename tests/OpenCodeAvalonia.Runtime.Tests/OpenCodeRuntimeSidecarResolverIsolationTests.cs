using System.Text;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class OpenCodeRuntimeSidecarResolverIsolationTests : IDisposable
{
    private readonly string root;

    public OpenCodeRuntimeSidecarResolverIsolationTests()
    {
        root = Path.Combine(Path.GetTempPath(), "OpenCodeAvalonia", "resolver-isolation-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
    }

    [Fact]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task ResolveFromRootRunsCurrentRidVersionProbeWithIsolatedEnvironment()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        Assert.True(OpenCodeRuntimeSidecarResolver.TryGetCurrentAsset(out var asset));
        var sidecarRoot = Path.Combine(root, "package");
        var executablePath = Path.Combine(sidecarRoot, "runtimes", asset.RuntimeIdentifier, "native", asset.ExecutableName);
        Directory.CreateDirectory(Path.GetDirectoryName(executablePath)!);
        var capturePath = Path.Combine(root, "version-env.txt");
        await File.WriteAllTextAsync(
            executablePath,
            "#!/bin/sh\n" +
            "{\n" +
            "printf 'HOME=%s\\n' \"$HOME\"\n" +
            "printf 'USERPROFILE=%s\\n' \"${USERPROFILE:-}\"\n" +
            "printf 'XDG_CONFIG_HOME=%s\\n' \"${XDG_CONFIG_HOME:-}\"\n" +
            "printf 'XDG_DATA_HOME=%s\\n' \"${XDG_DATA_HOME:-}\"\n" +
            "printf 'XDG_CACHE_HOME=%s\\n' \"${XDG_CACHE_HOME:-}\"\n" +
            "printf 'XDG_STATE_HOME=%s\\n' \"${XDG_STATE_HOME:-}\"\n" +
            "printf 'OPENCODE_CONFIG_DIR=%s\\n' \"${OPENCODE_CONFIG_DIR:-}\"\n" +
            "printf 'OPENCODE_DB=%s\\n' \"${OPENCODE_DB:-}\"\n" +
            "printf 'OPENCODE_PLUGIN_META_FILE=%s\\n' \"${OPENCODE_PLUGIN_META_FILE:-}\"\n" +
            "printf 'OPENCODE_AVALONIA_ENVIRONMENT_ROOT=%s\\n' \"${OPENCODE_AVALONIA_ENVIRONMENT_ROOT:-}\"\n" +
            "printf 'OPENCODE_DISABLE_AUTOUPDATE=%s\\n' \"${OPENCODE_DISABLE_AUTOUPDATE:-}\"\n" +
            "printf 'OPENCODE_SHOULD_NOT_FLOW=%s\\n' \"${OPENCODE_SHOULD_NOT_FLOW:-unset}\"\n" +
            "} > '" + capturePath.Replace("'", "'\\''", StringComparison.Ordinal) + "'\n" +
            "printf '" + OpenCodeRuntimeSidecarResolver.ExpectedCustomReleaseVersion + "\\n'\n",
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)).ConfigureAwait(false);
        File.SetUnixFileMode(
            executablePath,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        var sidecarEnvironmentRoot = Path.Combine(root, "state", "sidecar-state");
        var original = Environment.GetEnvironmentVariable("OPENCODE_SHOULD_NOT_FLOW");
        try
        {
            Environment.SetEnvironmentVariable("OPENCODE_SHOULD_NOT_FLOW", "real-profile-value");

            var resolved = await OpenCodeRuntimeSidecarResolver.ResolveFromRootAsync(
                sidecarRoot,
                sidecarEnvironmentRoot,
                CancellationToken.None).ConfigureAwait(false);

            Assert.Equal(OpenCodeRuntimeSidecarResolver.ExpectedCustomReleaseVersion, resolved.Version);
        }
        finally
        {
            Environment.SetEnvironmentVariable("OPENCODE_SHOULD_NOT_FLOW", original);
        }

        var capture = await File.ReadAllTextAsync(capturePath).ConfigureAwait(false);
        Assert.Contains($"HOME={Path.Combine(sidecarEnvironmentRoot, "home")}", capture, StringComparison.Ordinal);
        Assert.Contains($"USERPROFILE={Path.Combine(sidecarEnvironmentRoot, "home")}", capture, StringComparison.Ordinal);
        Assert.Contains($"XDG_CONFIG_HOME={Path.Combine(sidecarEnvironmentRoot, "config")}", capture, StringComparison.Ordinal);
        Assert.Contains($"XDG_DATA_HOME={Path.Combine(sidecarEnvironmentRoot, "data")}", capture, StringComparison.Ordinal);
        Assert.Contains($"XDG_CACHE_HOME={Path.Combine(sidecarEnvironmentRoot, "cache")}", capture, StringComparison.Ordinal);
        Assert.Contains($"XDG_STATE_HOME={Path.Combine(sidecarEnvironmentRoot, "state")}", capture, StringComparison.Ordinal);
        Assert.Contains($"OPENCODE_CONFIG_DIR={Path.Combine(sidecarEnvironmentRoot, "config")}", capture, StringComparison.Ordinal);
        Assert.Contains($"OPENCODE_DB={Path.Combine(sidecarEnvironmentRoot, "data", "opencode.db")}", capture, StringComparison.Ordinal);
        Assert.Contains($"OPENCODE_PLUGIN_META_FILE={Path.Combine(sidecarEnvironmentRoot, "state", "plugin-meta.json")}", capture, StringComparison.Ordinal);
        Assert.Contains($"OPENCODE_AVALONIA_ENVIRONMENT_ROOT={sidecarEnvironmentRoot}", capture, StringComparison.Ordinal);
        Assert.Contains("OPENCODE_DISABLE_AUTOUPDATE=1", capture, StringComparison.Ordinal);
        Assert.Contains("OPENCODE_SHOULD_NOT_FLOW=unset", capture, StringComparison.Ordinal);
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
