using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed record OpenCodeTaskToolPartSource(OpenCodeToolMessagePart ToolPart);

internal sealed class OpenCodeTaskToolPartIndex
{
    private OpenCodeTaskToolPartIndex(
        IReadOnlyDictionary<OpenCodeToolKey, OpenCodeTaskToolPartSource> sources,
        IReadOnlySet<OpenCodeToolKey> ambiguousKeys,
        IReadOnlyDictionary<OpenCodeToolKey, int> sourceOrder,
        IReadOnlySet<string> visibleMessageIds)
    {
        Sources = sources;
        AmbiguousKeys = ambiguousKeys;
        SourceOrder = sourceOrder;
        VisibleMessageIds = visibleMessageIds;
    }

    public IReadOnlyDictionary<OpenCodeToolKey, OpenCodeTaskToolPartSource> Sources { get; }

    public IReadOnlySet<OpenCodeToolKey> AmbiguousKeys { get; }

    public IReadOnlyDictionary<OpenCodeToolKey, int> SourceOrder { get; }
    public IReadOnlySet<string> VisibleMessageIds { get; }

    public static OpenCodeTaskToolPartIndex Create(IReadOnlyList<OpenCodeMessage> messages)
    {
        var sources = new Dictionary<OpenCodeToolKey, OpenCodeTaskToolPartSource>();
        var sourceOrder = new Dictionary<OpenCodeToolKey, int>();
        var ambiguousKeys = new HashSet<OpenCodeToolKey>();
        var order = 0;
        foreach (var message in messages)
        {
            if (string.IsNullOrWhiteSpace(message.Id))
            {
                continue;
            }

            foreach (var toolPart in message.Parts.OfType<OpenCodeToolMessagePart>())
            {
                if (!OpenCodeToolIdentity.Is(toolPart.ToolName, "task")
                    || string.IsNullOrWhiteSpace(toolPart.CallId))
                {
                    continue;
                }

                var key = new OpenCodeToolKey(message.Id.Trim(), toolPart.CallId.Trim());
                if (ambiguousKeys.Contains(key))
                {
                    order++;
                    continue;
                }

                if (!sources.TryAdd(key, new OpenCodeTaskToolPartSource(toolPart)))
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

        return new OpenCodeTaskToolPartIndex(sources, ambiguousKeys, sourceOrder,
            messages.Where(message => !string.IsNullOrWhiteSpace(message.Id)).Select(message => message.Id.Trim()).ToHashSet(StringComparer.Ordinal));
    }
}

internal sealed record OpenCodeSessionBoundTaskEligibility(
    bool IsEligible,
    string Reason,
    OpenCodeTaskToolPartSource? Source = null,
    bool IsVerifiedReceipt = false,
    OpenCodeTaskInputAgentProvenance InputAgentProvenance = OpenCodeTaskInputAgentProvenance.Absent,
    OpenCodeTaskInputClassification InputClassification = OpenCodeTaskInputClassification.Unknown)
{
    public static OpenCodeSessionBoundTaskEligibility Reject(string reason) => new(false, reason);
}

internal static class OpenCodeSessionBoundTaskEligibilityEvaluator
{
    public static OpenCodeSessionBoundTaskEligibility Evaluate(
        string? activeSessionId,
        OpenCodeChildTaskLifecycle lifecycle,
        OpenCodeTaskToolPartIndex toolParts)
    {
        if (lifecycle.Authority is not (OpenCodeTaskBindingAuthority.ExactLiveOrigin or OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt))
        {
            return OpenCodeSessionBoundTaskEligibility.Reject("control.binding-authority-rejected");
        }

        if (string.IsNullOrWhiteSpace(lifecycle.OriginAgent))
        {
            return OpenCodeSessionBoundTaskEligibility.Reject("control.origin-agent-missing");
        }

        if (lifecycle.OriginBackground is null)
        {
            return OpenCodeSessionBoundTaskEligibility.Reject("control.background-task");
        }

        if (string.IsNullOrWhiteSpace(activeSessionId))
        {
            return OpenCodeSessionBoundTaskEligibility.Reject("control.no-active-session-id");
        }

        if (string.IsNullOrWhiteSpace(lifecycle.ParentSessionId)
            || !string.Equals(lifecycle.ParentSessionId.Trim(), activeSessionId.Trim(), StringComparison.Ordinal))
        {
            return OpenCodeSessionBoundTaskEligibility.Reject("control.lifecycle-parent-not-active");
        }

        if (string.IsNullOrWhiteSpace(lifecycle.SourceMessageId) || string.IsNullOrWhiteSpace(lifecycle.ToolCallId))
        {
            return OpenCodeSessionBoundTaskEligibility.Reject("control.transcript-tool-not-found");
        }

        var isVerifiedReceipt = lifecycle.Authority == OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt;
        if (isVerifiedReceipt)
        {
            if (lifecycle.Status != OpenCodeToolStatus.Completed || !string.IsNullOrWhiteSpace(lifecycle.ChildSession.SessionId))
            {
                return OpenCodeSessionBoundTaskEligibility.Reject("control.invalid-verified-receipt");
            }
        }
        else
        {
            if (lifecycle.ChildSession.TaskOriginAmbiguous
                || string.IsNullOrWhiteSpace(lifecycle.ChildSession.SessionId)
                || string.IsNullOrWhiteSpace(lifecycle.ChildSession.ParentSessionId))
            {
                return OpenCodeSessionBoundTaskEligibility.Reject("control.invalid-session-bound-task");
            }

            if (!string.Equals(lifecycle.ChildSession.ParentSessionId.Trim(), lifecycle.ParentSessionId.Trim(), StringComparison.Ordinal)
                || !string.IsNullOrWhiteSpace(lifecycle.ChildSession.SourceMessageId)
                    && !string.Equals(lifecycle.ChildSession.SourceMessageId.Trim(), lifecycle.SourceMessageId.Trim(), StringComparison.Ordinal)
                || !string.IsNullOrWhiteSpace(lifecycle.ChildSession.SourceToolCallId)
                    && !string.Equals(lifecycle.ChildSession.SourceToolCallId.Trim(), lifecycle.ToolCallId.Trim(), StringComparison.Ordinal))
            {
                return OpenCodeSessionBoundTaskEligibility.Reject("control.child-parent-source-mismatch");
            }
        }

        var sourceKey = new OpenCodeToolKey(lifecycle.SourceMessageId.Trim(), lifecycle.ToolCallId.Trim());
        if (toolParts.AmbiguousKeys.Contains(sourceKey))
        {
            return OpenCodeSessionBoundTaskEligibility.Reject("control.transcript-task-tool-ambiguous");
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
                && lifecycle.OriginAgentProvenance != OpenCodeTaskOriginAgentProvenance.Malformed
                && lifecycle.InputAgentProvenance != OpenCodeTaskInputAgentProvenance.Malformed
                && lifecycle.InputClassification is OpenCodeTaskInputClassification.Fresh or OpenCodeTaskInputClassification.Supplied)
                return new(true, "control.published-independent-invocation", null, false,
                    lifecycle.InputAgentProvenance, lifecycle.InputClassification);
            return OpenCodeSessionBoundTaskEligibility.Reject("control.transcript-tool-not-found");
        }

        if (isVerifiedReceipt && source.ToolPart.Status != OpenCodeToolStatus.Completed)
        {
            return OpenCodeSessionBoundTaskEligibility.Reject("control.status-mismatch");
        }

        var facts = OpenCodeToolPresentation.ResolveFacts(source.ToolPart);
        var normalizedOriginAgent = OpenCodeToolPresentation.BoundText(
            lifecycle.OriginAgent,
            OpenCodeToolPresentation.MaxFieldTextElements);
        if (string.IsNullOrEmpty(normalizedOriginAgent))
        {
            return OpenCodeSessionBoundTaskEligibility.Reject("control.origin-agent-missing");
        }

        if (lifecycle.OriginAgentProvenance == OpenCodeTaskOriginAgentProvenance.Malformed)
        {
            return OpenCodeSessionBoundTaskEligibility.Reject("control.origin-agent-provenance-malformed");
        }

        var normalizedInputAgent = OpenCodeToolPresentation.BoundText(
            facts.SubagentType,
            OpenCodeToolPresentation.MaxFieldTextElements);
        var sourceInputAgentProvenance = facts.InputAgentProvenance == OpenCodeTaskInputAgentProvenance.Absent
            && !string.IsNullOrEmpty(normalizedInputAgent)
                ? OpenCodeTaskInputAgentProvenance.Valid
                : facts.InputAgentProvenance;
        var inputAgentProvenance = lifecycle.InputAgentProvenance == OpenCodeTaskInputAgentProvenance.Absent
            ? sourceInputAgentProvenance
            : lifecycle.InputAgentProvenance;
        if (inputAgentProvenance == OpenCodeTaskInputAgentProvenance.Malformed)
        {
            return OpenCodeSessionBoundTaskEligibility.Reject("control.input-agent-provenance-malformed");
        }

        if (lifecycle.InputAgentProvenance == OpenCodeTaskInputAgentProvenance.Valid
            && sourceInputAgentProvenance != OpenCodeTaskInputAgentProvenance.Valid)
        {
            return OpenCodeSessionBoundTaskEligibility.Reject("control.input-agent-provenance-mismatch");
        }

        if (!isVerifiedReceipt)
        {
            if (facts.BackgroundMalformed || facts.Background == true && lifecycle.OriginBackground != true)
            {
                return OpenCodeSessionBoundTaskEligibility.Reject("control.background-input");
            }

            if (inputAgentProvenance == OpenCodeTaskInputAgentProvenance.Valid
                && (string.IsNullOrEmpty(normalizedInputAgent)
                    || !string.Equals(normalizedInputAgent, normalizedOriginAgent, StringComparison.OrdinalIgnoreCase)))
            {
                return OpenCodeSessionBoundTaskEligibility.Reject("control.input-origin-agent-mismatch");
            }
        }

        if (!TryResolveInputClassification(
                lifecycle.InputClassification,
                facts.TaskInputClassification,
                out var inputClassification,
                out var classificationReason))
        {
            return OpenCodeSessionBoundTaskEligibility.Reject(classificationReason);
        }

        return new OpenCodeSessionBoundTaskEligibility(
            true,
            "control.published",
            source,
            isVerifiedReceipt,
            inputAgentProvenance,
            inputClassification);
    }

    private static bool TryResolveInputClassification(
        OpenCodeTaskInputClassification lifecycleClassification,
        OpenCodeTaskInputClassification sourceClassification,
        out OpenCodeTaskInputClassification effectiveClassification,
        out string rejectionReason)
    {
        if (lifecycleClassification == OpenCodeTaskInputClassification.Unknown)
        {
            effectiveClassification = sourceClassification;
            rejectionReason = "control.input-classification-unresolved";
            return sourceClassification != OpenCodeTaskInputClassification.Unknown;
        }

        effectiveClassification = lifecycleClassification;
        if (sourceClassification != OpenCodeTaskInputClassification.Unknown
            && sourceClassification != lifecycleClassification)
        {
            rejectionReason = "control.input-classification-conflict";
            return false;
        }

        rejectionReason = string.Empty;
        return true;
    }
}
