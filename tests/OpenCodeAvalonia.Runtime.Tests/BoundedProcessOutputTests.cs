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

    private static MemoryStream CreateReaderStream(char value, int count)
    {
        return new MemoryStream(Encoding.UTF8.GetBytes(new string(value, count)), writable: false);
    }
}
