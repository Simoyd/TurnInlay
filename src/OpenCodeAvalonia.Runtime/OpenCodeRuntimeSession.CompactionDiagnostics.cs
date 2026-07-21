using System.Text.Json;

namespace OpenCodeAvalonia.Runtime;

public sealed partial class OpenCodeRuntimeSession
{
    private readonly object _compactionIncidentCaptureSync = new();
    private OpenCodeCompactionIncidentRecorder? _compactionIncident;
    private Task _compactionIncidentCaptureTask = Task.CompletedTask;
    private string? _activeCompactionEventToken;

    internal OpenCodeCompactionIncidentRecorder? CurrentCompactionIncident => Volatile.Read(ref _compactionIncident);

    private OpenCodeCompactionIncidentRecorder? StartCompactionIncident()
    {
        if (string.IsNullOrWhiteSpace(_configuration.CompactionIncidentDiagnosticsRoot))
        {
            return null;
        }

        var recorder = OpenCodeCompactionIncidentRecorder.Start(_configuration.CompactionIncidentDiagnosticsRoot);
        Volatile.Write(ref _compactionIncident, recorder);
        recorder.Record("runtime.action", "admitted", new Dictionary<string, object?>
        {
            ["state"] = State,
            ["canCancel"] = CanCancel,
            ["persistenceFailed"] = recorder.PersistenceFailed,
        });
        return recorder;
    }

    internal void RecordCompactionIncident(
        string layer,
        string action,
        IReadOnlyDictionary<string, object?>? facts = null)
    {
        CurrentCompactionIncident?.Record(layer, action, facts);
    }

    private void QueueCompactionSidecarCapture(OpenCodeCompactionIncidentRecorder recorder, string trigger)
    {
        recorder.Record("sidecar.fragment", "capture-queued", new Dictionary<string, object?>
        {
            ["trigger"] = trigger,
        });
        lock (_compactionIncidentCaptureSync)
        {
            _compactionIncidentCaptureTask = _compactionIncidentCaptureTask.ContinueWith(
                    _ => CaptureCompactionSidecarFragmentAsync(recorder),
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default)
                .Unwrap();
        }
    }

    private async Task CaptureCompactionSidecarFragmentAsync(OpenCodeCompactionIncidentRecorder recorder)
    {
        try
        {
            using var document = await SendAndReadOptionalDocumentAsync(
                HttpMethod.Get,
                $"/debug/compaction-incident?action={Uri.EscapeDataString(recorder.ActionToken)}",
                null,
                CancellationToken.None).ConfigureAwait(false);
            if (document is null)
            {
                recorder.Record("sidecar.fragment", "unavailable");
                return;
            }

            recorder.ImportSidecarFragment(document.RootElement);
        }
        catch (Exception exception)
        {
            recorder.Record("sidecar.fragment", "failed", new Dictionary<string, object?>
            {
                ["failure"] = ClassifyCompactionDiagnosticFailure(exception),
            });
        }
    }

    private static string ClassifyCompactionDiagnosticFailure(Exception exception)
    {
        return exception switch
        {
            OperationCanceledException => "cancelled",
            TimeoutException => "timeout",
            HttpRequestException => "transport",
            JsonException => "invalid-json",
            InvalidDataException => "invalid-data",
            IOException => "io",
            _ => "other",
        };
    }
}
