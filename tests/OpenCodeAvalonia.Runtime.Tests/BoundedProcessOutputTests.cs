using System.Text;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class BoundedProcessOutputTests
{
    [Fact]
    public async Task ConcurrentReadersDrainStreamsAndRetainOneCombinedBound()
    {
        const int maximumCharacters = 1024;
        await using var standardOutput = CreateReaderStream('O', 32 * 1024);
        await using var standardError = CreateReaderStream('E', 32 * 1024);
        using var outputReader = new StreamReader(standardOutput, Encoding.UTF8);
        using var errorReader = new StreamReader(standardError, Encoding.UTF8);
        var bounded = new BoundedProcessOutput(maximumCharacters);

        var outputTask = bounded.ReadAsync(outputReader, CancellationToken.None);
        var errorTask = bounded.ReadAsync(errorReader, CancellationToken.None);
        var retained = await Task.WhenAll(outputTask, errorTask);

        Assert.True(retained.Sum(static value => value.Length) <= maximumCharacters);
        Assert.Contains(retained, static value => value.Contains("[process output truncated]", StringComparison.Ordinal));
        Assert.All(retained, static value => Assert.DoesNotContain(new string('O', 2048), value, StringComparison.Ordinal));
        Assert.All(retained, static value => Assert.DoesNotContain(new string('E', 2048), value, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ManagedWslStandardOutputBudgetRetainsMaximumProvenanceEnvelope()
    {
        var stamp = new byte[OpenCodeRuntimeSidecarResolver.MaxStampBytes];
        var envelope = "__OCA_STAMP_PRESENT__\n"
            + Convert.ToBase64String(stamp)
            + "\n__OCA_SHA256__\n"
            + new string('A', 64)
            + "\n";
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(envelope), writable: false);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        var retained = await new BoundedProcessOutput(OpenCodeManagedWslProcessCommandRunner.MaximumStandardOutputCharacters)
            .ReadAsync(reader, CancellationToken.None);

        Assert.True(OpenCodeManagedWslProcessCommandRunner.MaximumStandardOutputCharacters > 64 * 1024);
        Assert.DoesNotContain("[process output truncated]", retained, StringComparison.Ordinal);
        Assert.EndsWith(new string('A', 64), retained, StringComparison.Ordinal);
    }

    private static MemoryStream CreateReaderStream(char value, int count)
    {
        return new MemoryStream(Encoding.UTF8.GetBytes(new string(value, count)), writable: false);
    }
}
