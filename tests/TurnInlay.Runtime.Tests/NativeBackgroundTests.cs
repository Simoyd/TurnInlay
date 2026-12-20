using System.Text;
using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed partial class NativeChildTests
{
    private static void BackgroundChild(ChildFixture child, bool archive = true)
    {
        child.Origin["background"] = true;
        child.Receipt["origin"] = child.Origin.DeepClone();
        child.Tool["state"]!["metadata"]!["experimental"]!["subagent"] = child.Origin.DeepClone();
        child.Tool["state"]!["status"] = "completed";
        child.Wire.Background["subagents"] = new JsonArray(child.Receipt.DeepClone());
        if (archive) child.Wire.Transcript = NativeWire.Transcript();
        else child.SetTranscript();
    }

    [Theory]
    [InlineData("ambiguous")]
    [InlineData("malformed")]
    [InlineData("replaced")]
    public async Task BackgroundAuthorityDoesNotOverrideContradictoryVisibleSource(string defect)
    {
        using var child = new ChildFixture();
        BackgroundChild(child, false);
        if (defect == "ambiguous") child.Message["content"]!.AsArray().Add(child.Tool.DeepClone());
        else child.Tool["state"]!["metadata"]!["experimental"]!["subagent"]!["promptID"] = defect == "malformed" ? null : "msg_other";
        child.SetTranscript();
        await using var session = child.Wire.Session();
        await session.InitializeAsync();
        Assert.Empty(session.ChildTaskLifecycles);
        Assert.Null(session.RoutedPendingApproval);
    }

    [Fact]
    public async Task ArchivedBackgroundChildRoutesAtColdAttachAndAfterSelectionRetires()
    {
        using var child = new ChildFixture();
        BackgroundChild(child);
        await using var session = child.Wire.Session();
        await session.InitializeAsync();
        Assert.Empty(session.Messages);
        Assert.Equal(TurnInlaySessionState.Ready, session.State);
        Assert.Equal("per_child", session.RoutedPendingApproval?.RequestId);
        Assert.Equal(TurnInlayBackgroundActivityState.WaitingForApproval, Assert.Single(session.BackgroundActivities).State);
        session.AttachTranscriptPresentation(new object());
        await session.SelectCompactionRegionAsync(null);
        Assert.Equal("per_child", session.RoutedPendingApproval?.RequestId);
        Assert.Single(session.ChildTaskLifecycles);
    }

    [Fact]
    public async Task ChildPermissionDuringColdBackgroundReadIsReadAfterSubscription()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var child = new ChildFixture();
        BackgroundChild(child);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handle = child.Wire.Override!;
        child.Available = false;
        child.Wire.Override = async (path, body) =>
        {
            if (path.EndsWith("/background")) { entered.TrySetResult(); await release.Task.WaitAsync(deadline.Token); }
            return await handle(path, body);
        };
        await using var session = child.Wire.Session();
        var initialize = session.InitializeAsync(deadline.Token);
        await entered.Task.WaitAsync(deadline.Token);
        child.Available = true;
        child.Wire.Events.Send(NativeWire.Event("permission.asked", child.Permission, directory: null));
        release.TrySetResult();
        await initialize;
        Assert.Equal("per_child", session.RoutedPendingApproval?.RequestId);
    }

    [Fact]
    public async Task SameSequenceBackgroundRefreshRemovesResolvedPermission()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var child = new ChildFixture();
        BackgroundChild(child);
        await using var session = child.Wire.Session();
        await session.InitializeAsync(deadline.Token);
        var handle = child.Wire.Override!;
        child.Wire.Override = (path, body) => path.EndsWith("/permission")
            ? Task.FromResult<JsonNode?>(new JsonObject { ["data"] = new JsonArray() }) : handle(path, body);
        var before = child.Wire.Requests.Count;
        await NativeArtifactTests.UntilAsync(session, () => session.RoutedPendingApproval is null, () =>
        {
            child.Wire.Events.Send(NativeWire.Event("session.background.changed", new() { ["sessionID"] = NativeWire.Session }, directory: null));
            return Task.CompletedTask;
        }, deadline.Token);
        Assert.Equal(TurnInlayBackgroundActivityState.Running, Assert.Single(session.BackgroundActivities).State);
        Assert.DoesNotContain(child.Wire.Requests.Skip(before), request => request.Path.Contains("/subagent/"));
        Assert.Contains(child.Wire.Requests.Skip(before), request => request.Path.EndsWith("/permission"));
    }

    [Fact]
    public async Task HeldSameSequencePermissionReadCannotResurrectConfirmedReply()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var child = new ChildFixture();
        BackgroundChild(child);
        await using var session = child.Wire.Session();
        await session.InitializeAsync(deadline.Token);
        var displayed = Assert.IsType<TurnInlayApprovalRequest>(session.RoutedPendingApproval);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var hold = true;
        var resolved = false;
        var handle = child.Wire.Override!;
        child.Wire.Override = async (path, body) =>
        {
            if (path.EndsWith("/interaction"))
            {
                resolved = true;
                return new JsonObject();
            }
            if (path == "/api/session/ses_child" && body?["metadata"] is { } metadata)
                child.Info["metadata"] = metadata.DeepClone();
            if (path == "/api/session/ses_child/permission")
            {
                var response = new JsonObject { ["data"] = resolved ? new JsonArray() : new JsonArray(child.Permission.DeepClone()) };
                if (hold)
                {
                    hold = false;
                    entered.TrySetResult();
                    await release.Task.WaitAsync(deadline.Token);
                }
                return response;
            }
            return await handle(path, body);
        };
        child.Wire.Events.Send(NativeWire.Event("session.background.changed", new() { ["sessionID"] = NativeWire.Session }, directory: null));
        await entered.Task.WaitAsync(deadline.Token);
        var reply = session.RespondToRoutedApprovalAsync(displayed, new(displayed.RequestId, TurnInlayApprovalReply.Once), deadline.Token);
        Assert.DoesNotContain(child.Wire.Requests, request => request.Path.EndsWith("/interaction"));
        release.TrySetResult();
        await reply;
        Assert.Null(session.RoutedPendingApproval);
        Assert.Equal(TurnInlayBackgroundActivityState.Running, Assert.Single(session.BackgroundActivities).State);
        Assert.Equal(TurnInlayApprovalReply.Once, Assert.Single(session.ApprovalHistory).Reply);
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.RespondToRoutedApprovalAsync(displayed, new(displayed.RequestId, TurnInlayApprovalReply.Once), deadline.Token));
        Assert.Single(child.Wire.Requests.Where(request => request.Path.EndsWith("/interaction")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NewerBackgroundReceiptRetainsOnlyStillOwnedInteractionsDuringRefresh(bool settled)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var child = new ChildFixture();
        BackgroundChild(child);
        var form = NativeWire.Json("""{"id":"frm_child","sessionID":"ses_child","title":"Question","fields":[{"key":"q0","type":"select","title":"Choice?","options":[{"value":"Yes","label":"Yes"}]}],"metadata":{"tool":{"messageID":"msg_child","id":"call_child"}}}""");
        var handle = child.Wire.Override!;
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var hold = false;
        child.Wire.Override = async (path, body) =>
        {
            if (hold && path == "/api/session/ses_child")
            {
                entered.TrySetResult();
                await release.Task.WaitAsync(deadline.Token);
            }
            if (path == "/api/session/ses_child/form") return new JsonObject { ["data"] = new JsonArray(form.DeepClone()) };
            return await handle(path, body);
        };
        await using var session = child.Wire.Session();
        await session.InitializeAsync(deadline.Token);
        Assert.NotNull(session.RoutedPendingApproval);
        Assert.NotNull(session.RoutedPendingQuestion);
        child.Receipt["through"] = 4;
        if (settled) child.Receipt["tools"]![0]!["status"] = "completed";
        child.Wire.Background["subagents"] = new JsonArray(child.Receipt.DeepClone());
        hold = true;
        try
        {
            child.Wire.Events.Send(NativeWire.Event("session.background.changed", new() { ["sessionID"] = NativeWire.Session }, directory: null));
            await entered.Task.WaitAsync(deadline.Token);
            Assert.Equal(!settled, session.RoutedPendingApproval is not null);
            Assert.Equal(!settled, session.RoutedPendingQuestion is not null);
        }
        finally { release.TrySetResult(); }
    }

    [Fact]
    public async Task SimultaneousChildrenKeepPermissionAndFormOwnershipIndependent()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var child = new ChildFixture();
        BackgroundChild(child);
        var other = child.Receipt.DeepClone();
        other["origin"]!["parentMessageID"] = "msg_other";
        other["origin"]!["toolCallID"] = "call_other";
        other["origin"]!["childSessionID"] = "ses_other";
        other["origin"]!["promptID"] = "msg_other_prompt";
        var info = child.Info.DeepClone(); info["id"] = "ses_other";
        var permission = child.Permission.DeepClone(); permission["id"] = "per_other"; permission["sessionID"] = "ses_other";
        var form = NativeWire.Json("""{"id":"frm_child","sessionID":"ses_child","title":"Question","fields":[{"key":"q0","type":"select","title":"Choice?","options":[{"value":"Yes","label":"Yes"}]}],"metadata":{"tool":{"messageID":"msg_child","id":"call_child"}}}""");
        child.Wire.Background["subagents"]!.AsArray().Add(other.DeepClone());
        var firstResolved = false;
        var handle = child.Wire.Override!;
        child.Wire.Override = (path, body) => path switch
        {
            "/api/experimental/session/ses_fixture/subagent/msg_other/call_other" => Task.FromResult<JsonNode?>(new JsonObject { ["data"] = other.DeepClone() }),
            "/api/session/ses_other" => Task.FromResult<JsonNode?>(new JsonObject { ["data"] = info.DeepClone() }),
            "/api/session/ses_other/permission" => Task.FromResult<JsonNode?>(new JsonObject { ["data"] = new JsonArray(permission.DeepClone()) }),
            "/api/session/ses_other/form" => Task.FromResult<JsonNode?>(new JsonObject { ["data"] = new JsonArray() }),
            "/api/session/ses_child/form" => Task.FromResult<JsonNode?>(new JsonObject { ["data"] = new JsonArray(form.DeepClone()) }),
            "/api/session/ses_child/permission" when firstResolved => Task.FromResult<JsonNode?>(new JsonObject { ["data"] = new JsonArray() }),
            _ => handle(path, body),
        };
        await using var session = child.Wire.Session();
        await session.InitializeAsync(deadline.Token);
        Assert.Equal("per_child", session.RoutedPendingApproval?.RequestId);
        Assert.Equal("frm_child", session.RoutedPendingQuestion?.RequestId);
        Assert.All(session.BackgroundActivities, activity => Assert.Equal(TurnInlayBackgroundActivityState.WaitingForApproval, activity.State));
        firstResolved = true;
        await NativeArtifactTests.UntilAsync(session, () => session.RoutedPendingApproval?.RequestId == "per_other", () =>
        {
            child.Wire.Events.Send(NativeWire.Event("permission.replied", new() { ["sessionID"] = "ses_child", ["requestID"] = "per_child", ["reply"] = "once" }, directory: null));
            return Task.CompletedTask;
        }, deadline.Token);
        Assert.Equal("ses_other", session.RoutedPendingApproval?.SessionId);
        Assert.Equal("ses_child", session.RoutedPendingQuestion?.SessionId);
        Assert.Contains(session.BackgroundActivities, activity => activity.State == TurnInlayBackgroundActivityState.WaitingForQuestion && activity.ChildSession?.SessionId == "ses_child");
    }
}

