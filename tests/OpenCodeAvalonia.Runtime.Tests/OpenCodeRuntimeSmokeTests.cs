using System.Net;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class OpenCodeRuntimeSmokeTests
{
    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task SupportedPackagedRuntimeCanStartCreateStreamAndCancel()
    {
        var repoRoot = FindRepoRoot();
        var cacheRoot = CreateTemporaryDirectory();
        var poisonedPathDirectory = CreatePoisonedOpencodeDirectory();
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalCacheRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_CACHE_ROOT");
        var originalDevLaunch = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH");
        var originalAssetRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT");
        var originalUpstreamRoot = Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT");

        try
        {
            Environment.SetEnvironmentVariable("PATH", poisonedPathDirectory + Path.PathSeparator + RemoveGlobalNpmBin(originalPath));
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_CACHE_ROOT", cacheRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", "0");
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", null);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));

            Assert.True(OpenCodeRuntimeSidecarResolver.TryGetCurrentAsset(out var currentAsset), "The supported runtime smoke test requires the current RID to be in the locked matrix.");

            var configuration = new OpenCodeRuntimeConfiguration
            {
                WorkspacePath = repoRoot,
                PreferredModel = new OpenCodeModelSelection("opencode", "gpt-5-nano"),
            };

            await using var session = await OpenCodeRuntime.StartSessionAsync(configuration);
            var resolvedSidecar = await OpenCodeRuntimeSidecarResolver.ResolveAsync(CancellationToken.None);
            var changeCount = 0;
            var expectedCacheRoot = OperatingSystem.IsWindows()
                ? Path.GetFullPath(cacheRoot).ToUpperInvariant()
                : Path.GetFullPath(cacheRoot);
            var actualExecutablePath = OperatingSystem.IsWindows()
                ? resolvedSidecar.ExecutablePath.ToUpperInvariant()
                : resolvedSidecar.ExecutablePath;
            session.Changed += (_, _) => Interlocked.Increment(ref changeCount);

            Assert.True(string.IsNullOrWhiteSpace(session.SessionId));
            Assert.Equal(OpenCodeSessionState.Ready, session.State);
            Assert.Equal("Runtime ready", session.StatusText);
            Assert.Equal(currentAsset.RuntimeIdentifier, resolvedSidecar.Asset.RuntimeIdentifier);
            Assert.StartsWith(expectedCacheRoot, actualExecutablePath);
            Assert.False(
                resolvedSidecar.ExecutablePath.Contains(
                    Path.Combine("upstream", "opencode"),
                    StringComparison.OrdinalIgnoreCase));
            Assert.True(File.Exists(resolvedSidecar.ExecutablePath));

            await session.SubmitAsync("Reply with exactly READY.");

            Assert.False(string.IsNullOrWhiteSpace(session.SessionId));

            await WaitUntilAsync(
                () => session.State is OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForTool or OpenCodeSessionState.WaitingForApproval,
                TimeSpan.FromSeconds(30));

            await WaitUntilAsync(
                () => session.Messages.Any(message =>
                    message.Role == OpenCodeMessageRole.Assistant
                    && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => !string.IsNullOrWhiteSpace(part.Text))),
                TimeSpan.FromSeconds(90));

            await WaitUntilAsync(
                () => session.State == OpenCodeSessionState.Ready,
                TimeSpan.FromSeconds(30));

            await session.SubmitAsync("Count from 1 to 500 with one number per line.");

            await WaitUntilAsync(
                () => session.State is OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForTool or OpenCodeSessionState.WaitingForApproval,
                TimeSpan.FromSeconds(30));

            await session.CancelAsync();

            await WaitUntilAsync(
                () => session.State == OpenCodeSessionState.Ready,
                TimeSpan.FromSeconds(60));

            Assert.True(changeCount > 0);
            Assert.NotEmpty(session.Messages);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_CACHE_ROOT", originalCacheRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH", originalDevLaunch);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT", originalAssetRoot);
            Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_UPSTREAM_ROOT", originalUpstreamRoot);

            try
            {
                Directory.Delete(poisonedPathDirectory, recursive: true);
            }
            catch
            {
            }

            try
            {
                Directory.Delete(cacheRoot, recursive: true);
            }
            catch
            {
            }
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Risk", "RuntimeSidecar")]
    public async Task SupportedRidMatrixAssetsAreReachable()
    {
        using var client = new HttpClient();

        var checks = OpenCodeRuntimeSidecarResolver.SupportedRuntimeMatrix.Select(async asset =>
        {
            using var response = await client.GetAsync(
                OpenCodeRuntimeSidecarResolver.GetAssetDownloadUri(asset),
                HttpCompletionOption.ResponseHeadersRead);

            if (IsTransientAssetEndpointStatus(response.StatusCode))
            {
                return;
            }

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        });

        await Task.WhenAll(checks);
    }

    private static bool IsTransientAssetEndpointStatus(HttpStatusCode statusCode)
    {
        return statusCode is HttpStatusCode.RequestTimeout
               or HttpStatusCode.TooManyRequests
               or HttpStatusCode.BadGateway
               or HttpStatusCode.ServiceUnavailable
               or HttpStatusCode.GatewayTimeout;
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "OpenCodeAvalonia.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate the repository root.");
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "OpenCodeAvalonia", "runtime-smoke", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static string CreatePoisonedOpencodeDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "OpenCodeAvalonia", "poison-opencode", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var fileName = OperatingSystem.IsWindows() ? "opencode.cmd" : "opencode";
        var filePath = Path.Combine(directory, fileName);
        if (OperatingSystem.IsWindows())
        {
            File.WriteAllText(filePath, "@echo off\r\necho poisoned opencode\r\nexit /b 42\r\n");
        }
        else
        {
            File.WriteAllText(filePath, "#!/bin/sh\necho poisoned opencode\nexit 42\n");
            File.SetUnixFileMode(
                filePath,
                UnixFileMode.UserRead
                | UnixFileMode.UserWrite
                | UnixFileMode.UserExecute
                | UnixFileMode.GroupRead
                | UnixFileMode.GroupExecute
                | UnixFileMode.OtherRead
                | UnixFileMode.OtherExecute);
        }

        return directory;
    }

    private static string RemoveGlobalNpmBin(string? path)
    {
        var npmBin = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm");
        return string.Join(
            Path.PathSeparator,
            (path ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(segment => !string.Equals(segment, npmBin, StringComparison.OrdinalIgnoreCase)));
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (predicate())
            {
                return;
            }

            await Task.Delay(250);
        }

        Assert.True(predicate(), "Condition was not met before the timeout elapsed.");
    }
}
