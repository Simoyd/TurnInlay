using Avalonia.Threading;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    private void RequestSelectedCompactionRegionTransition(OpenCodeCompactionSummaryViewItem summary)
    {
        if (_activeSession is not IOpenCodeTranscriptHistorySession history
            || _transcriptPresentationLifetime is not { } presentationLifetime
            || !IsCurrentTranscriptPresentationLifetime(presentationLifetime))
        {
            return;
        }

        _ = presentationLifetime.RunSelectedCompactionOperationAsync(
            cancellationToken => TransitionSelectedCompactionRegionAsync(
                summary,
                history,
                presentationLifetime,
                cancellationToken));
    }

    private async Task TransitionSelectedCompactionRegionAsync(
        OpenCodeCompactionSummaryViewItem summary,
        IOpenCodeTranscriptHistorySession history,
        OpenCodeControlPresentationLifetime presentationLifetime,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!summary.IsExpanded)
            {
                await history.SelectCompactionRegionAsync(null, cancellationToken).ConfigureAwait(false);
                await history.DrainPresentationAsync(cancellationToken).ConfigureAwait(false);
                return;
            }

            if (summary.Descriptor is not { } descriptor
                || !history.TranscriptBaseline.Regions.Contains(descriptor))
            {
                return;
            }

            var selection = history.SelectCompactionRegionAsync(
                descriptor,
                cancellationToken);
            await this.Dispatcher.InvokeAsync(() =>
            {
                if (IsCurrentTranscriptPresentationLifetime(presentationLifetime))
                {
                    summary.SetRecallState(history.SelectedCompactionRegion, preparing: history.SelectedCompactionRegion.Status == OpenCodeCompactionRegionBodyStatus.Complete);
                    QueueSyncFromSession(OpenCodeControlSyncScope.Transcript);
                }
            }, DispatcherPriority.Background);
            await selection.ConfigureAwait(false);
            await this.Dispatcher.InvokeAsync(() =>
            {
                if (IsCurrentTranscriptPresentationLifetime(presentationLifetime))
                {
                    summary.SetRecallState(history.SelectedCompactionRegion, preparing: history.SelectedCompactionRegion.Status == OpenCodeCompactionRegionBodyStatus.Complete);
                    QueueSyncFromSession(OpenCodeControlSyncScope.Transcript);
                }
            }, DispatcherPriority.Background);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            await this.Dispatcher.InvokeAsync(() =>
            {
                if (IsCurrentTranscriptPresentationLifetime(presentationLifetime))
                {
                    RaiseError(ex);
                }
            }, DispatcherPriority.Background);
        }
    }

    private void ResetSelectedCompactionPresentation()
    {
        foreach (var summary in EnumerateCompactionSummaries())
        {
            _ = _viewModel.RetireMessageRenderStatesAsync(summary.SourceMessageIds);
            _viewModel.DiscardNestedTranscriptExpansionState(summary.Messages);
            summary.ResetVolatileState();
        }

    }

    private void RevalidateSelectedCompactionPresentation()
    {
        if (_transcriptPresentationLifetime is { } lifetime)
        {
            ResetSelectedCompactionIfInvalid(lifetime);
        }
    }

    private static bool RequiresSelectedCompactionRevalidation(OpenCodeControlSyncScope scope) =>
        scope.HasFlag(OpenCodeControlSyncScope.Transcript)
        || scope.HasFlag(OpenCodeControlSyncScope.State)
        || scope.HasFlag(OpenCodeControlSyncScope.Capabilities);

    private void ResetSelectedCompactionIfInvalid(OpenCodeControlPresentationLifetime lifetime)
    {
        var summaries = EnumerateCompactionSummaries().Where(static summary => summary.IsExpanded).ToArray();
        if (summaries.Length == 0
            || EffectiveFeatureToggles().ShowCompactionRecall
            && _activeSession?.Capabilities.SupportsCompactionRecall == true)
        {
            return;
        }

        var messageIds = summaries
            .SelectMany(static summary => summary.SourceMessageIds)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        foreach (var summary in summaries)
        {
            _viewModel.DiscardNestedTranscriptExpansionState(summary.Messages);
            summary.ResetVolatileState();
        }

        var history = _activeSession as IOpenCodeTranscriptHistorySession;
        var renderDrain = _viewModel.RetireMessageRenderStatesAsync(messageIds);
        _ = lifetime.RunSelectedCompactionOperationAsync(
            cancellationToken => CompleteSelectedCompactionResetAsync(
                lifetime,
                history,
                renderDrain,
                cancellationToken));
    }

    private async Task CompleteSelectedCompactionResetAsync(
        OpenCodeControlPresentationLifetime lifetime,
        IOpenCodeTranscriptHistorySession? history,
        Task renderDrain,
        CancellationToken cancellationToken)
    {
        try
        {
            if (history is not null && IsCurrentTranscriptPresentationLifetime(lifetime))
            {
                try
                {
                    await history.SelectCompactionRegionAsync(null, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                }
            }

            await renderDrain.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await this.Dispatcher.InvokeAsync(() =>
            {
                if (IsCurrentTranscriptPresentationLifetime(lifetime))
                {
                    RaiseError(ex);
                }
            }, DispatcherPriority.Background);
        }
    }

    public async Task DrainPresentationAsync()
    {
        await RetireRetainedFilePreparations().ConfigureAwait(false);
        var presentationLifetime = _transcriptPresentationLifetime;
        var history = _activeSession as IOpenCodeTranscriptHistorySession;
        if (history is not null)
        {
            await history.SelectCompactionRegionAsync(null).ConfigureAwait(false);
            await history.DrainPresentationAsync().ConfigureAwait(false);
        }

        if (presentationLifetime is not null)
        {
            await presentationLifetime.DrainSelectedCompactionOperationAsync().ConfigureAwait(false);
        }

        Task renderDrain = Task.CompletedTask;
        await this.Dispatcher.InvokeAsync(() =>
        {
            var summaries = EnumerateCompactionSummaries().ToArray();
            var selectedDrain = _viewModel.RetireMessageRenderStatesAsync(
                summaries.SelectMany(static summary => summary.SourceMessageIds));
            renderDrain = Task.WhenAll(selectedDrain, DrainOwnedRenderOperationsAsync());
            foreach (var summary in summaries)
            {
                _viewModel.DiscardNestedTranscriptExpansionState(summary.Messages);
                summary.ResetVolatileState();
            }
        });
        await renderDrain.ConfigureAwait(false);
        // Parsing publishes at Background priority before its task settles. Drain those
        // queued callbacks too, so terminal callers do not leave retired publication behind.
        await this.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Background);
    }

    private IEnumerable<OpenCodeCompactionSummaryViewItem> EnumerateCompactionSummaries() =>
        _viewModel.Messages
            .SelectMany(static message => message.Blocks)
            .Select(static block => block.CompactionSummary)
            .Where(static summary => summary is not null)
            .Select(static summary => summary!);
}
