using System.Diagnostics;
using System.Runtime.InteropServices;
using TurnInlay.Runtime;

namespace TurnInlay.Runtime.Tests;

internal sealed record BoundedTestProcessResult(int ExitCode, string StandardOutput, string StandardError);

internal static class BoundedTestProcess
{
    private const int SigKill = 9;
    private const int NoSuchProcess = 3;
    private static readonly TimeSpan KillDrainTimeout = TimeSpan.FromSeconds(5);

    public static async Task<BoundedTestProcessResult> RunAsync(
        ProcessStartInfo startInfo,
        TimeSpan timeout,
        string operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        if (startInfo.UseShellExecute)
        {
            throw new ArgumentException("Bounded test processes require UseShellExecute=false so the owned process tree and streams can be supervised.", nameof(startInfo));
        }

        if (OperatingSystem.IsWindows())
        {
            return await RunWindowsJobContainedAsync(startInfo, timeout, operation, cancellationToken).ConfigureAwait(false);
        }

        var ownsLinuxProcessGroup = PrepareOwnedProcessGroup(startInfo);
        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Unable to start {operation}.");
        var standardOutput = startInfo.RedirectStandardOutput
            ? process.StandardOutput.ReadToEndAsync()
            : Task.FromResult(string.Empty);
        var standardError = startInfo.RedirectStandardError
            ? process.StandardError.ReadToEndAsync()
            : Task.FromResult(string.Empty);
        var processExit = process.WaitForExitAsync(CancellationToken.None);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            await Task.WhenAll(processExit, standardOutput, standardError)
                .WaitAsync(deadline.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException exception)
        {
            var cleanupFailure = await KillAndDrainAsync(
                process,
                processExit,
                standardOutput,
                standardError,
                ownsLinuxProcessGroup ? process.Id : null).ConfigureAwait(false);
            var cleanup = cleanupFailure is null
                ? "the owned process tree was killed and drained"
                : $"owned process-tree cleanup failed: {cleanupFailure}";
            if (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException($"{operation} was canceled; {cleanup}.", exception, cancellationToken);
            }

            throw new TimeoutException($"{operation} did not complete process exit and redirected-stream EOF within {timeout}; {cleanup}.", exception);
        }

        return new BoundedTestProcessResult(
            process.ExitCode,
            await standardOutput.ConfigureAwait(false),
            await standardError.ConfigureAwait(false));
    }


    private static async Task<BoundedTestProcessResult> RunWindowsJobContainedAsync(
        ProcessStartInfo startInfo,
        TimeSpan timeout,
        string operation,
        CancellationToken cancellationToken)
    {
        if (!startInfo.RedirectStandardOutput || !startInfo.RedirectStandardError || startInfo.RedirectStandardInput)
        {
            throw new ArgumentException(
                "Windows bounded test processes reuse runtime Job Object containment and require redirected output/error with no redirected input.",
                nameof(startInfo));
        }

        await using var process = WindowsJobContainedProcessHandle.Start(startInfo, operation);
        var standardOutput = process.StandardOutput.ReadToEndAsync();
        var standardError = process.StandardError.ReadToEndAsync();
        var processExit = process.WaitForExitAsync(CancellationToken.None);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            await Task.WhenAll(processExit, standardOutput, standardError)
                .WaitAsync(deadline.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException exception)
        {
            var cleanupFailure = await KillAndDrainWindowsJobAsync(process, processExit, standardOutput, standardError).ConfigureAwait(false);
            var cleanup = cleanupFailure is null
                ? "the owned Windows Job Object was terminated and drained"
                : $"owned Windows Job Object cleanup failed: {cleanupFailure}";
            if (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException($"{operation} was canceled; {cleanup}.", exception, cancellationToken);
            }

            throw new TimeoutException($"{operation} did not complete process exit and redirected-stream EOF within {timeout}; {cleanup}.", exception);
        }

        return new BoundedTestProcessResult(
            process.ExitCode ?? throw new InvalidOperationException($"{operation} completed without a direct-parent exit code."),
            await standardOutput.ConfigureAwait(false),
            await standardError.ConfigureAwait(false));
    }

