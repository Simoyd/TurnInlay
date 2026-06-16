using Avalonia;
using Avalonia.Controls;
using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.ZellijSampleHost;

internal enum ZellijSampleStartupFailureKind
{
    None,
    ConfigurationBlocked,
    RuntimeStartupFailed,
    ExternalRuntimeStartupFailed,
}

internal enum ZellijSamplePaneOperationKind
{
    None,
    Starting,
    Resetting,
    SwitchingWorkspace,
    Closing,
    WorkspaceRemoval,
    Shutdown,
}

public enum ZellijSampleSubagentPanelsMode
{
    Off,
    FixedRecent,
    AllActive,
}

public sealed record ZellijSampleSubagentActivation(OpenCodeSessionReference Reference, long ActivationOrdinal);

public sealed class ZellijSamplePane
{
    private static readonly Thickness ThinPaneChromePadding = new(0);

    public ZellijSamplePane(string id, string title, string? workspaceOverride = null)
    {
        Id = id;
        Title = title;
        WorkspaceOverride = workspaceOverride;
        WorkspaceOverrideReference = string.IsNullOrWhiteSpace(workspaceOverride) ? null : ZellijSampleWorkspaceReference.Local(workspaceOverride);
        Control = new OpenCodeControl
        {
            StartupMode = OpenCodeControlStartupMode.HostManaged,
            PlaceholderText = $"Prompt {title}",
            AllowUserInput = true,
        };
        Control.Resources["OpenCodeControlChromePadding"] = ThinPaneChromePadding;
    }

    public string Id { get; }

    public string Title { get; }

    public string? CustomTitleOverride { get; set; }

    public string? WorkspaceOverride { get; set; }

    public ZellijSampleWorkspaceReference? WorkspaceOverrideReference { get; set; }

    public ZellijSampleRunTargetState? SessionRunTarget { get; set; }

    public OpenCodeModelSelection? PreferredModel { get; set; }

    public OpenCodeControl Control { get; }

    public bool IsStarted { get; set; }

    public bool IsOperationInProgress { get; set; }

    internal long OperationGeneration { get; set; }

    internal ZellijSamplePaneOperationKind OperationKind { get; set; }

    internal bool PendingStartupReconfigure { get; set; }

    public bool StartupFailed { get; set; }

    internal ZellijSampleStartupFailureKind StartupFailureKind { get; set; }

    public string? LastStartupErrorDetails { get; set; }

    public bool HasRecordedUserPrompt { get; set; }

    public bool HasSubmittedPromptInCurrentRun { get; set; }

    public OpenCodeSessionState LastKnownSessionState { get; set; } = OpenCodeSessionState.Uninitialized;

    public string LastKnownSessionStatusText { get; set; } = "Not started";

    public bool HasPendingApprovalRequest { get; set; }

    public bool HasPendingQuestionRequest { get; set; }

    public bool HasRaisedError { get; set; }

    public bool HasUnreadOperatorInput { get; set; }

    public string? LastRaisedErrorMessage { get; set; }

    public bool ObservedActiveSessionInCurrentRun { get; set; }

    public string? AppliedWorkspacePath { get; set; }

    public ZellijSampleWorkspaceReference? AppliedWorkspace { get; set; }

    public ZellijSampleSessionBindingState? RestoredSessionBinding { get; set; }

    public string? RestoredSessionId { get; set; }

    public string? RestoredPromptDraftText { get; set; }

    public string? PromptDraftText { get; set; }

    public int SubagentPanelsFixedRecentCount { get; set; }

    public ZellijSampleSubagentPanelsMode SubagentPanelsMode { get; set; }

    public Dictionary<string, ZellijSampleSubagentActivation> SubagentActivationRegistry { get; } = new(StringComparer.Ordinal);

    public IReadOnlyList<OpenCodeSessionReference> LastKnownChildSessions { get; set; } = Array.Empty<OpenCodeSessionReference>();

    public string? SubagentSourcePaneId { get; set; }

    public int? SubagentSlotIndex { get; set; }

    public OpenCodeSessionReference? SubagentSessionReference { get; set; }

    public long? SubagentActivationOrdinal { get; set; }

    internal bool IsControlledSubagentNavigationPane { get; set; }

    internal string? ControlledSubagentSourcePaneId { get; set; }

    internal bool AllowsControlledSubagentNavigationReclassification { get; set; }

    public bool IsSubagentSlot => !string.IsNullOrWhiteSpace(SubagentSourcePaneId) && SubagentSlotIndex is not null;

    internal Button? CurrentCloseButton { get; set; }

    internal Button? CurrentWorkspaceButton { get; set; }

    internal Button? CurrentRenameButton { get; set; }

    internal Button? CurrentSubagentPanelsButton { get; set; }

    internal Button? CurrentResetWorkspaceButton { get; set; }

    internal Func<OpenCodeControl, CancellationToken, Task> ResetControlAsync { get; set; } =
        static (control, cancellationToken) => control.ResetAsync(cancellationToken);

    internal Func<OpenCodeControl, CancellationToken, Task> StartControlAsync { get; set; } =
        static (control, cancellationToken) => control.StartAsync(cancellationToken);

    internal Func<OpenCodeControl, CancellationToken, Task> ShutdownControlAsync { get; set; } =
        static (control, cancellationToken) => control.ShutdownAsync(cancellationToken);

    public ZellijPaneDescriptor ToDescriptor()
    {
        return new ZellijPaneDescriptor(Id, Title, WorkspaceOverride);
    }
}
