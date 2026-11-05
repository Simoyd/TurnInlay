using Avalonia.Input;
using OpenCodeAvalonia.Testing;

namespace OpenCodeAvalonia.ZellijSampleHost.Tests;

[Collection(ZellijHeadlessCollection.Name)]
public sealed class ZellijSampleLiveDiagnosticsTests
{
    private readonly SharedHeadlessTestSession _session;

    public ZellijSampleLiveDiagnosticsTests(ZellijHeadlessFixture fixture)
    {
        _session = fixture.Headless;
    }

    [Fact]
    public void DiagnosticsRingKeepsNewestItemsAndCountsDrops()
    {
        var ring = new ZellijSampleDiagnosticsRing<int>(3);

        ring.Add(1);
        ring.Add(2);
        ring.Add(3);
        ring.Add(4);
        ring.Add(5);

        Assert.Equal(new[] { 3, 4, 5 }, ring.Snapshot());
        Assert.Equal(5, ring.TotalAdded);
        Assert.Equal(2, ring.DroppedCount);
    }

    [Fact]
    public async Task DiagnosticsFormatterCapsReportAndOmitsSensitiveCanaries()
    {
        await _session.Dispatch(() =>
        {
            using var recorder = new ZellijSampleLiveDiagnosticsRecorder();
            for (var i = 0; i < 200; i++)
            {
                recorder.RecordDuration("render.placeholder", "workspace", TimeSpan.FromMilliseconds(100 + i), i, slowThresholdMs: 0);
            }

            var snapshot = new ZellijSampleDiagnosticsSnapshot(
                "opencodeavalonia-zellij-samplehost-live-diagnostics.v1",
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow.AddMinutes(-5),
                TimeSpan.FromMinutes(5),
                new ZellijSampleDiagnosticsPaneInventory(1, 1, 0, 1, 0, 1, 0, 1, 0, 0, 0, 0, new Dictionary<string, int> { ["Ready"] = 1 }, new Dictionary<string, int>()),
                new ZellijSampleDiagnosticsAllActiveState(0, 0, 0, 0, 0, 0, 0, 0, Array.Empty<ZellijSampleDiagnosticsTokenCount>()),
                Array.Empty<ZellijSampleDiagnosticsSubagentSourceState>(),
                new ZellijSampleDiagnosticsLiveEventState(
                    2,
                    84_000_000,
                    84_000_006,
                    ["message.part.updated"],
                    ["BuiltInCurrentRid"],
                    ["accepted", "delivered"],
                    Array.Empty<string>()),
                recorder.CaptureRecorderSnapshot(),
                new ZellijSampleDiagnosticsProcessSnapshot(1234, 1, 2, 3, 4, TimeSpan.FromMinutes(5)),
                ["prompt CANARY_PROMPT_TEXT raw path /home/user/private/repo provider acct-provider session raw-session-id omitted"]);

            var report = ZellijSampleDiagnosticsReportFormatter.Format(snapshot, hardCapBytes: 4096);

            Assert.True(System.Text.Encoding.UTF8.GetByteCount(report) <= 4096);
            Assert.DoesNotContain("CANARY_PROMPT_TEXT", report, StringComparison.Ordinal);
            Assert.DoesNotContain("/home/user/private/repo", report, StringComparison.Ordinal);
            Assert.DoesNotContain("acct-provider", report, StringComparison.Ordinal);
            Assert.DoesNotContain("raw-session-id", report, StringComparison.Ordinal);
            Assert.Contains("rawIds=false", report, StringComparison.Ordinal);
            Assert.Contains("maxLogicalByteCount: 84000000", report, StringComparison.Ordinal);
            Assert.Contains("eventTypes.message.part.updated: present", report, StringComparison.Ordinal);
            Assert.Contains("acquisitionModes.BuiltInCurrentRid: present", report, StringComparison.Ordinal);
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DiagnosticsFormatterUsesAllowlistedOmissionDescriptions()
    {
        await _session.Dispatch(() =>
        {
            using var recorder = new ZellijSampleLiveDiagnosticsRecorder();
            var snapshot = new ZellijSampleDiagnosticsSnapshot(
                "opencodeavalonia-zellij-samplehost-live-diagnostics.v1",
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow.AddMinutes(-5),
                TimeSpan.FromMinutes(5),
                new ZellijSampleDiagnosticsPaneInventory(1, 1, 0, 1, 0, 1, 0, 1, 0, 0, 0, 0, new Dictionary<string, int>(), new Dictionary<string, int>()),
                new ZellijSampleDiagnosticsAllActiveState(0, 0, 0, 0, 0, 0, 0, 0, Array.Empty<ZellijSampleDiagnosticsTokenCount>()),
                Array.Empty<ZellijSampleDiagnosticsSubagentSourceState>(),
                new ZellijSampleDiagnosticsLiveEventState(0, 0, 0, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>()),
                recorder.CaptureRecorderSnapshot(),
                new ZellijSampleDiagnosticsProcessSnapshot(1234, 1, 2, 3, 4, TimeSpan.FromMinutes(5)),
                [
                    "runtime global hub subscriber fanout polling watchdog internals UNSAFE_OMISSION_DETAIL /home/user/private/repo raw-session-id provider-account prompt text omitted",
                ]);

            var report = ZellijSampleDiagnosticsReportFormatter.Format(snapshot);

            Assert.Contains("runtime-subscriber-fanout-internals-omitted: runtime subscriber/fanout internals are omitted from sample-local diagnostics", report, StringComparison.Ordinal);
            Assert.Contains("runtime-polling-watchdog-internals-omitted: runtime polling/watchdog internals are omitted from sample-local diagnostics", report, StringComparison.Ordinal);
            Assert.Contains("sensitive-content-redacted: prompts/transcripts/payloads/secrets/paths/provider identifiers/raw ids/raw status text are omitted", report, StringComparison.Ordinal);
            Assert.DoesNotContain("UNSAFE_OMISSION_DETAIL", report, StringComparison.Ordinal);
            Assert.DoesNotContain("/home/user/private/repo", report, StringComparison.Ordinal);
            Assert.DoesNotContain("raw-session-id", report, StringComparison.Ordinal);
            Assert.DoesNotContain("provider-account", report, StringComparison.Ordinal);
            Assert.DoesNotContain("prompt text", report, StringComparison.Ordinal);
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DiagnosticsHotkeyCopiesSanitizedReportAndNearMissIsIgnored()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            var rawPaneId = window.ActiveTab.Panes[0].Id;
            window.ActiveTab.Panes[0].Control.SetDraftText("CANARY_PROMPT_TEXT");
            window.ActiveTab.Panes[0].RestoredSessionId = "session-secret-456";
            var copied = string.Empty;
            window.DiagnosticsClipboardTextSetterForTesting = (text, _) =>
            {
                copied = text;
                return Task.CompletedTask;
            };

            var nearMiss = new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = Key.D,
                KeyModifiers = KeyModifiers.Control | KeyModifiers.Shift,
            };
            window.RaiseEvent(nearMiss);
            await Task.Delay(50);

            Assert.False(nearMiss.Handled);
            Assert.Equal(string.Empty, copied);

            var exact = new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = Key.D,
                KeyModifiers = KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift,
            };
            window.RaiseEvent(exact);
            await WaitUntilAsync(() => !string.IsNullOrWhiteSpace(copied));

            Assert.True(exact.Handled);
            Assert.Contains("OpenCodeAvalonia Zellij SampleHost Live Diagnostics", copied, StringComparison.Ordinal);
            Assert.Contains("clipboardOnly=true", copied, StringComparison.Ordinal);
            Assert.Contains("runtime-subscriber-fanout-internals-omitted: runtime subscriber/fanout internals are omitted from sample-local diagnostics", copied, StringComparison.Ordinal);
            Assert.Contains("runtime-polling-watchdog-internals-omitted: runtime polling/watchdog internals are omitted from sample-local diagnostics", copied, StringComparison.Ordinal);
            Assert.Contains("## Live Event Transport", copied, StringComparison.Ordinal);
            Assert.Contains("controlObservationSources: 0", copied, StringComparison.Ordinal);
            Assert.DoesNotContain(workspace.Path, copied, StringComparison.Ordinal);
            Assert.DoesNotContain(rawPaneId, copied, StringComparison.Ordinal);
            Assert.DoesNotContain("CANARY_PROMPT_TEXT", copied, StringComparison.Ordinal);
            Assert.DoesNotContain("session-secret-456", copied, StringComparison.Ordinal);
            Assert.DoesNotContain("sample local observation", copied, StringComparison.Ordinal);
            Assert.DoesNotContain("no source hook was added", copied, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DiagnosticsSnapshotUsesOpaqueTokensForSubagentSourceIds()
    {
        using var workspace = TemporaryDirectory.Create();

        await _session.Dispatch(() =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            var source = window.ActiveTab.Panes[0];
            source.SubagentPanelsMode = ZellijSampleSubagentPanelsMode.AllActive;
            var slot = window.ActiveTab.CreateNextPane();
            slot.SubagentSourcePaneId = source.Id;
            slot.SubagentSlotIndex = 0;
            window.ActiveTab.Panes.Add(slot);

            var report = ZellijSampleDiagnosticsReportFormatter.Format(window.CaptureDiagnosticsSnapshotForTesting());

            Assert.Contains("pane:1", report, StringComparison.Ordinal);
            Assert.DoesNotContain(source.Id, report, StringComparison.Ordinal);
            Assert.DoesNotContain(workspace.Path, report, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    private static async Task WaitUntilAsync(Func<bool> predicate)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(5);
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (predicate())
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.True(predicate(), "Condition was not reached before timeout.");
    }
}
