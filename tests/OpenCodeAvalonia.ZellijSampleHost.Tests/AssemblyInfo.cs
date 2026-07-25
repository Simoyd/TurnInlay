using OpenCodeAvalonia.Testing;

[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true, MaxParallelThreads = 1)]

namespace OpenCodeAvalonia.ZellijSampleHost.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ZellijHeadlessCollection : ICollectionFixture<ZellijHeadlessFixture>
{
    public const string Name = "Zellij headless";
}

public sealed class ZellijHeadlessFixture : IDisposable
{
    internal SharedHeadlessTestSession Headless { get; } = new(typeof(HeadlessZellijSampleHostTestApp));

    public void Dispose() => Headless.Dispose();
}