    private static async Task<string?> KillAndDrainWindowsJobAsync(
        ITurnInlayManagedSidecarProcessHandle process,
        Task processExit,
        Task standardOutput,
        Task standardError)
    {
        var failures = new List<string>();
        try
        {
            // Always terminate the retained Job Object. The direct parent may already have exited
            // while a descendant still owns inherited output/error pipe handles.
            process.Kill();
        }
        catch (Exception exception)
        {
            failures.Add($"job termination {exception.GetType().Name}: {exception.Message}");
        }

        try
        {
            await Task.WhenAll(processExit, standardOutput, standardError)
                .WaitAsync(KillDrainTimeout)
                .ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            failures.Add($"reap/drain {exception.GetType().Name}: {exception.Message}");
        }

        if (!processExit.IsCompleted)
        {
            failures.Add("direct-parent exit remained incomplete");
        }

        if (!standardOutput.IsCompleted || !standardError.IsCompleted)
        {
            failures.Add("redirected stream EOF remained incomplete");
        }

        return failures.Count == 0 ? null : string.Join("; ", failures);
    }

    private static bool PrepareOwnedProcessGroup(ProcessStartInfo startInfo)
    {
        if (!OperatingSystem.IsLinux())
        {
            return false;
        }

        if (string.Equals(Path.GetFileName(startInfo.FileName), "setsid", StringComparison.Ordinal))
        {
            return true;
        }

        if (!string.IsNullOrEmpty(startInfo.Arguments))
        {
            throw new ArgumentException("Linux bounded test processes must use ProcessStartInfo.ArgumentList so setsid ownership preserves argument boundaries.", nameof(startInfo));
        }

        var setsidPath = new[] { "/usr/bin/setsid", "/bin/setsid" }.FirstOrDefault(File.Exists)
            ?? throw new PlatformNotSupportedException("Linux bounded test processes require setsid to own and terminate descendants after the direct child exits.");
        var command = startInfo.FileName;
        var arguments = startInfo.ArgumentList.ToArray();
        startInfo.FileName = setsidPath;
        startInfo.ArgumentList.Clear();
        startInfo.ArgumentList.Add(command);
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return true;
    }

