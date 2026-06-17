using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    public OpenCodePermissionDebugInfoParentSourceSnapshot CreatePermissionDebugInfoParentSourceSnapshot(string parentPaneId)
    {
        var session = _activeSession;
        if (session is null)
        {
            return new OpenCodePermissionDebugInfoParentSourceSnapshot(false, "parent-control-has-no-active-session", ParentPaneId: NormalizeId(parentPaneId));
        }

        var routedSession = session as IOpenCodeRoutedPendingInteractionSession;
        var visibleApproval = OpenCodeControlSubmissionRules.ResolvePendingApproval(session);
        var visibleQuestion = OpenCodeControlSubmissionRules.ResolvePendingQuestion(session);
        var visiblePendingKind = visibleApproval is not null
            ? OpenCodeControlSubmissionRules.IsRoutedPendingApproval(session, visibleApproval) ? "routed-approval" : "direct-approval"
            : visibleQuestion is not null
                ? OpenCodeControlSubmissionRules.IsRoutedPendingQuestion(session, visibleQuestion) ? "routed-question" : "direct-question"
                : "none";

        return new OpenCodePermissionDebugInfoParentSourceSnapshot(
            true,
            ParentPaneId: NormalizeId(parentPaneId),
            ActiveSessionId: NormalizeId(session.SessionId),
            State: session.State.ToString(),
            DirectPendingApprovalIds: ToIdArray(session.PendingApproval?.RequestId),
            DirectPendingQuestionIds: ToIdArray(session.PendingQuestion?.RequestId),
            RoutedPendingApprovalIds: ToIdArray(routedSession?.RoutedPendingApproval?.RequestId),
            RoutedPendingQuestionIds: ToIdArray(routedSession?.RoutedPendingQuestion?.RequestId),
            VisiblePendingKind: visiblePendingKind);
    }

    public OpenCodePermissionDebugInfoEventRefreshStatusSnapshot CreatePermissionDebugInfoEventRefreshStatusSnapshot(OpenCodePermissionDebugInfoRequestContext targetRequest)
    {
        if (_activeSession is not OpenCodeRuntimeSession runtimeSession)
        {
            return new OpenCodePermissionDebugInfoEventRefreshStatusSnapshot(false, "runtime-diagnostics-unavailable-for-session-type");
        }

        var projection = runtimeSession.ExportPermissionDebugProjection(targetRequest.RequestId, targetRequest.SessionId, historyLimit: 80);
        return new OpenCodePermissionDebugInfoEventRefreshStatusSnapshot(
            true,
            RecentRelevantEventCount: projection.RecentRelevantEventCount,
            LastRelevantEventType: projection.LastRelevantEventType,
            LastRelevantEventAction: projection.LastRelevantEventAction,
            ChildOperatorEventObserved: projection.ChildOperatorEventObserved,
            ChildOperatorRepairQueued: projection.ChildOperatorRepairQueued,
            SameDirectoryGlobalHubCandidateObserved: projection.SameDirectoryGlobalHubCandidateObserved,
            PermissionRouteObserved: projection.PermissionRouteObserved,
            PermissionRouteContainedTarget: projection.PermissionRouteContainedTarget,
            PermissionRouteTargetPresenceCount: projection.PermissionRouteTargetPresenceCount,
            PermissionRouteRequestCount: projection.PermissionRouteRequestCount,
            RoutedSelectedRequestCount: projection.RoutedSelectedRequestCount,
            RoutedSelectedContainedTarget: projection.RoutedSelectedContainedTarget,
            LatestPermissionRouteApplyStatus: projection.LatestPermissionRouteApplyStatus,
            TargetSessionRequestCount: projection.TargetSessionRequestCount,
            TargetSessionRequestIdCounts: projection.TargetSessionRequestIdCounts
                .Select(static count => new OpenCodePermissionDebugInfoIdCount(count.Id, count.Count))
                .ToArray(),
            DuplicateRequestIdCounts: projection.DuplicateRequestIdCounts
                .Select(static count => new OpenCodePermissionDebugInfoIdCount(count.Id, count.Count))
                .ToArray(),
            DuplicateSessionIdCounts: projection.DuplicateSessionIdCounts
                .Select(static count => new OpenCodePermissionDebugInfoIdCount(count.Id, count.Count))
                .ToArray(),
            TargetSafeTask: new OpenCodePermissionDebugInfoSafeTaskSnapshot(
                projection.TargetSafeTask.TargetSessionId,
                projection.TargetSafeTask.CandidateCount,
                projection.TargetSafeTask.SafeCandidateCount,
                projection.TargetSafeTask.SelectedSafeTaskCount,
                projection.TargetSafeTask.RejectionReasonCounts
                    .Select(static count => new OpenCodePermissionDebugInfoIdCount(count.Id, count.Count))
                    .ToArray()),
            ChildOperatorRepair: new OpenCodePermissionDebugInfoChildOperatorRepairSnapshot(
                projection.ChildOperatorRepair.State,
                projection.ChildOperatorRepair.LatestSource,
                projection.ChildOperatorRepair.LatestRoutePlan,
                projection.ChildOperatorRepair.LatestSelectedRoutes,
                projection.ChildOperatorRepair.LatestStatus,
                projection.ChildOperatorRepair.LatestSelectedRoutesIncludedChildren,
                projection.ChildOperatorRepair.LatestCoalescedCount),
            RecentRefreshes: projection.RecentRefreshes
                .Select(static refresh => new OpenCodePermissionDebugInfoRefreshSummary(
                    refresh.Source,
                    refresh.RoutePlan,
                    refresh.SelectedRoutes,
                    refresh.Status,
                    refresh.DurationMs,
                    refresh.PermissionRouteItemCount))
                .ToArray());
    }

    private static string? NormalizeId(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
