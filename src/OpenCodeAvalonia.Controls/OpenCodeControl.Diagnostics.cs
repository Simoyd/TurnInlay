using Avalonia.Threading;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    internal async Task<OpenCodeControlDiagnosticSnapshot> ExportDiagnosticSnapshotAsync(
        OpenCodeDiagnosticCaptureOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new OpenCodeDiagnosticCaptureOptions();
        return await Dispatcher.UIThread.InvokeAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var session = _activeSession ?? EmptySessionInstance;
            var messages = session.Messages;
            var workBoundaries = session.Capabilities.SupportsAuthoritativeWorkBoundaries
                                 && session is IOpenCodeTranscriptWorkBoundarySession boundarySession
                ? boundarySession.WorkBoundaries
                : Array.Empty<OpenCodeTranscriptWorkBoundary>();
            var runtime = session is OpenCodeRuntimeSession runtimeSession
                ? runtimeSession.ExportDiagnosticSnapshot(options.HistoryLimit, options.IncludeRawPayload, options.MaxPayloadChars)
                : null;

            return OpenCodeControlDiagnosticSnapshotBuilder.Build(
                session,
                messages,
                workBoundaries,
                _viewModel.ExportProjectionDiagnostics(options),
                runtime,
                ExportControlSyncDiagnostics(options.HistoryLimit),
                options);
        });
    }

    private IReadOnlyList<OpenCodeControlSyncDiagnosticEvent> ExportControlSyncDiagnostics(int historyLimit)
    {
        historyLimit = Math.Clamp(historyLimit, 0, 1000);
        lock (_syncDiagnosticGate)
        {
            return _syncDiagnosticEvents.TakeLast(historyLimit).ToArray();
        }
    }
}
