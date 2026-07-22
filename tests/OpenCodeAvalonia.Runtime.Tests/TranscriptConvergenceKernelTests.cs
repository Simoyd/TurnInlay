using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class TranscriptConvergenceKernelTests
{
    [Fact]
    public void AdjacentCompletePartUpdatesCoalesceByIdentityWithoutInspectingPayload()
    {
        var facts = new[]
        {
            TranscriptEventFact.PartUpdated("s", "m", "p", "running"),
            TranscriptEventFact.PartUpdated("s", "m", "p", "completed"),
        };

        var result = TranscriptEventCoalescer.Coalesce(facts);

        var fact = Assert.Single(result);
        Assert.Equal("completed", fact.Value);
    }

    [Fact]
    public void RetainedInterveningFactBreaksCompleteUpdateAdjacency()
    {
        var facts = new[]
        {
            TranscriptEventFact.PartUpdated("s", "m", "p", "one"),
            TranscriptEventFact.CatalogInvalidated("s"),
            TranscriptEventFact.PartUpdated("s", "m", "p", "two"),
        };

        Assert.Equal(3, TranscriptEventCoalescer.Coalesce(facts).Count);
    }

    [Fact]
    public void AdjacentCompatibleTextDeltasConcatenateByFullIdentityAndField()
    {
        var facts = new[]
        {
            TranscriptEventFact.PartDelta("d", "s", "m", "p", "text", "a"),
            TranscriptEventFact.PartDelta("d", "s", "m", "p", "text", "b"),
        };

        var fact = Assert.Single(TranscriptEventCoalescer.Coalesce(facts));
        Assert.Equal("ab", fact.Value);
    }

    [Fact]
    public void StaleFetchCannotOverwriteEventTouchedValuesAndRetainedParentSurvivesOmission()
    {
        var kernel = NewKernel();
        kernel.ApplyMessage("m", "old");
        var acquisition = kernel.BeginAcquisition(1, TranscriptAcquisitionScope.Baseline("s"));
        kernel.ApplyMessage("m", "event");
        kernel.ApplyPart("m", "p", "event-part");

        acquisition.InstallPage(
            [new("m", "http"), new("adjacent", "adjacent-http")],
            [new("m", "p", "http-part")],
            complete: true);

        Assert.Equal("event", kernel.Messages["m"]);
        Assert.Equal("event-part", kernel.Parts[new("m", "p")]);
        Assert.Equal("adjacent-http", kernel.Messages["adjacent"]);
    }

    [Fact]
    public void MessageRemovalTombstoneWinsAndLateChildCannotResurrectParent()
    {
        var kernel = NewKernel();
        kernel.ApplyMessage("m", "old");
        kernel.ApplyPart("m", "p", "old-part");
        var acquisition = kernel.BeginAcquisition(1, TranscriptAcquisitionScope.ExactMessage("s", "m"));

        kernel.RemoveMessage("m");
        Assert.False(kernel.ApplyPart("m", "late", "late-part"));
        acquisition.InstallPage([new("m", "stale")], [new("m", "p", "stale-part")], complete: true);

        Assert.DoesNotContain("m", kernel.Messages.Keys);
        Assert.Empty(kernel.Parts);
    }

    [Fact]
    public void ExplicitMessageAndPartUpdatesReaddOnlyTheirOwnIdentities()
    {
        var kernel = NewKernel();
        kernel.ApplyMessage("m", "old");
        kernel.ApplyPart("m", "old-part", "old");
        var acquisition = kernel.BeginAcquisition(1, TranscriptAcquisitionScope.ExactMessage("s", "m"));
        kernel.RemoveMessage("m");
        kernel.ApplyMessage("m", "new");
        kernel.ApplyPart("m", "new-part", "new");
        acquisition.InstallPage([new("m", "stale")], [new("m", "old-part", "stale")], complete: true);

        Assert.Equal("new", kernel.Messages["m"]);
        Assert.Equal("new", kernel.Parts[new("m", "new-part")]);
        Assert.DoesNotContain(new TranscriptPartKey("m", "old-part"), kernel.Parts.Keys);
    }

    [Fact]
    public void MissingParentPartLivesOnlyForActiveAcquisitionAndPromotesWhenParentArrives()
    {
        var kernel = NewKernel();
        Assert.False(kernel.ApplyPart("missing", "outside", "drop"));
        var acquisition = kernel.BeginAcquisition(1, TranscriptAcquisitionScope.Baseline("s"));
        Assert.True(kernel.ApplyPart("m", "p", "orphan"));
        Assert.DoesNotContain(new TranscriptPartKey("m", "p"), kernel.Parts.Keys);

        kernel.ApplyMessage("m", "parent");
        Assert.Equal("orphan", kernel.Parts[new("m", "p")]);
        acquisition.Complete();
        Assert.False(kernel.HasActiveAcquisition);
    }

    [Fact]
    public void UnresolvedLoadOwnedOrphansRetireWithAcquisition()
    {
        var kernel = NewKernel();
        var acquisition = kernel.BeginAcquisition(1, TranscriptAcquisitionScope.Baseline("s"));
        kernel.ApplyPart("m", "p", "orphan");
        acquisition.Fail();

        kernel.ApplyMessage("m", "later");
        Assert.DoesNotContain(new TranscriptPartKey("m", "p"), kernel.Parts.Keys);
    }

    [Fact]
    public void OneActiveAcquisitionJoinsEquivalentAndRejectsDistinctWithoutQueue()
    {
        var coordinator = new TranscriptAcquisitionCoordinator();
        var baseline = TranscriptAcquisitionScope.Baseline("s");
        var first = coordinator.TryBegin(1, baseline);
        var joined = coordinator.TryBegin(1, baseline);
        var distinct = coordinator.TryBegin(1, TranscriptAcquisitionScope.Region("s", "marker"));

        Assert.True(first.Started);
        Assert.True(joined.Joined);
        Assert.False(distinct.Started);
        Assert.False(distinct.Joined);
        Assert.Equal(1, coordinator.StartCount);
        first.Lease!.Dispose();
    }

    [Fact]
    public void CatalogDirtyHasPriorityAfterCurrentAcquisitionSettles()
    {
        var coordinator = new TranscriptAcquisitionCoordinator();
        using var active = coordinator.TryBegin(1, TranscriptAcquisitionScope.Region("s", "old")).Lease!;
        coordinator.MarkCatalogDirty();
        coordinator.SelectRegion("new");

        Assert.Equal(TranscriptAcquisitionPriority.CatalogRefresh, coordinator.NextPriority);
    }

    [Theory]
    [InlineData("load failed")]
    [InlineData("Network connection was lost")]
    [InlineData("ECONNRESET")]
    [InlineData("socket hang up")]
    public void RetryClassifierAllowsOnlyNamedTransientGetFailures(string message)
    {
        Assert.True(TranscriptGetRetryPolicy.IsTransient(new HttpRequestException(message)));
        Assert.False(TranscriptGetRetryPolicy.ShouldRetry(HttpMethod.Post, new HttpRequestException(message), 1));
        Assert.True(TranscriptGetRetryPolicy.ShouldRetry(HttpMethod.Get, new HttpRequestException(message), 1));
        Assert.False(TranscriptGetRetryPolicy.ShouldRetry(HttpMethod.Get, new HttpRequestException(message), 3));
    }

    [Fact]
    public void RetryScheduleIsThreeAttemptsInsideOneAggregateDeadline()
    {
        Assert.Equal([TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(1)], TranscriptGetRetryPolicy.Delays);
        Assert.Equal(3, TranscriptGetRetryPolicy.MaximumAttempts);
        Assert.Equal(TimeSpan.FromSeconds(30), TranscriptGetRetryPolicy.AggregateDeadline);
    }

    [Fact]
    public void OwnerGenerationRetirementRejectsLateInstall()
    {
        var kernel = NewKernel();
        var acquisition = kernel.BeginAcquisition(1, TranscriptAcquisitionScope.Baseline("s"));
        kernel.RetireOwner(2);

        Assert.Throws<OperationCanceledException>(() =>
            acquisition.InstallPage([new("m", "late")], [], complete: true));
        Assert.Empty(kernel.Messages);
    }

    [Fact]
    public void HeldEventAfterHttpCaughtUpDoesNotDuplicateDelta()
    {
        var kernel = NewKernel();
        kernel.ApplyMessage("m", "message");
        kernel.ApplyPart("m", "p", "a");
        var acquisition = kernel.BeginAcquisition(1, TranscriptAcquisitionScope.Baseline("s"));

        acquisition.InstallPage([new("m", "message")], [new("m", "p", "ab")], complete: false);
        kernel.ApplyTextDelta("m", "p", "b");
        acquisition.Complete();

        Assert.Equal("ab", kernel.Parts[new("m", "p")]);
    }


    [Fact]
    public void SelectedEventProjectionUsesFixedSelectorAndExactAcknowledgement()
    {
        var path = OpenCodeSelectedEventProjection.AddToPath("/event?sessionID=s");
        Assert.Equal("/event?sessionID=s&oca_event_projection=transcript-history-v1", path);
        using var accepted = new HttpResponseMessage();
        accepted.Headers.Add(OpenCodeSelectedEventProjection.AcknowledgementHeaderName, OpenCodeSelectedEventProjection.Selector);
        OpenCodeSelectedEventProjection.RequireAcknowledgement(accepted);

        using var missing = new HttpResponseMessage();
        Assert.Throws<InvalidDataException>(() => OpenCodeSelectedEventProjection.RequireAcknowledgement(missing));
        using var wrong = new HttpResponseMessage();
        wrong.Headers.Add(OpenCodeSelectedEventProjection.AcknowledgementHeaderName, "unknown");
        Assert.Throws<InvalidDataException>(() => OpenCodeSelectedEventProjection.RequireAcknowledgement(wrong));
    }

    private static TranscriptConvergenceKernel<string, string> NewKernel() =>
        new(static (value, delta) => value.EndsWith(delta, StringComparison.Ordinal) ? value : value + delta);
}
