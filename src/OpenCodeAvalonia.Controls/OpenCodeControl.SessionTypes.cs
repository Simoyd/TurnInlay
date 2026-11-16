using System.Diagnostics;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    public sealed class OpenCodeSessionStateChangedEventArgs : EventArgs
    {
        public OpenCodeSessionStateChangedEventArgs(OpenCodeSessionState state, string statusText)
        {
            State = state;
            StatusText = statusText;
        }

        public OpenCodeSessionState State { get; }

        public string StatusText { get; }
    }

    public sealed class OpenCodeMessageInvokedEventArgs : EventArgs
    {
        public OpenCodeMessageInvokedEventArgs(string messageId, string action)
        {
            MessageId = messageId;
            Action = action;
        }

        public string MessageId { get; }

        public string Action { get; }
    }

    public sealed class OpenCodeApprovalRequestedEventArgs : EventArgs
    {
        public OpenCodeApprovalRequestedEventArgs(OpenCodeApprovalRequest? approval, OpenCodeQuestionRequest? question, bool handledByHostBridge = false)
        {
            Approval = approval;
            Question = question;
            HandledByHostBridge = handledByHostBridge;
        }

        public OpenCodeApprovalRequest? Approval { get; }

        public OpenCodeQuestionRequest? Question { get; }

        public bool HandledByHostBridge { get; }
    }

    public sealed class OpenCodePendingInteractionStateChangedEventArgs : EventArgs
    {
        public OpenCodePendingInteractionStateChangedEventArgs(bool hasPendingApprovalRequest, bool hasPendingQuestionRequest)
        {
            HasPendingApprovalRequest = hasPendingApprovalRequest;
            HasPendingQuestionRequest = hasPendingQuestionRequest;
        }

        public bool HasPendingApprovalRequest { get; }

        public bool HasPendingQuestionRequest { get; }
    }

    public sealed class OpenCodeExternalOpenRequestedEventArgs : EventArgs
    {
        public OpenCodeExternalOpenRequestedEventArgs(OpenCodeExternalOpenRequest request, bool handledByHostBridge = false)
        {
            Request = request;
            HandledByHostBridge = handledByHostBridge;
        }

        public OpenCodeExternalOpenRequest Request { get; }

        public bool HandledByHostBridge { get; }
    }

    public sealed class OpenCodeSessionNavigationRequestedEventArgs : EventArgs
    {
        public OpenCodeSessionNavigationRequestedEventArgs(OpenCodeSessionNavigationRequest request)
        {
            Request = request;
        }

        public OpenCodeSessionNavigationRequest Request { get; }
    }

    public sealed class OpenCodeChildSessionsChangedEventArgs : EventArgs
    {
        public OpenCodeChildSessionsChangedEventArgs(IReadOnlyList<OpenCodeSessionReference> childSessions)
        {
            ChildSessions = childSessions;
        }

        public IReadOnlyList<OpenCodeSessionReference> ChildSessions { get; }
    }

    public sealed class OpenCodeChildTaskLifecyclesChangedEventArgs : EventArgs
    {
        public OpenCodeChildTaskLifecyclesChangedEventArgs(IReadOnlyList<OpenCodeChildTaskLifecycle> childTaskLifecycles)
        {
            ChildTaskLifecycles = Array.AsReadOnly(childTaskLifecycles?.ToArray() ?? Array.Empty<OpenCodeChildTaskLifecycle>());
        }

        public IReadOnlyList<OpenCodeChildTaskLifecycle> ChildTaskLifecycles { get; }
    }

    public sealed class OpenCodeTaskStartedEventArgs : EventArgs
    {
        public OpenCodeTaskStartedEventArgs(OpenCodeSessionBoundTask task)
        {
            Task = task ?? throw new ArgumentNullException(nameof(task));
        }

        public OpenCodeSessionBoundTask Task { get; }
    }

    public sealed class OpenCodeTaskFinishedEventArgs : EventArgs
    {
        public OpenCodeTaskFinishedEventArgs(OpenCodeSessionBoundTask task)
        {
            Task = task ?? throw new ArgumentNullException(nameof(task));
        }

        public OpenCodeSessionBoundTask Task { get; }
    }

    public sealed class OpenCodeErrorRaisedEventArgs : EventArgs
    {
        public OpenCodeErrorRaisedEventArgs(string message)
        {
            Message = message;
        }

        public string Message { get; }
    }

    public sealed class OpenCodeUnreadOperatorInputStateChangedEventArgs : EventArgs
    {
        public OpenCodeUnreadOperatorInputStateChangedEventArgs(bool hasUnreadOperatorInput)
        {
            HasUnreadOperatorInput = hasUnreadOperatorInput;
        }

        public bool HasUnreadOperatorInput { get; }
    }

#pragma warning disable CS0067
    private sealed class EmptySession : IOpenCodeSession
    {
        public string SessionId => string.Empty;
        public string? ExecutionDirectory => null;
        public string? Title => null;
        public OpenCodeSessionState State => OpenCodeSessionState.Uninitialized;
        public string StatusText => "Not started";
        public bool IsBusy => false;
        public bool CanCancel => false;
        public string? LastError => null;
        public IReadOnlyList<OpenCodeMessage> Messages => Array.Empty<OpenCodeMessage>();
        public OpenCodeTranscriptInput CaptureTranscriptInput() => new(SessionId, Messages, State, Capabilities);
        public IReadOnlyList<OpenCodeToolActivity> ToolActivities => Array.Empty<OpenCodeToolActivity>();
        public OpenCodeApprovalRequest? PendingApproval => null;
        public OpenCodeQuestionRequest? PendingQuestion => null;
        public OpenCodeSessionCapabilities Capabilities => OpenCodeSessionCapabilities.Empty;
        public event EventHandler<OpenCodeSessionChangedEventArgs>? Changed;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SubmitAsync(string text, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CancelAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RetryLastTurnAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SetModelAsync(OpenCodeModelSelection selection, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RespondToApprovalAsync(OpenCodeApprovalDecision decision, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RespondToQuestionAsync(OpenCodeQuestionResponse response, CancellationToken cancellationToken = default) => Task.CompletedTask;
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
            Debug.WriteLine($"OpenCodeControl.ShutdownAsync timings: {string.Join(", ", _segments)}, total={_total.Elapsed.TotalMilliseconds:0.###}ms");
        }

        public void Fail(Exception exception)
        {
            _total.Stop();
            Debug.WriteLine($"OpenCodeControl.ShutdownAsync failed after {_total.Elapsed.TotalMilliseconds:0.###}ms: {exception.GetType().Name}: {exception.Message}; completed segments: {string.Join(", ", _segments)}");
        }
    }
#endif

    private readonly record struct TranscriptViewportAnchor(string MessageId, double Y);
}
