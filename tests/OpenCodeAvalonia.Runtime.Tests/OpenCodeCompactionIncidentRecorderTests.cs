using System.Text.Json;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class OpenCodeCompactionIncidentRecorderTests
{
    [Fact]
    public void RecorderPersistsSanitizedRecordsAndImportsOnlyAllowlistedSidecarFacts()
    {
        var root = Directory.CreateTempSubdirectory("oca-compaction-incident-");
        try
        {
            var recorder = OpenCodeCompactionIncidentRecorder.Start(root.FullName);
            Assert.Matches("^ocac-[a-f0-9]{24}$", recorder.ActionToken);

            recorder.Record(
                "runtime.callback",
                "applied",
                new Dictionary<string, object?>
                {
                    ["state"] = "Ready",
                    ["rawPath"] = "/private/workspace",
                    ["rawText"] = "private transcript text",
                },
                "session.status",
                "raw-event-id",
                3,
                7);

            using var sidecar = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                schema = OpenCodeCompactionIncidentRecorder.Schema,
                actionToken = recorder.ActionToken,
                persistenceFailed = false,
                records = new object[]
                {
                    new
                    {
                        schema = OpenCodeCompactionIncidentRecorder.Schema,
                        actionToken = recorder.ActionToken,
                        sequence = 1,
                        layer = "session.status",
                        action = "set",
                        eventType = "session.status",
                        eventToken = "event:0123456789abcdef",
                        facts = new
                        {
                            status = "busy",
                            prompt = "private-prompt",
                            path = "private-path",
                        },
                    },
                },
            }));
            recorder.ImportSidecarFragment(sidecar.RootElement);
            recorder.Record("runtime.window-merge", "applied", new Dictionary<string, object?>
            {
                ["completeToStale"] = true,
            });
            recorder.Record("control.projection", "row-removed", new Dictionary<string, object?>
            {
                ["rowToken"] = "row:0123456789abcdef",
            });

            Assert.False(recorder.PersistenceFailed);
            Assert.True(recorder.PersistedThroughSequence >= 5);
            var file = Assert.Single(Directory.GetFiles(root.FullName, "*.host.jsonl"));
            var text = File.ReadAllText(file);
            Assert.Contains("runtime.callback", text, StringComparison.Ordinal);
            Assert.Contains("sidecar.session.status", text, StringComparison.Ordinal);
            Assert.Contains("event:0123456789abcdef", text, StringComparison.Ordinal);
            Assert.DoesNotContain("raw-event-id", text, StringComparison.Ordinal);
            Assert.DoesNotContain("/private/workspace", text, StringComparison.Ordinal);
            Assert.DoesNotContain("private transcript text", text, StringComparison.Ordinal);
            Assert.DoesNotContain("private-prompt", text, StringComparison.Ordinal);
            Assert.DoesNotContain("private-path", text, StringComparison.Ordinal);
            var manifestFile = Assert.Single(Directory.GetFiles(root.FullName, "*.manifest.json"));
            using var manifest = JsonDocument.Parse(File.ReadAllText(manifestFile));
            Assert.Equal(recorder.PersistedThroughSequence, manifest.RootElement.GetProperty("persistedThroughSequence").GetInt64());
            Assert.True(manifest.RootElement.GetProperty("coverage").GetProperty("A").GetBoolean());
            Assert.Contains("E-complete-to-stale", manifest.RootElement.GetProperty("classifications").EnumerateArray().Select(static item => item.GetString()));
            Assert.Contains("G-row-removed", manifest.RootElement.GetProperty("classifications").EnumerateArray().Select(static item => item.GetString()));
            Assert.Empty(manifest.RootElement.GetProperty("omittedRanges").EnumerateArray());
            Assert.Empty(manifest.RootElement.GetProperty("droppedRanges").EnumerateArray());
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void RecorderWithoutRootReportsPersistenceFailureWithoutThrowing()
    {
        var recorder = OpenCodeCompactionIncidentRecorder.Start(null);

        recorder.Record("runtime.action", "admitted");

        Assert.True(recorder.PersistenceFailed);
        Assert.Null(recorder.FilePath);
        Assert.Equal(0, recorder.PersistedThroughSequence);
    }
}
