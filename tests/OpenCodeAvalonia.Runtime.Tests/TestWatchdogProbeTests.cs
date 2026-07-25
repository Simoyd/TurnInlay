namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class TestWatchdogProbeTests
{
    [Fact]
    public async Task ExplicitWatchdogProbeExceedsPerTestDeadline()
    {
        if (!string.Equals(
            Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENABLE_WATCHDOG_PROBE"),
            "1",
            StringComparison.Ordinal))
        {
            return;
        }

        await Task.Delay(Timeout.InfiniteTimeSpan);
    }
}