public sealed class NativeBackgroundJobKindTests
{
    [Theory]
    [InlineData("image", TurnInlayBackgroundActivityKind.Image)]
    [InlineData("video", TurnInlayBackgroundActivityKind.Video)]
    [InlineData("codemode", TurnInlayBackgroundActivityKind.CodeMode)]
    public async Task AdmittedKindsRetainExactCompletionIdentityAcrossSettlementAndColdAttach(string kind, TurnInlayBackgroundActivityKind expected)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var wire = new NativeSessionFixture();
        wire.Background["jobs"]!.AsArray().Add(new JsonObject
        {
            ["id"] = "job_fixture", ["notificationID"] = "msg_notice", ["completionID"] = "msg_completion", ["kind"] = kind,
            ["status"] = "running", ["started"] = 1000, ["title"] = "Fixture job",
        });
        await using var session = wire.Session();
        await session.InitializeAsync(deadline.Token);
        var activity = Assert.Single(session.BackgroundActivities);
        Assert.Equal(expected, activity.Kind);
        Assert.Equal("msg_notice", activity.Id);
        Assert.Equal("msg_completion", activity.CompletionMessageId);
        Assert.Equal(TurnInlayBackgroundActivityState.Running, activity.State);
        Assert.False(activity.CanReadShellOutput);
        Assert.Null(activity.ChildSession);
        wire.Background["jobs"]![0]!["status"] = "completed";
        await NativeArtifactTests.UntilAsync(session, () => session.BackgroundActivities.Single().State == TurnInlayBackgroundActivityState.Settled, () =>
        {
            wire.Events.Send(NativeWire.Event("session.background.changed", new() { ["sessionID"] = NativeWire.Session }, directory: null));
            return Task.CompletedTask;
        }, deadline.Token);
        var settled = Assert.Single(session.BackgroundActivities);
        Assert.Equal(expected, settled.Kind);
        Assert.Equal(activity.Id, settled.Id);
        Assert.Equal(activity.CompletionMessageId, settled.CompletionMessageId);
        Assert.Equal(TurnInlayBackgroundOutcome.Completed, settled.Outcome);
        await session.DisposeAsync();
        wire.Events = new();
        wire.Events.Send(NativeWire.Event("server.connected", new(), directory: null));
        await using var attached = wire.Session();
        await attached.InitializeAsync(deadline.Token);
        Assert.Equal(settled, Assert.Single(attached.BackgroundActivities));
    }
}

