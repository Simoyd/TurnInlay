using OpenCodeAvalonia.Testing;

[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true, MaxParallelThreads = 1)]

namespace OpenCodeAvalonia.Runtime.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class RuntimeHeadlessCollection : ICollectionFixture<RuntimeHeadlessFixture>
{
    public const string Name = "Runtime headless";
}

public sealed class RuntimeHeadlessFixture : IDisposable
{
    internal SharedHeadlessTestSession Headless { get; } = new(typeof(HeadlessTestApp));

    public void Dispose() => Headless.Dispose();
}
