using System.Text;

namespace TurnInlay.Runtime.Tests;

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
        var stamp = new byte[TurnInlayRuntimeSidecarResolver.MaxStampBytes];
        var envelope = "__TURNINLAY_STAMP_PRESENT__\r\n"
            + Convert.ToBase64String(stamp)
            + "\r\n__TURNINLAY_SHA256__\r\n"
            + new string('A', 64)
            + "\r\n";
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(envelope), writable: false);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        var retained = await new BoundedProcessOutput(TurnInlayManagedWslProcessCommandRunner.MaximumStandardOutputCharacters)
            .ReadAsync(reader, CancellationToken.None);

        Assert.True(TurnInlayManagedWslProcessCommandRunner.MaximumStandardOutputCharacters > 64 * 1024);
        Assert.Equal(
            TurnInlayManagedWslProcessCommandRunner.MaximumProvenanceEnvelopeCharacters,
            TurnInlayManagedWslProcessCommandRunner.MaximumStandardOutputCharacters
            - BoundedProcessOutput.TruncationReservationCharacters);
        Assert.Equal(envelope.Length, TurnInlayManagedWslProcessCommandRunner.MaximumProvenanceEnvelopeCharacters);
        Assert.DoesNotContain("[process output truncated]", retained, StringComparison.Ordinal);
        Assert.EndsWith(new string('A', 64), retained, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ManagedWslStandardOutputAndErrorUseIndependentBudgets()
    {
        var output = new string('O', TurnInlayManagedWslProcessCommandRunner.MaximumProvenanceEnvelopeCharacters);
        var error = new string('E', TurnInlayManagedWslProcessCommandRunner.MaximumStandardErrorCharacters + 1);
        await using var outputStream = new MemoryStream(Encoding.UTF8.GetBytes(output), writable: false);
        await using var errorStream = new MemoryStream(Encoding.UTF8.GetBytes(error), writable: false);
        using var outputReader = new StreamReader(outputStream, Encoding.UTF8);
        using var errorReader = new StreamReader(errorStream, Encoding.UTF8);

        var retained = await Task.WhenAll(
            new BoundedProcessOutput(TurnInlayManagedWslProcessCommandRunner.MaximumStandardOutputCharacters)
                .ReadAsync(outputReader, CancellationToken.None),
            new BoundedProcessOutput(TurnInlayManagedWslProcessCommandRunner.MaximumStandardErrorCharacters)
                .ReadAsync(errorReader, CancellationToken.None));

        Assert.Equal(output, retained[0]);
        Assert.DoesNotContain("[process output truncated]", retained[0], StringComparison.Ordinal);
        Assert.Contains("[process output truncated]", retained[1], StringComparison.Ordinal);
    }

    private static MemoryStream CreateReaderStream(char value, int count)
    {
        return new MemoryStream(Encoding.UTF8.GetBytes(new string(value, count)), writable: false);
    }
}