public sealed class NativeBackgroundShellTests
{
    private static JsonObject Job(bool location = true) => NativeWire.Json($$$"""
        {"id":"job_shell","notificationID":"msg_notice","completionID":"msg_notice","kind":"shell","title":"Shell","status":"running","started":1000,
         "shell":{"id":"sh_fixture"{{{(location ? ",\"location\":{\"directory\":\"/launch-directory\"}" : "")}}}}}
        """);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShellBytesSurviveSplitUtf8AndEmptySnapshot(bool empty)
    {
        using var wire = new NativeSessionFixture();
        wire.Background["jobs"]!.AsArray().Add(Job());
        var bytes = Encoding.UTF8.GetBytes(empty ? "" : new string('x', 65535) + "😀tail");
        wire.Override = (path, _) => Task.FromResult<JsonNode?>(path switch
        {
            "/api/shell/sh_fixture" => NativeWire.Json("""{"data":{"id":"sh_fixture","command":"recorded command"}}"""),
            "/api/shell/sh_fixture/output" => Output(),
            _ => null,
        });
        JsonObject Output()
        {
            var query = System.Web.HttpUtility.ParseQueryString(wire.Requests.Last().Query);
            var cursor = int.Parse(query["cursor"]!);
            var count = Math.Min(int.Parse(query["limit"]!), bytes.Length - cursor);
            return new() { ["data"] = new JsonObject { ["output"] = "not used", ["experimental"] = new JsonObject { ["bytes"] = Convert.ToBase64String(bytes, cursor, count) },
                ["cursor"] = cursor + count, ["size"] = bytes.Length, ["truncated"] = false } };
        }
        await using var session = wire.Session();
        await session.InitializeAsync();
        var activity = Assert.Single(session.BackgroundActivities);
        var first = await session.ReadBackgroundShellOutputAsync(activity, 0, 65536);
        Assert.Equal("recorded command", first.Command);
        var second = await session.ReadBackgroundShellOutputAsync(activity, first.Cursor, 65536);
        Assert.Equal(bytes, first.Output.ToArray().Concat(second.Output.ToArray()).ToArray());
        Assert.All(wire.Requests.Where(request => request.Path.StartsWith("/api/shell/")), request => Assert.Contains("location[directory]=/launch-directory", Uri.UnescapeDataString(request.Query), StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("reset")]
    [InlineData("dispose")]
    [InlineData("replaced")]
    [InlineData("cancel")]
    public async Task HeldShellReadCannotPublishForRetiredIdentity(string retirement)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var wire = new NativeSessionFixture();
        wire.Background["jobs"]!.AsArray().Add(Job());
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        wire.Override = async (path, _) =>
        {
            if (path == "/api/shell/sh_fixture") return NativeWire.Json("""{"data":{"id":"sh_fixture","command":"recorded"}}""");
            if (path != "/api/shell/sh_fixture/output") return null;
            entered.TrySetResult();
            await release.Task.WaitAsync(deadline.Token);
            return NativeWire.Json("""{"data":{"output":"x","experimental":{"bytes":"eA=="},"cursor":1,"size":1,"truncated":false}}""");
        };
        await using var session = wire.Session();
        await session.InitializeAsync(deadline.Token);
        using var cancel = new CancellationTokenSource();
        var read = session.ReadBackgroundShellOutputAsync(Assert.Single(session.BackgroundActivities), 0, 65536, cancel.Token);
        await entered.Task.WaitAsync(deadline.Token);
        if (retirement == "reset") await session.StartNewConversationAsync(deadline.Token);
        if (retirement == "dispose") await session.DisposeAsync();
        if (retirement == "cancel") cancel.Cancel();
        if (retirement == "replaced")
        {
            wire.Background["jobs"]![0]!["started"] = 2000;
            await NativeArtifactTests.UntilAsync(session, () => session.BackgroundActivities.Single().StartedAt?.ToUnixTimeMilliseconds() == 2000, () =>
            {
                wire.Events.Send(NativeWire.Event("session.background.changed", new() { ["sessionID"] = NativeWire.Session }, directory: null));
                return Task.CompletedTask;
            }, deadline.Token);
        }
        release.TrySetResult();
        var error = await Record.ExceptionAsync(() => read);
        Assert.True(error is InvalidOperationException or ObjectDisposedException or OperationCanceledException, error?.ToString() ?? "Stale read succeeded");
    }

    [Fact]
    public async Task GrowingShellPagesKeepCapturedSizeAndRecordedLocationAfterParentMove()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var wire = new NativeSessionFixture();
        wire.Background["jobs"]!.AsArray().Add(Job());
        var reads = 0;
        wire.Override = (path, _) => Task.FromResult<JsonNode?>(path switch
        {
            "/api/shell/sh_fixture" => NativeWire.Json("""{"data":{"id":"sh_fixture","command":"recorded"}}"""),
            "/api/shell/sh_fixture/output" => ++reads == 1
                ? NativeWire.Json("""{"data":{"output":"a","experimental":{"bytes":"YQ=="},"cursor":1,"size":2,"truncated":false}}""")
                : NativeWire.Json("""{"data":{"output":"b","experimental":{"bytes":"Yg=="},"cursor":2,"size":3,"truncated":false}}"""),
            _ => null,
        });
        await using var session = wire.Session();
        await session.InitializeAsync(deadline.Token);
        var activity = Assert.Single(session.BackgroundActivities);
        var first = await session.ReadBackgroundShellOutputAsync(activity, 0, 1, deadline.Token);
        await NativeArtifactTests.UntilAsync(session, () => session.ExportDiagnosticSnapshot().Events.Any(e => e.EventType == "session.moved"), () =>
        {
            wire.Events.Send(NativeWire.Event("session.moved", new() { ["sessionID"] = NativeWire.Session,
                ["location"] = new JsonObject { ["directory"] = "/moved-parent" }, ["projectID"] = "global", ["subpath"] = "" }, 1, directory: null));
            return Task.CompletedTask;
        }, deadline.Token);
        var second = await session.ReadBackgroundShellOutputAsync(activity, first.Cursor, (int)(first.Size - first.Cursor), deadline.Token);
        Assert.Equal(first.Size, second.Cursor);
        Assert.Equal(3, second.Size);
        Assert.Equal("ab", Encoding.UTF8.GetString(first.Output.ToArray().Concat(second.Output.ToArray()).ToArray()));
        Assert.All(wire.Requests.Where(request => request.Path.StartsWith("/api/shell/")), request => Assert.Contains("location[directory]=/launch-directory", Uri.UnescapeDataString(request.Query), StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("missing-location")]
    [InlineData("failed-read")]
    [InlineData("missing-bytes")]
    [InlineData("wrong-cursor")]
    public async Task ShellReadFailsClosedWithoutLocationOrLosslessPage(string defect)
    {
        using var wire = new NativeSessionFixture();
        wire.Background["jobs"]!.AsArray().Add(Job(defect != "missing-location"));
        wire.Override = (path, _) => Task.FromResult<JsonNode?>(path switch
        {
            "/api/shell/sh_fixture" => NativeWire.Json("""{"data":{"id":"sh_fixture","command":"recorded"}}"""),
            "/api/shell/sh_fixture/output" when defect == "failed-read" => throw new IOException("read failed"),
            "/api/shell/sh_fixture/output" when defect == "missing-bytes" => NativeWire.Json("""{"data":{"output":"corrupt","cursor":1,"size":1,"truncated":false}}"""),
            "/api/shell/sh_fixture/output" => NativeWire.Json("""{"data":{"output":"x","experimental":{"bytes":"eA=="},"cursor":2,"size":2,"truncated":false}}"""),
            _ => null,
        });
        await using var session = wire.Session();
        await session.InitializeAsync();
        var activity = Assert.Single(session.BackgroundActivities);
        if (defect == "missing-location")
        {
            Assert.False(activity.CanReadShellOutput);
            await Assert.ThrowsAsync<InvalidOperationException>(() => session.ReadBackgroundShellOutputAsync(activity, 0, 65536));
            Assert.DoesNotContain(wire.Requests, request => request.Path.StartsWith("/api/shell/"));
        }
        else if (defect == "failed-read") await Assert.ThrowsAsync<IOException>(() => session.ReadBackgroundShellOutputAsync(activity, 0, 65536));
        else await Assert.ThrowsAsync<InvalidDataException>(() => session.ReadBackgroundShellOutputAsync(activity, 0, 65536));
    }
}
