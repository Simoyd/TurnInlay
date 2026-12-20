using TurnInlay.Core;

namespace TurnInlay.Controls;

internal sealed record TurnInlayTaskToolPartSource(TurnInlayToolMessagePart ToolPart);

internal sealed class TurnInlayTaskToolPartIndex
{
    private TurnInlayTaskToolPartIndex(
        IReadOnlyDictionary<TurnInlayToolKey, TurnInlayTaskToolPartSource> sources,
        IReadOnlySet<TurnInlayToolKey> ambiguousKeys,
        IReadOnlyDictionary<TurnInlayToolKey, int> sourceOrder,
        IReadOnlySet<string> visibleMessageIds)
    {
        Sources = sources;
        AmbiguousKeys = ambiguousKeys;
        SourceOrder = sourceOrder;
        VisibleMessageIds = visibleMessageIds;
    }

    public IReadOnlyDictionary<TurnInlayToolKey, TurnInlayTaskToolPartSource> Sources { get; }

    public IReadOnlySet<TurnInlayToolKey> AmbiguousKeys { get; }

    public IReadOnlyDictionary<TurnInlayToolKey, int> SourceOrder { get; }
    public IReadOnlySet<string> VisibleMessageIds { get; }

    public static TurnInlayTaskToolPartIndex Create(IReadOnlyList<TurnInlayMessage> messages)
    {
        var sources = new Dictionary<TurnInlayToolKey, TurnInlayTaskToolPartSource>();
        var sourceOrder = new Dictionary<TurnInlayToolKey, int>();
        var ambiguousKeys = new HashSet<TurnInlayToolKey>();
        var order = 0;
        foreach (var message in messages)
        {
            if (string.IsNullOrWhiteSpace(message.Id))
            {
                continue;
            }

            foreach (var toolPart in message.Parts.OfType<TurnInlayToolMessagePart>())
            {
                if (!TurnInlayToolIdentity.Is(toolPart.ToolName, "task")
                    || string.IsNullOrWhiteSpace(toolPart.CallId))
                {
                    continue;
                }

                var key = new TurnInlayToolKey(message.Id.Trim(), toolPart.CallId.Trim());
                if (ambiguousKeys.Contains(key))
                {
                    order++;
                    continue;
                }

                if (!sources.TryAdd(key, new TurnInlayTaskToolPartSource(toolPart)))
                {
                    sources.Remove(key);
                    sourceOrder.Remove(key);
                    ambiguousKeys.Add(key);
                    order++;
                    continue;
                }

                sourceOrder[key] = order++;
            }
        }

        return new TurnInlayTaskToolPartIndex(sources, ambiguousKeys, sourceOrder,
            messages.Where(message => !string.IsNullOrWhiteSpace(message.Id)).Select(message => message.Id.Trim()).ToHashSet(StringComparer.Ordinal));
    }
}

internal sealed record TurnInlaySessionBoundTaskEligibility(
    bool IsEligible,
    string Reason,
    TurnInlayTaskToolPartSource? Source = null,
    bool IsVerifiedReceipt = false,
    TurnInlayTaskInputAgentProvenance InputAgentProvenance = TurnInlayTaskInputAgentProvenance.Absent,
    TurnInlayTaskInputClassification InputClassification = TurnInlayTaskInputClassification.Unknown)
{
    public static TurnInlaySessionBoundTaskEligibility Reject(string reason) => new(false, reason);
}

