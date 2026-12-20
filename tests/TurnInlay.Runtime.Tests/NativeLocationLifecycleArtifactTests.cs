using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed partial class NativeArtifactTests
{
    [Theory, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NativeArtifactLocationEvictionAndReloadPreserveConversationAndResumeOnInput(bool reload)
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-location-lifecycle-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        await using var provider = new ScriptedNativeProvider();
        try
        {
            await WriteHistoryProviderAsync(profile, provider, deadline.Token);
            var leases = new RecordingLeaseProvider();
            await using var session = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, CreateSessionOnStart = true,
                RestoreLatestAutosaveOnStart = false, PureMode = true,
                PreferredModel = new("native-fixture", "probe-model"), PreferredAgent = "build",
            }, null, sidecarLeaseProvider: leases);
            await session.InitializeAsync(deadline.Token);
            var lease = Assert.Single(leases.Leases);
            var processCount = TurnInlaySharedSidecarLeaseManager.Shared.StartedProcessCount;
            using var client = new HttpClient { BaseAddress = lease.Endpoint };
            TurnInlaySidecarConnectionSecurity.ApplyAuthorization(client, lease.Credentials);
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && Texts(session.Messages).Contains("native fixture reply"),
                () => session.SubmitAsync("before location shutdown", deadline.Token), deadline.Token);
            var id = session.SessionId;
            var originalMessages = session.Messages.Select(message => message.Id).ToArray();
            var callsBeforeShutdown = provider.Bodies.Count;
            var before = session.ExportDiagnosticSnapshot().Events.Last().Sequence;

            // The debug eviction invokes the same native invalidation as LocationActivity's
            // idle sweep, without changing production timeouts or waiting an hour in this test.
            await UntilAsync(session,
                () => session.ExportDiagnosticSnapshot().Events.Any(e => e.Sequence > before && e.EventType == "location.shutdown"), async () =>
                {
                    using var response = reload
                        ? await client.PostAsync("/api/location/reload", null, deadline.Token)
                        : await client.DeleteAsync("/api/debug/location?location[directory]=" + Uri.EscapeDataString(workspace), deadline.Token);
                    Assert.True(response.IsSuccessStatusCode, $"Native location lifecycle request failed ({(int)response.StatusCode}).");
                }, deadline.Token);
            Assert.Equal(TurnInlaySessionState.Ready, session.State);
            Assert.Null(session.LastError);
            Assert.Equal(id, session.SessionId);
            Assert.Equal(originalMessages, session.Messages.Select(message => message.Id));
            var locations = await client.GetFromJsonAsync<JsonArray>("/api/debug/location", deadline.Token);
            if (reload) Assert.Contains(locations!, location => location!["directory"]!.GetValue<string>() == workspace);
            // A queued catalog update may reacquire an evicted Location. Cache residency
            // is not conversation execution: shutdown must not replay or wake the model.
            Assert.Single(session.ExportDiagnosticSnapshot().Events.Where(e => e.Sequence > before && e.EventType == "location.shutdown"));
            Assert.Equal(callsBeforeShutdown, provider.Bodies.Count);

            await session.SetAgentAsync("plan", deadline.Token);
            Assert.Equal("plan", session.Capabilities.CurrentAgent);
            var beforePrompt = session.ExportDiagnosticSnapshot().Events.Last().Sequence;
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready
                    && session.ExportDiagnosticSnapshot().Events.Any(e => e.Sequence > beforePrompt
                        && e.EventType is "session.execution.succeeded" or "session.execution.failed" or "session.execution.interrupted"),
                () => session.SubmitAsync("after location shutdown", deadline.Token), deadline.Token);
            Assert.Equal(id, session.SessionId);
            Assert.Null(session.LastError);
            Assert.Contains(session.Messages, message => message.Role == TurnInlayMessageRole.Assistant
                && !originalMessages.Contains(message.Id) && Texts([message]).Contains("native fixture reply"));
            Assert.All(originalMessages, original => Assert.Contains(session.Messages, message => message.Id == original));
            Assert.Equal(new[] { "before location shutdown", "after location shutdown" },
                Texts(session.Messages.Where(message => message.Role == TurnInlayMessageRole.User)));
            Assert.Contains((await client.GetFromJsonAsync<JsonArray>("/api/debug/location", deadline.Token))!,
                location => location!["directory"]!.GetValue<string>() == workspace);
            var transcript = (await client.GetFromJsonAsync<JsonObject>($"/api/experimental/session/{id}/transcript", deadline.Token))!["data"]!;
            Assert.Equal(id, transcript["session"]!["id"]!.GetValue<string>());
            Assert.Equal(session.Messages.Where(message => message.Role == TurnInlayMessageRole.User).Select(message => message.Id),
                transcript["current"]!.AsArray().Where(entry => entry!["message"]!["type"]!.GetValue<string>() == "user")
                    .Select(entry => entry!["message"]!["id"]!.GetValue<string>()));
            // Native synthetic input may add steps; each displayed assistant must be canonical,
            // while the two exact user rows above prove that the prompt was not admitted twice.
            Assert.Equal(session.Messages.Where(message => message.Role == TurnInlayMessageRole.Assistant).Select(message => message.Id),
                transcript["current"]!.AsArray().Where(entry => entry!["message"]!["type"]!.GetValue<string>() == "assistant")
                    .Select(entry => entry!["message"]!["id"]!.GetValue<string>()));
            Assert.Equal(processCount, TurnInlaySharedSidecarLeaseManager.Shared.StartedProcessCount);
            Assert.Single(leases.Leases);
        }
        finally { Directory.Delete(root, true); }
    }
}
