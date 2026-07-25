using OpenCodeAvalonia.Testing;

[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true, MaxParallelThreads = 1)]

namespace OpenCodeAvalonia.DebugHost.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DebugHostHeadlessCollection : ICollectionFixture<DebugHostHeadlessFixture>
{
    public const string Name = "DebugHost headless";
}

public sealed class DebugHostHeadlessFixture : IDisposable
{
    internal SharedHeadlessTestSession Headless { get; } = new(typeof(HeadlessDebugHostTestApp));

    public void Dispose() => Headless.Dispose();
}
