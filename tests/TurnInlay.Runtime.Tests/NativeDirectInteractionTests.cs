using System.Net;
using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed class NativeDirectInteractionTests
{
    private static JsonObject Permission(string id = "per_fixture") => NativeWire.Json($$$"""{"id":"{{{id}}}","sessionID":"ses_fixture","action":"shell","resources":["git status"],"save":["git *"],"metadata":{}}""");
    private static JsonObject Form(string id = "frm_fixture") => NativeWire.Json($$"""{"id":"{{id}}","sessionID":"ses_fixture","title":"Fixture form","fields":[{"key":"mode","type":"string","title":"Mode","required":true,"options":[{"value":"safe","label":"Safe mode"}]},{"key":"count","type":"integer","title":"Count","required":true},{"key":"enabled","type":"boolean","title":"Enable","required":true},{"key":"tags","type":"multiselect","title":"Tags","options":[{"value":"a","label":"Alpha"},{"value":"b","label":"Beta"}]}]}""");

    [Theory]
    [InlineData(TurnInlayApprovalReply.Once, "once", TurnInlayApprovalRecordStatus.AllowedOnce)]
    [InlineData(TurnInlayApprovalReply.Reject, "reject", TurnInlayApprovalRecordStatus.Rejected)]
    [InlineData(TurnInlayApprovalReply.Always, "always", TurnInlayApprovalRecordStatus.AlwaysAllowed)]
    public async Task PublicPermissionRepliesAreSingleUseAndAlwaysUsesNativeProjectScope(TurnInlayApprovalReply reply, string wire, TurnInlayApprovalRecordStatus status)
    {
        using var fixture = new NativeSessionFixture();
        fixture.Permissions.Add(Permission());
        await using var session = fixture.Session();
        await session.InitializeAsync();
        await session.RespondToApprovalAsync(new("per_fixture", reply));
        Assert.Null(session.PendingApproval);
        Assert.Equal(status, Assert.Single(session.ApprovalHistory).Status);
        var sent = Assert.Single(fixture.Requests, r => r.Path.EndsWith("/reply"));
        Assert.Equal(wire, sent.Body!["decision"]!.GetValue<string>());
        var rules = fixture.Requests.Where(r => r.Body?["permissions"] is not null).ToArray();
        Assert.Empty(rules);
        Assert.DoesNotContain(fixture.Requests, r => r.Path == "/api/permission");
        var count = fixture.Requests.Count;
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.RespondToApprovalAsync(new("per_fixture", reply)));
        Assert.Equal(count, fixture.Requests.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingOrEmptySavePatternsNeverBecomeCurrentResources(bool empty)
    {
        using var fixture = new NativeSessionFixture();
        var request = Permission();
        if (empty) request["save"] = new JsonArray();
        else request.Remove("save");
        fixture.Permissions.Add(request);
        await using var session = fixture.Session();
        await session.InitializeAsync();
        Assert.Equal("git status", Assert.Single(session.PendingApproval!.Patterns));
        Assert.Empty(session.PendingApproval.SavePatterns);
        Assert.False(session.PendingApproval.CanAlwaysAllow);
        await session.RespondToApprovalAsync(new("per_fixture", TurnInlayApprovalReply.Once));
        var reply = Assert.Single(fixture.Requests, value => value.Path.EndsWith("/reply"));
        Assert.Equal("once", reply.Body!["decision"]!.GetValue<string>());
        Assert.Null(reply.Body["save"]);
        Assert.DoesNotContain(fixture.Requests, value => value.Body?["permissions"] is not null);
    }

    [Theory]
    [InlineData(TurnInlayApprovalReply.Once)]
    [InlineData(TurnInlayApprovalReply.Always)]
    public async Task FailedPermissionWriteDoesNotFalselySettleHistory(TurnInlayApprovalReply reply)
    {
        using var fixture = new NativeSessionFixture();
        fixture.Permissions.Add(Permission());
        fixture.Override = (path, _) => path.EndsWith("/reply")
            ? throw new HttpRequestException("fixture write rejected", null, HttpStatusCode.Conflict) : Task.FromResult<JsonNode?>(null);
        await using var session = fixture.Session();
        await session.InitializeAsync();
        await Assert.ThrowsAsync<HttpRequestException>(() => session.RespondToApprovalAsync(new("per_fixture", reply)));
        Assert.Equal("per_fixture", session.PendingApproval?.RequestId);
        Assert.Equal(TurnInlayApprovalRecordStatus.Pending, Assert.Single(session.ApprovalHistory).Status);
        Assert.Null(Assert.Single(session.ApprovalHistory).Reply);
        Assert.Single(fixture.Requests, r => r.Path.EndsWith("/reply"));
    }

    [Fact]
    public async Task PublicFormAnswersUseNativeValuesAndCancelIsSingleUse()
    {
        using var fixture = new NativeSessionFixture();
        fixture.Forms.Add(Form()); fixture.Forms.Add(Form("frm_cancel"));
        await using var session = fixture.Session();
        await session.InitializeAsync();
        await session.RespondToQuestionAsync(new("frm_fixture", [["safe"], ["7"], ["true"], ["a", "b"]]));
        Assert.True(JsonNode.DeepEquals(NativeWire.Json("""{"mode":"safe","count":7,"enabled":true,"tags":["a","b"]}"""),
            Assert.Single(fixture.Requests, r => r.Path.EndsWith("/reply")).Body!["answer"]));
        await session.RejectQuestionAsync("frm_cancel");
        Assert.Null(session.PendingQuestion);
        var count = fixture.Requests.Count;
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.RespondToQuestionAsync(new("frm_fixture", [])));
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.RejectQuestionAsync("frm_cancel"));
        Assert.Equal(count, fixture.Requests.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FormChoiceValuesSurviveDuplicateLabelsAndLabelValueCollisions(bool multiple)
    {
        using var fixture = new NativeSessionFixture();
        var form = Form();
        form["fields"] = new JsonArray(new JsonObject
        {
            ["key"] = "choice", ["type"] = multiple ? "multiselect" : "string", ["title"] = "Choice",
            ["options"] = new JsonArray(NativeWire.Json("""{"value":"first","label":"Same"}"""),
                NativeWire.Json("""{"value":"second","label":"Same"}"""), NativeWire.Json("""{"value":"third","label":"second"}""")),
        });
        fixture.Forms.Add(form);
        await using var session = fixture.Session();
        await session.InitializeAsync();
        var options = Assert.Single(session.PendingQuestion!.Questions).Options;
        Assert.Equal(new[] { "Same", "Same", "second" }, options.Select(option => option.Label));
        Assert.Equal(new[] { "first", "second", "third" }, options.Select(option => option.Value));
        Assert.NotEqual(options[0], options[1]);
        await session.RespondToQuestionAsync(new("frm_fixture", [multiple ? [options[0].Value, options[1].Value] : [options[1].Value]]));
        var sent = Assert.Single(fixture.Requests, request => request.Path.EndsWith("/reply")).Body!["answer"]!["choice"];
        Assert.True(JsonNode.DeepEquals(multiple ? new JsonArray("first", "second") : JsonValue.Create("second"), sent));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FormReplacementDuringReplyDoesNotRemoveTheNewPendingRequest(bool cancel)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        fixture.Forms.Add(Form());
        await using var session = fixture.Session();
        await session.InitializeAsync(deadline.Token);
        fixture.Override = async (path, _) =>
        {
            if (!(cancel ? path.EndsWith("/form/frm_fixture") : path.EndsWith("/reply"))) return null;
            var replacement = Form(); replacement["fields"]![0]!["title"] = "Replacement";
            await NativeArtifactTests.UntilAsync(session, () => session.PendingQuestion?.Questions[0].Header == "Replacement", () =>
            {
                fixture.Events.Send(NativeWire.Event("form.created", new() { ["form"] = replacement }));
                return Task.CompletedTask;
            }, deadline.Token);
            return null;
        };
        if (cancel) await session.RejectQuestionAsync("frm_fixture", deadline.Token);
        else await session.RespondToQuestionAsync(new("frm_fixture", [["safe"], ["7"], ["true"], []]), deadline.Token);
        Assert.Equal("Replacement", session.PendingQuestion?.Questions[0].Header);
    }

    [Fact]
    public async Task PermissionReplacementDuringAlwaysReplyKeepsPendingHistory()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var fixture = new NativeSessionFixture();
        fixture.Permissions.Add(Permission());
        await using var session = fixture.Session();
        await session.InitializeAsync(deadline.Token);
        fixture.Override = async (path, body) =>
        {
            if (!path.EndsWith("/reply")) return null;
            var replacement = Permission(); replacement["resources"] = new JsonArray("replacement resource");
            await NativeArtifactTests.UntilAsync(session, () => session.PendingApproval?.Patterns.Contains("replacement resource") == true, () =>
            {
                fixture.Events.Send(NativeWire.Event("permission.asked", replacement)); return Task.CompletedTask;
            }, deadline.Token);
            return null;
        };
        await session.RespondToApprovalAsync(new("per_fixture", TurnInlayApprovalReply.Always) { Message = "old feedback" }, deadline.Token);
        Assert.Single(fixture.Requests, request => request.Path.EndsWith("/reply"));
        Assert.Contains("replacement resource", session.PendingApproval!.Patterns);
        Assert.Equal(TurnInlayApprovalRecordStatus.Pending, Assert.Single(session.ApprovalHistory).Status);
        Assert.Null(Assert.Single(session.ApprovalHistory).DecisionMessage);
    }

    [Fact]
    public async Task FailedFormWriteLeavesRequestPending()
    {
        using var fixture = new NativeSessionFixture();
        fixture.Forms.Add(Form());
        fixture.Override = (path, _) => path.EndsWith("/reply")
            ? throw new HttpRequestException("fixture write rejected", null, HttpStatusCode.Conflict) : Task.FromResult<JsonNode?>(null);
        await using var session = fixture.Session();
        await session.InitializeAsync();
        await Assert.ThrowsAsync<HttpRequestException>(() => session.RespondToQuestionAsync(new("frm_fixture", [["safe"], ["7"], ["true"], []])));
        Assert.NotNull(session.PendingQuestion);
        Assert.Single(fixture.Requests, request => request.Path.EndsWith("/reply"));
    }
}
