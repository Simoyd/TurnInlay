using OpenCodeAvalonia.Core;
using Avalonia.Threading;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    private readonly HashSet<Task> _retainedFilePreparations = [];

    private CancellationTokenSource _retainedFileCancellation = new();

    private Task OpenRetainedFileAsync(OpenCodeExternalTargetViewItem target)
    {
        var preparationLifetime = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_retainedFilePreparations) _retainedFilePreparations.Add(preparationLifetime.Task);
        _ = preparationLifetime.Task.ContinueWith(done => { lock (_retainedFilePreparations) _retainedFilePreparations.Remove(done); },
            CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        return OpenRetainedFileCoreAsync(target, preparationLifetime);
    }

    private Task RetireRetainedFilePreparations()
    {
        var previous = _retainedFileCancellation;
        _retainedFileCancellation = new();
        previous.Cancel();
        Task[] pending;
        lock (_retainedFilePreparations) pending = _retainedFilePreparations.ToArray();
        return Task.WhenAll(pending).ContinueWith(_ => previous.Dispose(), TaskScheduler.Default);
    }

    private async Task OpenRetainedFileCoreAsync(OpenCodeExternalTargetViewItem target, TaskCompletionSource preparationLifetime)
    {
        var session = _activeSession;
        var sessionId = session?.SessionId;
        var version = Interlocked.Read(ref _lifecycleVersion);
        bool IsCurrentSource() => version == Interlocked.Read(ref _lifecycleVersion) && ReferenceEquals(session, _activeSession)
            && session?.SessionId == sessionId && HasRetainedFileSource(session, target);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_shutdownCts.Token, _retainedFileCancellation.Token);
        await Task.Yield();
        var preparation = Task.Run(() => OpenCodeRetainedFileCopy.PrepareAsync(target.RetainedFile!, cancellation.Token), cancellation.Token);
        string? path = null;
        var handedOff = false;
        try
        {
            path = await preparation.ConfigureAwait(false);
            await Dispatcher.UIThread.InvokeAsync(async () =>
            {
                cancellation.Token.ThrowIfCancellationRequested();
                if (!IsCurrentSource()) return;
                var request = new OpenCodeExternalOpenRequest(OpenCodeExternalOpenKind.File, path, target.DisplayName)
                {
                    IsHostLocalRetainedCopy = true, SessionId = session?.SessionId, MessageId = target.MessageId,
                    ToolCallId = target.ToolCallId, SourceSurface = target.SourceSurface, DisplayContext = target.DisplayName,
                };
                await OpenExternalRequestAsync(request, target.MessageId, () =>
                {
                    if (handedOff) return;
                    cancellation.Token.ThrowIfCancellationRequested();
                    if (!IsCurrentSource())
                        throw new OperationCanceledException("The originating session was retired.");
                    // A callback may launch then throw. Once dispatch begins there is no safe deletion deadline.
                    handedOff = true;
                    preparationLifetime.TrySetResult();
                });
            });
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        finally
        {
            try { if (!handedOff && path is not null) Directory.Delete(Path.GetDirectoryName(path)!, true); }
            finally { preparationLifetime.TrySetResult(); }
        }
    }

    private static bool HasRetainedFileSource(IOpenCodeSession? session, OpenCodeExternalTargetViewItem target)
    {
        var messages = (session?.Messages ?? Array.Empty<OpenCodeMessage>())
            .Concat(session is IOpenCodeTranscriptHistorySession history ? history.SelectedCompactionRegion.Messages : Array.Empty<OpenCodeMessage>());
        return messages.Where(message => message.Id == target.MessageId).SelectMany(message => message.Parts)
            .SelectMany(part => part is OpenCodeToolMessagePart tool && tool.CallId == target.ToolCallId ? tool.ResultContent : new[] { part })
            .OfType<OpenCodeFileMessagePart>().Any(file => Equals(file.RetainedFile, target.RetainedFile));
    }
}