internal static class TurnInlaySessionBoundTaskEligibilityEvaluator
{
    public static TurnInlaySessionBoundTaskEligibility Evaluate(
        string? activeSessionId,
        TurnInlayChildTaskLifecycle lifecycle,
        TurnInlayTaskToolPartIndex toolParts)
    {
        if (lifecycle.Authority is not (TurnInlayTaskBindingAuthority.ExactLiveOrigin or TurnInlayTaskBindingAuthority.VerifiedCompletedReceipt))
        {
            return TurnInlaySessionBoundTaskEligibility.Reject("control.binding-authority-rejected");
        }

        if (string.IsNullOrWhiteSpace(lifecycle.OriginAgent))
        {
            return TurnInlaySessionBoundTaskEligibility.Reject("control.origin-agent-missing");
        }

        if (lifecycle.OriginBackground is null)
        {
            return TurnInlaySessionBoundTaskEligibility.Reject("control.background-task");
        }

        if (string.IsNullOrWhiteSpace(activeSessionId))
        {
            return TurnInlaySessionBoundTaskEligibility.Reject("control.no-active-session-id");
        }

        if (string.IsNullOrWhiteSpace(lifecycle.ParentSessionId)
            || !string.Equals(lifecycle.ParentSessionId.Trim(), activeSessionId.Trim(), StringComparison.Ordinal))
        {
            return TurnInlaySessionBoundTaskEligibility.Reject("control.lifecycle-parent-not-active");
        }

        if (string.IsNullOrWhiteSpace(lifecycle.SourceMessageId) || string.IsNullOrWhiteSpace(lifecycle.ToolCallId))
        {
            return TurnInlaySessionBoundTaskEligibility.Reject("control.transcript-tool-not-found");
        }

        var isVerifiedReceipt = lifecycle.Authority == TurnInlayTaskBindingAuthority.VerifiedCompletedReceipt;
        if (isVerifiedReceipt)
        {
            if (lifecycle.Status != TurnInlayToolStatus.Completed || !string.IsNullOrWhiteSpace(lifecycle.ChildSession.SessionId))
            {
                return TurnInlaySessionBoundTaskEligibility.Reject("control.invalid-verified-receipt");
            }
        }
        else
        {
            if (lifecycle.ChildSession.TaskOriginAmbiguous
                || string.IsNullOrWhiteSpace(lifecycle.ChildSession.SessionId)
                || string.IsNullOrWhiteSpace(lifecycle.ChildSession.ParentSessionId))
            {
                return TurnInlaySessionBoundTaskEligibility.Reject("control.invalid-session-bound-task");
            }

            if (!string.Equals(lifecycle.ChildSession.ParentSessionId.Trim(), lifecycle.ParentSessionId.Trim(), StringComparison.Ordinal)
                || !string.IsNullOrWhiteSpace(lifecycle.ChildSession.SourceMessageId)
                    && !string.Equals(lifecycle.ChildSession.SourceMessageId.Trim(), lifecycle.SourceMessageId.Trim(), StringComparison.Ordinal)
                || !string.IsNullOrWhiteSpace(lifecycle.ChildSession.SourceToolCallId)
                    && !string.Equals(lifecycle.ChildSession.SourceToolCallId.Trim(), lifecycle.ToolCallId.Trim(), StringComparison.Ordinal))
            {
                return TurnInlaySessionBoundTaskEligibility.Reject("control.child-parent-source-mismatch");
            }
        }

        var sourceKey = new TurnInlayToolKey(lifecycle.SourceMessageId.Trim(), lifecycle.ToolCallId.Trim());
        if (toolParts.AmbiguousKeys.Contains(sourceKey))
        {
            return TurnInlaySessionBoundTaskEligibility.Reject("control.transcript-task-tool-ambiguous");
        }

        if (!toolParts.Sources.TryGetValue(sourceKey, out var source))
        {
            // The native receipt survives transcript archival. It is navigation/lifecycle
            // authority, not permission to fabricate an original tool body.
            var origin = lifecycle.ChildSession.TaskOrigin;
            if (!isVerifiedReceipt
                && lifecycle.InvocationActivityAuthorized
                && !toolParts.VisibleMessageIds.Contains(sourceKey.MessageId)
                && !lifecycle.ChildSession.TaskOriginAmbiguous
                && origin is not null
                && origin.ParentSessionId == lifecycle.ParentSessionId
                && origin.SourceMessageId == lifecycle.SourceMessageId
                && origin.ToolCallId == lifecycle.ToolCallId
                && origin.ChildSessionId == lifecycle.ChildSession.SessionId
                && !string.IsNullOrWhiteSpace(origin.ChildTurnMessageId)
                && origin.ChildTurnMessageId == lifecycle.ChildTurnMessageId
                && origin.Agent == lifecycle.OriginAgent
                && origin.Background == lifecycle.OriginBackground
                && lifecycle.OriginAgentProvenance != TurnInlayTaskOriginAgentProvenance.Malformed
                && lifecycle.InputAgentProvenance != TurnInlayTaskInputAgentProvenance.Malformed
                && lifecycle.InputClassification is TurnInlayTaskInputClassification.Fresh or TurnInlayTaskInputClassification.Supplied)
                return new(true, "control.published-independent-invocation", null, false,
                    lifecycle.InputAgentProvenance, lifecycle.InputClassification);
            return TurnInlaySessionBoundTaskEligibility.Reject("control.transcript-tool-not-found");
        }

        if (isVerifiedReceipt && source.ToolPart.Status != TurnInlayToolStatus.Completed)
        {
            return TurnInlaySessionBoundTaskEligibility.Reject("control.status-mismatch");
        }

        var facts = TurnInlayToolPresentation.ResolveFacts(source.ToolPart);
        var normalizedOriginAgent = TurnInlayToolPresentation.BoundText(
            lifecycle.OriginAgent,
            TurnInlayToolPresentation.MaxFieldTextElements);
        if (string.IsNullOrEmpty(normalizedOriginAgent))
        {
            return TurnInlaySessionBoundTaskEligibility.Reject("control.origin-agent-missing");
        }

        if (lifecycle.OriginAgentProvenance == TurnInlayTaskOriginAgentProvenance.Malformed)
        {
            return TurnInlaySessionBoundTaskEligibility.Reject("control.origin-agent-provenance-malformed");
        }

        var normalizedInputAgent = TurnInlayToolPresentation.BoundText(
            facts.SubagentType,
            TurnInlayToolPresentation.MaxFieldTextElements);
        var sourceInputAgentProvenance = facts.InputAgentProvenance == TurnInlayTaskInputAgentProvenance.Absent
            && !string.IsNullOrEmpty(normalizedInputAgent)
                ? TurnInlayTaskInputAgentProvenance.Valid
                : facts.InputAgentProvenance;
        var inputAgentProvenance = lifecycle.InputAgentProvenance == TurnInlayTaskInputAgentProvenance.Absent
            ? sourceInputAgentProvenance
            : lifecycle.InputAgentProvenance;
        if (inputAgentProvenance == TurnInlayTaskInputAgentProvenance.Malformed)
        {
            return TurnInlaySessionBoundTaskEligibility.Reject("control.input-agent-provenance-malformed");
        }

        if (lifecycle.InputAgentProvenance == TurnInlayTaskInputAgentProvenance.Valid
            && sourceInputAgentProvenance != TurnInlayTaskInputAgentProvenance.Valid)
        {
            return TurnInlaySessionBoundTaskEligibility.Reject("control.input-agent-provenance-mismatch");
        }

        if (!isVerifiedReceipt)
        {
            if (facts.BackgroundMalformed || facts.Background == true && lifecycle.OriginBackground != true)
            {
                return TurnInlaySessionBoundTaskEligibility.Reject("control.background-input");
            }

            if (inputAgentProvenance == TurnInlayTaskInputAgentProvenance.Valid
                && (string.IsNullOrEmpty(normalizedInputAgent)
                    || !string.Equals(normalizedInputAgent, normalizedOriginAgent, StringComparison.OrdinalIgnoreCase)))
            {
                return TurnInlaySessionBoundTaskEligibility.Reject("control.input-origin-agent-mismatch");
            }
        }

        if (!TryResolveInputClassification(
                lifecycle.InputClassification,
                facts.TaskInputClassification,
                out var inputClassification,
                out var classificationReason))
        {
            return TurnInlaySessionBoundTaskEligibility.Reject(classificationReason);
        }

        return new TurnInlaySessionBoundTaskEligibility(
            true,
            "control.published",
            source,
            isVerifiedReceipt,
            inputAgentProvenance,
            inputClassification);
    }

    private static bool TryResolveInputClassification(
        TurnInlayTaskInputClassification lifecycleClassification,
        TurnInlayTaskInputClassification sourceClassification,
        out TurnInlayTaskInputClassification effectiveClassification,
        out string rejectionReason)
    {
        if (lifecycleClassification == TurnInlayTaskInputClassification.Unknown)
        {
            effectiveClassification = sourceClassification;
            rejectionReason = "control.input-classification-unresolved";
            return sourceClassification != TurnInlayTaskInputClassification.Unknown;
        }

        effectiveClassification = lifecycleClassification;
        if (sourceClassification != TurnInlayTaskInputClassification.Unknown
            && sourceClassification != lifecycleClassification)
        {
            rejectionReason = "control.input-classification-conflict";
            return false;
        }

        rejectionReason = string.Empty;
        return true;
    }
}
