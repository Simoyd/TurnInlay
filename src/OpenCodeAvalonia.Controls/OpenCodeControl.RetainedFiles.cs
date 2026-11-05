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
        var version = Interlocked.Read(ref _lifecycleVersion);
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
                if (version != Interlocked.Read(ref _lifecycleVersion) || !ReferenceEquals(session, _activeSession)) return;
                var request = new OpenCodeExternalOpenRequest(OpenCodeExternalOpenKind.File, path, target.DisplayName)
                {
                    IsHostLocalRetainedCopy = true, SessionId = session?.SessionId, MessageId = target.MessageId,
                    ToolCallId = target.ToolCallId, SourceSurface = target.SourceSurface, DisplayContext = target.DisplayName,
                };
                await OpenExternalRequestAsync(request, target.MessageId, () =>
                {
                    if (handedOff) return;
                    cancellation.Token.ThrowIfCancellationRequested();
                    if (version != Interlocked.Read(ref _lifecycleVersion) || !ReferenceEquals(session, _activeSession))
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
}
