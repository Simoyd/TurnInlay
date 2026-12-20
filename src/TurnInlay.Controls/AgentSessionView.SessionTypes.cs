using System.Diagnostics;
using TurnInlay.Core;

namespace TurnInlay.Controls;

public partial class AgentSessionView
{
    public sealed class TurnInlaySessionStateChangedEventArgs : EventArgs
    {
        public TurnInlaySessionStateChangedEventArgs(TurnInlaySessionState state, string statusText)
        {
            State = state;
            StatusText = statusText;
        }

        public TurnInlaySessionState State { get; }

        public string StatusText { get; }
    }

    public sealed class TurnInlayMessageInvokedEventArgs : EventArgs
    {
        public TurnInlayMessageInvokedEventArgs(string messageId, string action)
        {
            MessageId = messageId;
            Action = action;
        }

        public string MessageId { get; }

        public string Action { get; }
    }

    public sealed class TurnInlayApprovalRequestedEventArgs : EventArgs
    {
        public TurnInlayApprovalRequestedEventArgs(TurnInlayApprovalRequest? approval, TurnInlayQuestionRequest? question, bool handledByHostBridge = false)
        {
            Approval = approval;
            Question = question;
            HandledByHostBridge = handledByHostBridge;
        }

        public TurnInlayApprovalRequest? Approval { get; }

        public TurnInlayQuestionRequest? Question { get; }

        public bool HandledByHostBridge { get; }
    }

    public sealed class TurnInlayPendingInteractionStateChangedEventArgs : EventArgs
    {
        public TurnInlayPendingInteractionStateChangedEventArgs(bool hasPendingApprovalRequest, bool hasPendingQuestionRequest)
        {
            HasPendingApprovalRequest = hasPendingApprovalRequest;
            HasPendingQuestionRequest = hasPendingQuestionRequest;
        }

        public bool HasPendingApprovalRequest { get; }

        public bool HasPendingQuestionRequest { get; }
    }

    public sealed class TurnInlayExternalOpenRequestedEventArgs : EventArgs
    {
        public TurnInlayExternalOpenRequestedEventArgs(TurnInlayExternalOpenRequest request, bool handledByHostBridge = false)
        {
            Request = request;
            HandledByHostBridge = handledByHostBridge;
        }

        public TurnInlayExternalOpenRequest Request { get; }

        public bool HandledByHostBridge { get; }
    }

    public sealed class TurnInlaySessionNavigationRequestedEventArgs : EventArgs
    {
        public TurnInlaySessionNavigationRequestedEventArgs(TurnInlaySessionNavigationRequest request)
        {
            Request = request;
        }

        public TurnInlaySessionNavigationRequest Request { get; }
    }

    public sealed class TurnInlayChildSessionsChangedEventArgs : EventArgs
    {
        public TurnInlayChildSessionsChangedEventArgs(IReadOnlyList<TurnInlaySessionReference> childSessions)
        {
            ChildSessions = childSessions;
        }

        public IReadOnlyList<TurnInlaySessionReference> ChildSessions { get; }
    }

    public sealed class TurnInlayChildTaskLifecyclesChangedEventArgs : EventArgs
    {
        public TurnInlayChildTaskLifecyclesChangedEventArgs(IReadOnlyList<TurnInlayChildTaskLifecycle> childTaskLifecycles)
        {
            ChildTaskLifecycles = Array.AsReadOnly(childTaskLifecycles?.ToArray() ?? Array.Empty<TurnInlayChildTaskLifecycle>());
        }

        public IReadOnlyList<TurnInlayChildTaskLifecycle> ChildTaskLifecycles { get; }
    }

    public sealed class TurnInlayTaskStartedEventArgs : EventArgs
    {
        public TurnInlayTaskStartedEventArgs(TurnInlaySessionBoundTask task)
        {
            Task = task ?? throw new ArgumentNullException(nameof(task));
        }

        public TurnInlaySessionBoundTask Task { get; }
    }

    public sealed class TurnInlayTaskFinishedEventArgs : EventArgs
    {
        public TurnInlayTaskFinishedEventArgs(TurnInlaySessionBoundTask task)
        {
            Task = task ?? throw new ArgumentNullException(nameof(task));
        }

        public TurnInlaySessionBoundTask Task { get; }
    }

    public sealed class TurnInlayErrorRaisedEventArgs : EventArgs
    {
        public TurnInlayErrorRaisedEventArgs(string message)
        {
            Message = message;
        }

        public string Message { get; }
    }

    public sealed class TurnInlayUnreadOperatorInputStateChangedEventArgs : EventArgs
    {
        public TurnInlayUnreadOperatorInputStateChangedEventArgs(bool hasUnreadOperatorInput)
        {
            HasUnreadOperatorInput = hasUnreadOperatorInput;
        }

        public bool HasUnreadOperatorInput { get; }
    }

#pragma warning disable CS0067
    private sealed class EmptySession : ITurnInlaySession
    {
        public string SessionId => string.Empty;
        public string? ExecutionDirectory => null;
        public string? Title => null;
        public TurnInlaySessionState State => TurnInlaySessionState.Uninitialized;
        public string StatusText => "Not started";
        public bool IsBusy => false;
        public bool CanCancel => false;
        public string? LastError => null;
        public IReadOnlyList<TurnInlayMessage> Messages => Array.Empty<TurnInlayMessage>();
        public TurnInlayTranscriptInput CaptureTranscriptInput() => new(SessionId, Messages, State, Capabilities);
        public IReadOnlyList<TurnInlayToolActivity> ToolActivities => Array.Empty<TurnInlayToolActivity>();
        public TurnInlayApprovalRequest? PendingApproval => null;
        public TurnInlayQuestionRequest? PendingQuestion => null;
        public TurnInlaySessionCapabilities Capabilities => TurnInlaySessionCapabilities.Empty;
        public event EventHandler<TurnInlaySessionChangedEventArgs>? Changed;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SubmitAsync(string text, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CancelAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RetryLastTurnAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SetModelAsync(TurnInlayModelSelection selection, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RespondToApprovalAsync(TurnInlayApprovalDecision decision, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RespondToQuestionAsync(TurnInlayQuestionResponse response, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
#pragma warning restore CS0067

#if DEBUG
    private sealed class ShutdownTimingLog
    {
        private readonly Stopwatch _total = Stopwatch.StartNew();
        private readonly Stopwatch _stage = Stopwatch.StartNew();
        private readonly List<string> _segments = new();

        public void Mark(string name)
        {
            _segments.Add($"{name}={_stage.Elapsed.TotalMilliseconds:0.###}ms");
            _stage.Restart();
        }

        public void Complete()
        {
            _total.Stop();
            Debug.WriteLine($"AgentSessionView.ShutdownAsync timings: {string.Join(", ", _segments)}, total={_total.Elapsed.TotalMilliseconds:0.###}ms");
        }

        public void Fail(Exception exception)
        {
            _total.Stop();
            Debug.WriteLine($"AgentSessionView.ShutdownAsync failed after {_total.Elapsed.TotalMilliseconds:0.###}ms: {exception.GetType().Name}: {exception.Message}; completed segments: {string.Join(", ", _segments)}");
        }
    }
#endif

    private readonly record struct TranscriptViewportAnchor(string MessageId, double Y);
}
