namespace OpenCodeAvalonia.Controls;

public sealed record OpenCodePermissionDebugInfoRequestContext(
    string RequestId,
    string SessionId,
    string Permission,
    int PatternCount,
    string? ToolCallId,
    string? MessageId,
    IReadOnlyList<string> MetadataKeys,
    bool Current,
    bool Stale);

public sealed record OpenCodePermissionDebugInfoPaneLinkSnapshot(
    bool Available,
    string? UnavailableReason = null,
    string? ChildPaneId = null,
    string? ChildPaneKind = null,
    string? SourcePaneId = null,
    string? LinkMode = null,
    int? SlotIndex = null,
    long? SlotOrdinal = null);

public sealed record OpenCodePermissionDebugInfoParentSourceSnapshot(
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

public sealed record OpenCodePermissionDebugInfoTaskBindingSnapshot(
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

public sealed record OpenCodePermissionDebugInfoRefreshSummary(
    string Source,
    string RoutePlan,
    string SelectedRoutes,
    string Status,
    double? DurationMs,
    int? PermissionRouteItemCount = null);

public sealed record OpenCodePermissionDebugInfoIdCount(string Id, int Count);

public sealed record OpenCodePermissionDebugInfoSafeTaskSnapshot(
    string? TargetSessionId,
    int CandidateCount,
    int SafeCandidateCount,
    int SelectedSafeTaskCount,
    IReadOnlyList<OpenCodePermissionDebugInfoIdCount>? RejectionReasonCounts = null);

public sealed record OpenCodePermissionDebugInfoChildOperatorRepairSnapshot(
    string State,
    string? LatestSource = null,
    string? LatestRoutePlan = null,
    string? LatestSelectedRoutes = null,
    string? LatestStatus = null,
    bool LatestSelectedRoutesIncludedChildren = false,
    int LatestCoalescedCount = 0);

public sealed record OpenCodePermissionDebugInfoEventRefreshStatusSnapshot(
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
    IReadOnlyList<OpenCodePermissionDebugInfoIdCount>? TargetSessionRequestIdCounts = null,
    IReadOnlyList<OpenCodePermissionDebugInfoIdCount>? DuplicateRequestIdCounts = null,
    IReadOnlyList<OpenCodePermissionDebugInfoIdCount>? DuplicateSessionIdCounts = null,
    OpenCodePermissionDebugInfoSafeTaskSnapshot? TargetSafeTask = null,
    OpenCodePermissionDebugInfoChildOperatorRepairSnapshot? ChildOperatorRepair = null,
    IReadOnlyList<OpenCodePermissionDebugInfoRefreshSummary>? RecentRefreshes = null);

public sealed record OpenCodePermissionDebugInfoHostSnapshot(
    OpenCodePermissionDebugInfoPaneLinkSnapshot? PaneLink = null,
    OpenCodePermissionDebugInfoParentSourceSnapshot? ParentSource = null,
    OpenCodePermissionDebugInfoTaskBindingSnapshot? TaskBinding = null,
    OpenCodePermissionDebugInfoEventRefreshStatusSnapshot? EventRefreshStatus = null,
    string? Classification = null,
    IReadOnlyList<string>? Limitations = null);

public sealed class OpenCodePermissionDebugInfoRequestedEventArgs : EventArgs
{
    public OpenCodePermissionDebugInfoRequestedEventArgs(OpenCodePermissionDebugInfoRequestContext request)
    {
        Request = request ?? throw new ArgumentNullException(nameof(request));
    }

    public OpenCodePermissionDebugInfoRequestContext Request { get; }

    public OpenCodePermissionDebugInfoHostSnapshot? HostSnapshot { get; private set; }

    public void SetHostSnapshot(OpenCodePermissionDebugInfoHostSnapshot snapshot)
    {
        HostSnapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
    }
}
