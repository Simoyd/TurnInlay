namespace TurnInlay.Controls;

public sealed record TurnInlayPermissionDebugInfoRequestContext(
    string RequestId,
    string SessionId,
    string Permission,
    int PatternCount,
    string? ToolCallId,
    string? MessageId,
    IReadOnlyList<string> MetadataKeys,
    bool Current,
    bool Stale);

public sealed record TurnInlayPermissionDebugInfoPaneLinkSnapshot(
    bool Available,
    string? UnavailableReason = null,
    string? ChildPaneId = null,
    string? ChildPaneKind = null,
    string? SourcePaneId = null,
    string? LinkMode = null,
    int? SlotIndex = null,
    long? SlotOrdinal = null);

public sealed record TurnInlayPermissionDebugInfoParentSourceSnapshot(
    bool Available,
    string? UnavailableReason = null,
    string? ParentPaneId = null,
    string? ActiveSessionId = null,
    string? State = null,
    IReadOnlyList<string>? DirectPendingApprovalIds = null,
    IReadOnlyList<string>? DirectPendingQuestionIds = null,
    IReadOnlyList<string>? RoutedPendingApprovalIds = null,
    IReadOnlyList<string>? RoutedPendingQuestionIds = null,
    string? VisiblePendingKind = null);

public sealed record TurnInlayPermissionDebugInfoTaskBindingSnapshot(
    bool Available,
    string? ExpectedParentSessionId = null,
    string? ExpectedSourceMessageId = null,
    string? ExpectedToolCallId = null,
    string? ChildSessionId = null,
    string? ChildToolCallId = null,
    string? ChildMessageId = null,
    int MatchCount = 0,
    string? SelectedTaskKey = null,
    string? SelectedTaskStatus = null,
    bool? Active = null,
    bool? Foreground = null,
    bool? Terminal = null,
    bool? Background = null,
    IReadOnlyList<string>? RejectionReasons = null);

public sealed record TurnInlayPermissionDebugInfoRefreshSummary(
    string Source,
    string RoutePlan,
    string SelectedRoutes,
    string Status,
    double? DurationMs,
    int? PermissionRouteItemCount = null);

public sealed record TurnInlayPermissionDebugInfoIdCount(string Id, int Count);

public sealed record TurnInlayPermissionDebugInfoSafeTaskSnapshot(
    string? TargetSessionId,
    int CandidateCount,
    int SafeCandidateCount,
    int SelectedSafeTaskCount,
    IReadOnlyList<TurnInlayPermissionDebugInfoIdCount>? RejectionReasonCounts = null);

public sealed record TurnInlayPermissionDebugInfoChildOperatorRepairSnapshot(
    string State,
    string? LatestSource = null,
    string? LatestRoutePlan = null,
    string? LatestSelectedRoutes = null,
    string? LatestStatus = null,
    bool LatestSelectedRoutesIncludedChildren = false,
    int LatestCoalescedCount = 0);

public sealed record TurnInlayPermissionDebugInfoEventRefreshStatusSnapshot(
    bool Available,
    string? UnavailableReason = null,
    int RecentRelevantEventCount = 0,
    string? LastRelevantEventType = null,
    string? LastRelevantEventAction = null,
    bool ChildOperatorEventObserved = false,
    bool ChildOperatorRepairQueued = false,
    bool SameDirectoryGlobalHubCandidateObserved = false,
    bool PermissionRouteObserved = false,
    bool? PermissionRouteContainedTarget = null,
    int? PermissionRouteTargetPresenceCount = null,
    int? PermissionRouteRequestCount = null,
    int? RoutedSelectedRequestCount = null,
    bool? RoutedSelectedContainedTarget = null,
    string? LatestPermissionRouteApplyStatus = null,
    int? TargetSessionRequestCount = null,
    IReadOnlyList<TurnInlayPermissionDebugInfoIdCount>? TargetSessionRequestIdCounts = null,
    IReadOnlyList<TurnInlayPermissionDebugInfoIdCount>? DuplicateRequestIdCounts = null,
    IReadOnlyList<TurnInlayPermissionDebugInfoIdCount>? DuplicateSessionIdCounts = null,
    TurnInlayPermissionDebugInfoSafeTaskSnapshot? TargetSafeTask = null,
    TurnInlayPermissionDebugInfoChildOperatorRepairSnapshot? ChildOperatorRepair = null,
    IReadOnlyList<TurnInlayPermissionDebugInfoRefreshSummary>? RecentRefreshes = null);

public sealed record TurnInlayPermissionDebugInfoHostSnapshot(
    TurnInlayPermissionDebugInfoPaneLinkSnapshot? PaneLink = null,
    TurnInlayPermissionDebugInfoParentSourceSnapshot? ParentSource = null,
    TurnInlayPermissionDebugInfoTaskBindingSnapshot? TaskBinding = null,
    TurnInlayPermissionDebugInfoEventRefreshStatusSnapshot? EventRefreshStatus = null,
    string? Classification = null,
    IReadOnlyList<string>? Limitations = null);

public sealed class TurnInlayPermissionDebugInfoRequestedEventArgs : EventArgs
{
    public TurnInlayPermissionDebugInfoRequestedEventArgs(TurnInlayPermissionDebugInfoRequestContext request)
    {
        Request = request ?? throw new ArgumentNullException(nameof(request));
    }

    public TurnInlayPermissionDebugInfoRequestContext Request { get; }

    public TurnInlayPermissionDebugInfoHostSnapshot? HostSnapshot { get; private set; }

    public void SetHostSnapshot(TurnInlayPermissionDebugInfoHostSnapshot snapshot)
    {
        HostSnapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
    }
}
