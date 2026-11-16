using Avalonia.Controls;
using Avalonia.Threading;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    private Action? _preparedTranscriptFocusRestore;
    private TranscriptPresentationGate TranscriptCommitGate =>
        this.FindControl<TranscriptPresentationGate>("TranscriptScrollContentPaddingHost")!;

    private void OnTranscriptPreparationStateChanged(bool preparing)
    {
        if (preparing) TranscriptCommitGate.IsCommitted = false;
        else if (_transcriptPresentationLifetime is null) TranscriptCommitGate.IsCommitted = false;
    }

    private async Task CommitPreparedTranscriptPresentationAsync(OpenCodeControlPresentationLifetime lifetime, OpenCodeControlSyncScope scope, Action exposeDetails, CancellationToken cancellationToken)
    {
        // Normal layout at the actual mounted width, never UpdateLayout/forced loops.
        // Each handoff runs below Input and re-reads current viewport intent.
        await WaitForPreparedTranscriptLayoutAsync(lifetime, cancellationToken).ConfigureAwait(false);
        await this.Dispatcher.InvokeAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsCurrentTranscriptPresentationLifetime(lifetime)) throw new OperationCanceledException();
            RemapTranscriptViewportAnchorToWorkingPresentation();
            if (_transcriptBottomLocked && !_transcriptUserScrollActive) ScrollTranscriptToBottom();
            else RestoreTranscriptViewportAnchorIfNeeded(captureAfterRestore: false);
        }, DispatcherPriority.Background);
        await WaitForPreparedTranscriptLayoutAsync(lifetime, cancellationToken).ConfigureAwait(false);
        await this.Dispatcher.InvokeAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsCurrentTranscriptPresentationLifetime(lifetime)) throw new OperationCanceledException();
            if (_transcriptBottomLocked && !_transcriptUserScrollActive) ScrollTranscriptToBottom();
            else RestoreTranscriptViewportAnchorIfNeeded(captureAfterRestore: true);
            exposeDetails();
            TranscriptCommitGate.IsCommitted = true;
            RecordControlPresentationDiagnosticEvent("sync-applied", scope);
            QueueRenderPriorityPresentationDiagnostic(scope, lifetime);
            _preparedTranscriptFocusRestore?.Invoke();
            _preparedTranscriptFocusRestore = null;
            ReleaseRetiredTranscriptContainers();
            QueueTranscriptAutoFollow();
        }, DispatcherPriority.Background);
    }

    private async Task WaitForPreparedTranscriptLayoutAsync(OpenCodeControlPresentationLifetime lifetime, CancellationToken cancellationToken)
    {
        Task pending = Task.CompletedTask;
        await this.Dispatcher.InvokeAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsCurrentTranscriptPresentationLifetime(lifetime)) throw new OperationCanceledException();
            bool Ready() => TranscriptCommitGate.IsMeasureValid && TranscriptCommitGate.IsArrangeValid
                && _transcriptItems.IsMeasureValid && _transcriptItems.IsArrangeValid && _transcriptScrollViewer.Viewport.Width > 0;
            if (Ready()) return;
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            pending = ready.Task;
            EventHandler? layout = null;
            CancellationTokenRegistration registration = default;
            void Unsubscribe()
            {
                _transcriptScrollViewer.LayoutUpdated -= layout;
                registration.Dispose();
            }
            layout = (_, _) =>
            {
                if (!Ready()) return;
                Unsubscribe();
                ready.TrySetResult();
            };
            _transcriptScrollViewer.LayoutUpdated += layout;
            registration = cancellationToken.Register(() => this.Dispatcher.Post(() =>
            {
                Unsubscribe();
                ready.TrySetCanceled(cancellationToken);
            }, DispatcherPriority.Background));
        }, DispatcherPriority.Background);
        await pending.ConfigureAwait(false);
    }
}