    private static async Task<string?> KillAndDrainAsync(
        Process process,
        Task processExit,
        Task standardOutput,
        Task standardError,
        int? linuxProcessGroupId)
    {
        var failures = new List<string>();
        try
        {
            if (linuxProcessGroupId is { } processGroupId)
            {
                if (kill(-processGroupId, SigKill) != 0 && Marshal.GetLastPInvokeError() != NoSuchProcess)
                {
                    failures.Add($"killpg errno={Marshal.GetLastPInvokeError()}");
                }
            }
            else if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception exception)
        {
            failures.Add($"kill {exception.GetType().Name}: {exception.Message}");
        }

        try
        {
            await Task.WhenAll(processExit, standardOutput, standardError)
                .WaitAsync(KillDrainTimeout)
                .ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            failures.Add($"reap/drain {exception.GetType().Name}: {exception.Message}");
        }

        if (!processExit.IsCompleted)
        {
            failures.Add("process exit remained incomplete");
        }

        if (!standardOutput.IsCompleted || !standardError.IsCompleted)
        {
            failures.Add("redirected stream EOF remained incomplete");
        }

        return failures.Count == 0 ? null : string.Join("; ", failures);
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int kill(int processId, int signal);
}

public sealed class BoundedTestProcessTests
{
    [Fact]
    public async Task ParentExitWithInheritedPipesTimesOutAndKillsDescendant()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        var root = Path.Combine(Path.GetTempPath(), "turninlay-bounded-process-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var processIdPath = Path.Combine(root, "child-pid");
        try
        {
            var startInfo = CreateShellStartInfo("""sleep 30 & child=$!; printf '%s\n' $child > "$1"; exit 0""", processIdPath);

            var exception = await Assert.ThrowsAsync<TimeoutException>(() =>
                BoundedTestProcess.RunAsync(startInfo, TimeSpan.FromMilliseconds(500), "inherited-pipe EOF proof"));

            Assert.Contains("process exit and redirected-stream EOF", exception.Message, StringComparison.Ordinal);
            Assert.Contains("owned process tree was killed and drained", exception.Message, StringComparison.Ordinal);
            var processId = int.Parse((await File.ReadAllTextAsync(processIdPath)).Trim(), System.Globalization.CultureInfo.InvariantCulture);
            await AssertProcessExitedAsync(processId);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task TimeoutKillsAndDrainsOwnedProcessTree()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        var root = Path.Combine(Path.GetTempPath(), "turninlay-bounded-process-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var processIdsPath = Path.Combine(root, "process-ids");
        try
        {
            var startInfo = CreateShellStartInfo("""trap '' TERM; sleep 30 & child=$!; printf '%s %s\n' $$ $child > "$1"; wait $child""", processIdsPath);

            var exception = await Assert.ThrowsAsync<TimeoutException>(() =>
                BoundedTestProcess.RunAsync(startInfo, TimeSpan.FromMilliseconds(500), "bounded process timeout proof"));

            Assert.Contains("owned process tree was killed and drained", exception.Message, StringComparison.Ordinal);
            var processIds = (await File.ReadAllTextAsync(processIdsPath)).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            Assert.Equal(2, processIds.Length);
            foreach (var processId in processIds.Select(value => int.Parse(value, System.Globalization.CultureInfo.InvariantCulture)))
            {
                await AssertProcessExitedAsync(processId);
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task CallerCancellationPreservesCancellationAndKillsOwnedProcessTree()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        var root = Path.Combine(Path.GetTempPath(), "turninlay-bounded-process-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var processIdsPath = Path.Combine(root, "process-ids");
        try
        {
            var startInfo = CreateShellStartInfo("""sleep 30 & child=$!; printf '%s %s\n' $$ $child > "$1"; wait $child""", processIdsPath);
            using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));

            var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                BoundedTestProcess.RunAsync(startInfo, TimeSpan.FromSeconds(10), "bounded process cancellation proof", cancellation.Token));

            Assert.Equal(cancellation.Token, exception.CancellationToken);
            Assert.Contains("was canceled", exception.Message, StringComparison.Ordinal);
            Assert.Contains("owned process tree was killed and drained", exception.Message, StringComparison.Ordinal);
            var processIds = (await File.ReadAllTextAsync(processIdsPath)).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            Assert.Equal(2, processIds.Length);
            foreach (var processId in processIds.Select(value => int.Parse(value, System.Globalization.CultureInfo.InvariantCulture)))
            {
                await AssertProcessExitedAsync(processId);
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }


    [Fact]
    public async Task AggregateDeadlineNamesCurrentStageAndCleansProcessBeforeHostDeadline()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        var root = Path.Combine(Path.GetTempPath(), "turninlay-aggregate-deadline-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var processIdPath = Path.Combine(root, "process-id");
        try
        {
            using var deadline = new TestAggregateDeadline("nested MSBuild aggregate proof", TimeSpan.FromMilliseconds(500));
            var startInfo = CreateShellStartInfo("""printf '%s\n' $$ > "$1"; sleep 30""", processIdPath);

            var exception = await Assert.ThrowsAsync<TimeoutException>(() => deadline.RunStageAsync(
                "nested-msbuild case 2",
                token => BoundedTestProcess.RunAsync(
                    startInfo,
                    deadline.Remaining("nested-msbuild case 2", TimeSpan.FromSeconds(5)),
                    "nested-msbuild case 2",
                    token)));

            Assert.Contains("aggregate deadline", exception.Message, StringComparison.Ordinal);
            Assert.Contains("nested-msbuild case 2", exception.Message, StringComparison.Ordinal);
            var processId = int.Parse((await File.ReadAllTextAsync(processIdPath)).Trim(), System.Globalization.CultureInfo.InvariantCulture);
            await AssertProcessExitedAsync(processId);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task WindowsParentExitWithInheritedPipesTimesOutAndTerminatesRetainedJob()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var startInfo = new ProcessStartInfo("cmd.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("/d");
        startInfo.ArgumentList.Add("/s");
        startInfo.ArgumentList.Add("/c");
        startInfo.ArgumentList.Add("""start "" /b cmd.exe /d /s /c "ping -n 31 127.0.0.1 >nul" & exit /b 0""");

        var exception = await Assert.ThrowsAsync<TimeoutException>(() =>
            BoundedTestProcess.RunAsync(startInfo, TimeSpan.FromMilliseconds(500), "Windows inherited-pipe EOF proof"));

        Assert.Contains("owned Windows Job Object was terminated and drained", exception.Message, StringComparison.Ordinal);
    }

    private static ProcessStartInfo CreateShellStartInfo(string command, string processIdsPath)
    {
        var startInfo = new ProcessStartInfo("/bin/sh")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add(command);
        startInfo.ArgumentList.Add("turninlay-bounded-process-test");
        startInfo.ArgumentList.Add(processIdsPath);
        return startInfo;
    }

    private static async Task AssertProcessExitedAsync(int processId)
    {
        var deadline = Stopwatch.StartNew();
        while (Directory.Exists($"/proc/{processId}") && deadline.Elapsed < TimeSpan.FromSeconds(5))
        {
            await Task.Delay(20);
        }

        Assert.False(Directory.Exists($"/proc/{processId}"), $"Process {processId} survived bounded cleanup.");
    }
}
