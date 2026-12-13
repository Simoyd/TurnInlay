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

        var projection = runtimeSession.ExportPermissionDebugProjection(targetRequest.SessionId);
        var ids = projection.PendingRequestIds;
        var matches = ids.Count(id => id == targetRequest.RequestId);
        return new OpenCodePermissionDebugInfoEventRefreshStatusSnapshot(
            true,
            RecentRelevantEventCount: projection.RecentRelevantEventCount,
            LastRelevantEventType: projection.LastRelevantEventType,
            LastRelevantEventAction: projection.LastRelevantEventAction,
            PermissionRouteObserved: projection.HasBaseline,
            PermissionRouteContainedTarget: matches != 0,
            PermissionRouteTargetPresenceCount: matches,
            PermissionRouteRequestCount: ids.Length,
            RoutedSelectedRequestCount: projection.SelectedRequestId is null ? 0 : 1,
            RoutedSelectedContainedTarget: projection.SelectedSessionId == targetRequest.SessionId
                && projection.SelectedRequestId == targetRequest.RequestId,
            LatestPermissionRouteApplyStatus: "native-current-invocation",
            TargetSessionRequestCount: ids.Length,
            TargetSessionRequestIdCounts: ids.Select(id => new OpenCodePermissionDebugInfoIdCount(id, 1)).ToArray(),
            TargetSafeTask: new(targetRequest.SessionId, projection.CandidateCount, projection.RoutableCount, projection.RoutableCount));
    }

    private static string? NormalizeId(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
