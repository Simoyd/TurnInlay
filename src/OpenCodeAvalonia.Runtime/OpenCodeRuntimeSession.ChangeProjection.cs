using System.Collections.Immutable;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

public sealed partial class OpenCodeRuntimeSession
{
    private const OpenCodeSessionChangeKind AllPublicSessionProjectionChangeKinds =
        OpenCodeSessionChangeKind.State
        | OpenCodeSessionChangeKind.Transcript
        | OpenCodeSessionChangeKind.Approval
        | OpenCodeSessionChangeKind.Question
        | OpenCodeSessionChangeKind.ToolActivity
        | OpenCodeSessionChangeKind.Children
        | OpenCodeSessionChangeKind.Capabilities
        | OpenCodeSessionChangeKind.TaskProgress
        | OpenCodeSessionChangeKind.Error
        | OpenCodeSessionChangeKind.Title;

    private async ValueTask<PublicStateCommit<T>> MutatePublicStateAsync<T>(
        Func<T> mutation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mutation);

        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return MutatePublicStateUnderLock(mutation);
        }
        finally
        {
            _stateLock.Release();
        }
    }

    private PublicStateCommit<T> MutatePublicStateUnderLock<T>(Func<T> mutation)
    {
        ArgumentNullException.ThrowIfNull(mutation);

        var before = CapturePublicSessionProjection();
        var result = mutation();
        return new PublicStateCommit<T>(
            result,
            GetPublicSessionChangeKind(before, CapturePublicSessionProjection()));
    }

    private RuntimePublicSessionProjection BeginPublicStateCommitUnderLock() =>
        CapturePublicSessionProjection();

    private OpenCodeSessionChangeKind CompletePublicStateCommitUnderLock(RuntimePublicSessionProjection before) =>
        GetPublicSessionChangeKind(before, CapturePublicSessionProjection());

    private readonly record struct PublicStateCommit<T>(
        T Result,
        OpenCodeSessionChangeKind ChangeKind);

    private RuntimePublicSessionProjection CapturePublicSessionProjection() => new(
        SessionId,
        new RuntimeStateProjection(
            State,
            StatusText,
            IsBusy,
            CanCancel,
            CanSubmitActiveRunPrompt,
            new RuntimeStagedContextStatusProjection(
                StagedContextStatus.Count,
                StagedContextStatus.ByteCount,
                StagedContextStatus.EstimatedTokenCount)),
        new RuntimeTranscriptProjection(
            ProjectValues(Messages, ProjectMessage),
            ProjectTranscriptBaseline(TranscriptBaseline),
            ProjectCompactionRegionBody(SelectedCompactionRegion),
            RuntimeStringSetProjection.Capture(_physicallyRetiredTranscriptOwnerIds)),
        new RuntimeApprovalProjection(
            ProjectApproval(PendingApproval),
            ProjectApproval(RoutedPendingApproval)),
        new RuntimeQuestionProjection(
            ProjectQuestion(PendingQuestion),
            ProjectQuestion(RoutedPendingQuestion)),
        new RuntimeToolActivityLaneProjection(
            ProjectValues(ToolActivities, ProjectToolActivity),
            RuntimeValueMapProjection<RuntimeSessionBoundTaskKeyProjection, RuntimeTaskActivitySummaryProjection>.Capture(
                ChildTaskActivitySummaries,
                static key => new RuntimeSessionBoundTaskKeyProjection(
                    key.ParentSessionId,
                    key.SourceMessageId,
                    key.ToolCallId),
                ProjectTaskActivitySummary)),
        new RuntimeChildrenProjection(
            ProjectValues(GetChildTaskLifecycles(), ProjectChildTaskLifecycle),
            ProjectValues(Capabilities.ChildSessions, ProjectSessionReference)),
        ProjectCapabilities(Capabilities),
        ProjectValues(TodoItems, ProjectTodoItem),
        LastError,
        NormalizePublicTitle(Title));

    private static OpenCodeSessionChangeKind GetPublicSessionChangeKind(
        RuntimePublicSessionProjection before,
        RuntimePublicSessionProjection after)
    {
        if (!string.Equals(before.SessionId, after.SessionId, StringComparison.Ordinal))
        {
            return AllPublicSessionProjectionChangeKinds;
        }

        var changeKind = OpenCodeSessionChangeKind.None;
        if (before.State != after.State)
        {
            changeKind |= OpenCodeSessionChangeKind.State;
        }

        if (before.Transcript != after.Transcript)
        {
            changeKind |= OpenCodeSessionChangeKind.Transcript;
        }

        if (before.Approval != after.Approval)
        {
            changeKind |= OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.State;
        }

        if (before.Question != after.Question)
        {
            changeKind |= OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.State;
        }

        if (before.ToolActivity != after.ToolActivity)
        {
            changeKind |= OpenCodeSessionChangeKind.ToolActivity;
        }

        if (before.Children != after.Children)
        {
            changeKind |= OpenCodeSessionChangeKind.Children;
        }

        if (before.Capabilities != after.Capabilities)
        {
            changeKind |= OpenCodeSessionChangeKind.Capabilities;
        }

        if (before.TodoItems != after.TodoItems)
        {
            changeKind |= OpenCodeSessionChangeKind.TaskProgress;
        }

        if (!string.Equals(before.LastError, after.LastError, StringComparison.Ordinal))
        {
            changeKind |= OpenCodeSessionChangeKind.Error;
        }

        if (!string.Equals(before.Title, after.Title, StringComparison.Ordinal))
        {
            changeKind |= OpenCodeSessionChangeKind.Title;
        }

        return changeKind;
    }

    private static string? NormalizePublicTitle(string? title) =>
        string.IsNullOrWhiteSpace(title) ? null : title.Trim();

    private static RuntimeValueArrayProjection<TProjection> ProjectValues<TSource, TProjection>(
        IEnumerable<TSource> source,
        Func<TSource, TProjection> projector) =>
        RuntimeValueArrayProjection<TProjection>.Capture(source.Select(projector));

    private static RuntimeModelSelectionProjection? ProjectModelSelection(OpenCodeModelSelection? model) =>
        model is null
            ? null
            : new RuntimeModelSelectionProjection(model.ProviderId, model.ModelId, model.Variant);

    private static RuntimeTaskOriginProjection? ProjectTaskOrigin(OpenCodeTaskOrigin? origin) =>
        origin is null
            ? null
            : new RuntimeTaskOriginProjection(
                origin.ParentSessionId,
                origin.SourceMessageId,
                origin.ToolCallId,
                origin.ChildSessionId,
                origin.Agent,
                origin.Background,
                origin.ChildTurnMessageId,
                origin.AgentProvenance);

    private static RuntimeSessionReferenceProjection ProjectSessionReference(OpenCodeSessionReference reference) => new(
        reference.SessionId,
        reference.ParentSessionId,
        reference.Title,
        reference.Description,
        reference.Agent,
        ProjectModelSelection(reference.Model),
        reference.SourceMessageId,
        reference.SourceToolCallId,
        ProjectTaskOrigin(reference.TaskOrigin),
        reference.TaskOriginAmbiguous);

    private static RuntimeChildTaskLifecycleProjection ProjectChildTaskLifecycle(OpenCodeChildTaskLifecycle lifecycle) => new(
        ProjectSessionReference(lifecycle.ChildSession),
        lifecycle.ParentSessionId,
        lifecycle.SourceMessageId,
        lifecycle.ToolCallId,
        lifecycle.Status,
        lifecycle.ChildTurnMessageId,
        lifecycle.InvocationActivityAuthorized,
        lifecycle.Authority,
        lifecycle.OriginAgent,
        lifecycle.OriginAgentProvenance,
        lifecycle.OriginBackground,
        lifecycle.VerifiedDescription,
        lifecycle.InputClassification,
        lifecycle.InputAgentProvenance);

    private static RuntimeTaskActivitySummaryProjection ProjectTaskActivitySummary(OpenCodeTaskActivitySummary summary) => new(
        summary.ToolName,
        summary.Status,
        summary.Title,
        summary.Kind,
        summary.ToolCallCount,
        summary.Duration,
        summary.RetryAttempt);

    private static RuntimeCompactionRegionDescriptorProjection? ProjectCompactionRegionDescriptor(
        OpenCodeCompactionRegionDescriptor? descriptor) =>
        descriptor is null
            ? null
            : new RuntimeCompactionRegionDescriptorProjection(
                descriptor.StartMessageId,
                descriptor.StartCreatedAt,
                descriptor.MarkerId,
                descriptor.MarkerCreatedAt,
                descriptor.PhysicalMessageCount,
                descriptor.SemanticMessageCount,
                descriptor.SummaryMessageId,
                descriptor.SummaryPreview,
                descriptor.PrecedingSummaryMessageId);

    private static RuntimeTranscriptSemanticRowProjection ProjectTranscriptSemanticRow(OpenCodeTranscriptSemanticRow row) => new(
        row.StableId,
        row.Kind,
        ProjectMessage(row.Message),
        row.OwnerMarkerId,
        row.SourceMessageId);

    private static RuntimeTranscriptBaselineProjection ProjectTranscriptBaseline(OpenCodeTranscriptBaseline baseline) => new(
        ProjectValues(baseline.Regions, static descriptor => ProjectCompactionRegionDescriptor(descriptor)!.Value),
        ProjectValues(baseline.CurrentRows, ProjectTranscriptSemanticRow));

    private static RuntimeCompactionRegionBodyProjection ProjectCompactionRegionBody(OpenCodeCompactionRegionBody body) => new(
        ProjectCompactionRegionDescriptor(body.Descriptor),
        body.Status,
        ProjectValues(body.Messages, ProjectMessage),
        body.Error,
        ProjectValues(body.Rows, ProjectTranscriptSemanticRow),
        body.PrecedingSummaryRow is null ? null : ProjectTranscriptSemanticRow(body.PrecedingSummaryRow));

    private static RuntimeTodoItemProjection ProjectTodoItem(OpenCodeTodoItem item) => new(
        item.Content,
        item.Status,
        item.Priority,
        item.RawStatus,
        item.RawPriority);

    private static RuntimeToolActivityProjection ProjectToolActivity(OpenCodeToolActivity activity) => new(
        activity.CallId,
        activity.ToolName,
        activity.Status,
        activity.Title,
        activity.Summary,
        activity.Timestamp,
        activity.SourceMessageId);

    private static RuntimeApprovalRequestProjection? ProjectApproval(OpenCodeApprovalRequest? request) =>
        request is null
            ? null
            : new RuntimeApprovalRequestProjection(
                request.RequestId,
                request.SessionId,
                request.Permission,
                RuntimeValueArrayProjection<string>.Capture(request.Patterns),
                request.ToolCallId,
                request.MessageId,
                RuntimeStringMapProjection.Capture(request.Metadata));

    private static RuntimeQuestionRequestProjection? ProjectQuestion(OpenCodeQuestionRequest? request) =>
        request is null
            ? null
            : new RuntimeQuestionRequestProjection(
                request.RequestId,
                request.SessionId,
                ProjectValues(
                    request.Questions,
                    static prompt => new RuntimeQuestionPromptProjection(
                        prompt.Header,
                        prompt.Question,
                        ProjectValues(
                            prompt.Options,
                            static option => new RuntimeQuestionOptionProjection(option.Label, option.Description)),
                        prompt.AllowsMultiple,
                        prompt.AllowsCustomAnswer)),
                request.ToolCallId,
                request.MessageId);

    private static RuntimeSessionCapabilitiesProjection ProjectCapabilities(OpenCodeSessionCapabilities capabilities) => new(
        capabilities.SupportsModelSelection,
        capabilities.SupportsVariantSelection,
        capabilities.SupportsMarkdown,
        capabilities.SupportsReasoning,
        capabilities.SupportsCompactionMarkers,
        capabilities.SupportsApprovalHandling,
        capabilities.SupportsDiagnostics,
        capabilities.SupportsMessageActions,
        capabilities.SupportsAgentSelection,
        capabilities.SupportsAgentMentions,
        capabilities.SupportsFileMentions,
        capabilities.SupportsSlashCommands,
        capabilities.SupportsShellCommands,
        capabilities.SupportsChildSessions,
        capabilities.SupportsCompactionRecall,
        capabilities.SupportsRuntimeActions,
        capabilities.SupportsTaskProgress,
        capabilities.SupportsStagedContext,
        capabilities.SupportsVisibleContextHistory,
        capabilities.SupportsSessionCatalog,
        capabilities.SupportsActiveRunPromptFollowUp,
        capabilities.VisibleContextHistoryRouteState,
        capabilities.StagedContextRouteState,
        capabilities.CompactionRecallRouteState,
        capabilities.TaskProgressRouteState,
        capabilities.SessionCatalogRouteState,
        capabilities.ProviderCatalogRouteState,
        ProjectValues(
            capabilities.AvailableModels,
            static model => new RuntimeModelOptionProjection(
                model.ProviderId,
                model.ModelId,
                model.DisplayName,
                RuntimeValueArrayProjection<string>.Capture(model.Variants),
                model.SupportsReasoning,
                model.ProviderName,
                model.ContextWindowTokens)),
        ProjectModelSelection(capabilities.CurrentModel),
        RuntimeValueArrayProjection<string>.Capture(capabilities.AvailableVariants),
        capabilities.CurrentVariant,
        ProjectValues(
            capabilities.AvailableAgents,
            static agent => new RuntimeAgentOptionProjection(
                agent.Name,
                agent.Description,
                agent.Mode,
                agent.IsNative,
                agent.IsHidden,
                agent.Color,
                ProjectModelSelection(agent.DefaultModel),
                agent.DefaultVariant)),
        capabilities.CurrentAgent,
        ProjectValues(
            capabilities.AvailableCommands,
            static command => new RuntimeCommandOptionProjection(
                command.Name,
                command.Description,
                command.Source,
                command.Agent,
                command.Model,
                command.RunsAsSubtask,
                RuntimeValueArrayProjection<string>.Capture(command.Hints),
                command.DisabledReason)),
        ProjectValues(capabilities.ChildSessions, ProjectSessionReference),
        ProjectValues(
            capabilities.RuntimeActions,
            static action => new RuntimeActionOptionProjection(
                action.Kind,
                action.DisplayName,
                action.RequiresHostPolicy,
                action.Description,
                action.DisabledReason,
                action.ShareUri?.OriginalString,
                RuntimeValueArrayProjection<string>.Capture(action.SupportedSourceMessageIds))),
        ProjectValues(capabilities.TodoItems, ProjectTodoItem));

    private static RuntimeMessageProjection ProjectMessage(OpenCodeMessage message) => new(
        message.Id,
        message.Role,
        message.CreatedAt,
        ProjectValues(message.Parts, ProjectMessagePart),
        new RuntimeMessageMetadataProjection(
            ProjectModelSelection(message.Metadata.Model),
            message.Metadata.Agent,
            message.Metadata.ParentMessageId,
            message.Metadata.FinishReason,
            message.Metadata.CompletedAt,
            message.Metadata.IsSummaryMessage,
            message.Metadata.Failure),
        ProjectValues(
            message.Diagnostics,
            static diagnostic => new RuntimeDiagnosticItemProjection(diagnostic.Key, diagnostic.Value)),
        message.AvailableActions);

    private static RuntimeMessagePartProjection ProjectMessagePart(OpenCodeMessagePart part) => part switch
    {
        OpenCodeRetryMessagePart retry => new RuntimeMessagePartProjection(RuntimeMessagePartKind.Retry, Retry: retry),
        OpenCodeTextMessagePart text => new RuntimeMessagePartProjection(
            RuntimeMessagePartKind.Text,
            text.Text,
            text.Format,
            text.IsSynthetic,
            StringMap: RuntimeStringMapProjection.Capture(text.Metadata)),
        OpenCodeReasoningMessagePart reasoning => new RuntimeMessagePartProjection(
            RuntimeMessagePartKind.Reasoning,
            reasoning.Text,
            reasoning.Format,
            StartedAt: reasoning.StartedAt,
            CompletedAt: reasoning.CompletedAt),
        OpenCodeCompactionMessagePart compaction => new RuntimeMessagePartProjection(
            RuntimeMessagePartKind.Compaction,
            Flag1: compaction.IsAutomatic,
            Flag2: compaction.IsOverflow,
            Value1: compaction.MarkerId,
            Value2: compaction.TailStartMessageId),
        OpenCodeFileMessagePart file => new RuntimeMessagePartProjection(
            RuntimeMessagePartKind.File,
            Value1: file.Target,
            Value2: file.MimeType,
            Value3: file.FileName),
        OpenCodeToolMessagePart tool => new RuntimeMessagePartProjection(
            RuntimeMessagePartKind.Tool,
            Value1: tool.CallId,
            Value2: tool.ToolName,
            Value3: tool.Title,
            Value4: tool.Summary,
            Value5: tool.ErrorText,
            Value6: tool.Input,
            ToolStatus: tool.Status,
            StringMap: RuntimeStringMapProjection.Capture(tool.Details),
            ToolDisplay: ProjectToolDisplay(tool.DisplayDescriptor),
            ToolFacts: ProjectToolFacts(tool.PresentationFacts)),
        OpenCodeChildSessionMessagePart child => new RuntimeMessagePartProjection(
            RuntimeMessagePartKind.ChildSession,
            SessionReference: ProjectSessionReference(child.Reference)),
        _ => throw new InvalidOperationException($"Unsupported public message part type {part.GetType().FullName}."),
    };

    private static RuntimeToolDisplayProjection? ProjectToolDisplay(OpenCodeToolDisplayDescriptor? display) =>
        display is null
            ? null
            : new RuntimeToolDisplayProjection(
                display.Header,
                display.Title,
                display.StatusText,
                ProjectValues(
                    display.Details,
                    static detail => new RuntimeToolDisplayDetailProjection(detail.Label, detail.Value)),
                display.PatchProgress is null
                    ? null
                    : new RuntimeToolPatchProgressProjection(
                        display.PatchProgress.PhaseText,
                        display.PatchProgress.SummaryText,
                        ProjectValues(
                            display.PatchProgress.Files,
                            static file => new RuntimeToolPatchProgressFileProjection(
                                file.Path,
                                file.Action,
                                file.Additions,
                                file.Deletions))));

    private static RuntimeToolPresentationFactsProjection? ProjectToolFacts(OpenCodeToolPresentationFacts? facts) =>
        facts is null
            ? null
            : new RuntimeToolPresentationFactsProjection(
                facts.Description,
                facts.Command,
                facts.Pattern,
                facts.Path,
                facts.FilePath,
                facts.Url,
                facts.Query,
                facts.SearchProvider,
                facts.Name,
                facts.SubagentType,
                facts.InputAgentProvenance,
                facts.Offset,
                facts.Limit,
                facts.MatchCount,
                facts.QuestionCount,
                facts.ReplaceAll,
                facts.Background,
                facts.BackgroundMalformed,
                facts.TaskChildSessionId,
                facts.TaskParentSessionId,
                facts.TaskSuppliedSessionId,
                facts.TaskChildTurnMessageId,
                facts.TaskMetadataTitle,
                facts.TaskMetadataDescription,
                facts.TaskMetadataAgent,
                ProjectModelSelection(facts.TaskMetadataModel),
                facts.TaskMetadataBackground,
                facts.TaskMetadataMalformed,
                facts.TaskInputClassification);

    private readonly record struct RuntimePublicSessionProjection(
        string SessionId,
        RuntimeStateProjection State,
        RuntimeTranscriptProjection Transcript,
        RuntimeApprovalProjection Approval,
        RuntimeQuestionProjection Question,
        RuntimeToolActivityLaneProjection ToolActivity,
        RuntimeChildrenProjection Children,
        RuntimeSessionCapabilitiesProjection Capabilities,
        RuntimeValueArrayProjection<RuntimeTodoItemProjection> TodoItems,
        string? LastError,
        string? Title);

    private readonly record struct RuntimeStateProjection(
        OpenCodeSessionState State,
        string StatusText,
        bool IsBusy,
        bool CanCancel,
        bool CanSubmitActiveRunPrompt,
        RuntimeStagedContextStatusProjection StagedContextStatus);

    private readonly record struct RuntimeStagedContextStatusProjection(int Count, long ByteCount, long EstimatedTokenCount);

    private readonly record struct RuntimeTranscriptProjection(
        RuntimeValueArrayProjection<RuntimeMessageProjection> Messages,
        RuntimeTranscriptBaselineProjection Baseline,
        RuntimeCompactionRegionBodyProjection SelectedRegion,
        RuntimeStringSetProjection PhysicallyRetiredOwnerIds);

    private readonly record struct RuntimeApprovalProjection(
        RuntimeApprovalRequestProjection? Pending,
        RuntimeApprovalRequestProjection? Routed);

    private readonly record struct RuntimeQuestionProjection(
        RuntimeQuestionRequestProjection? Pending,
        RuntimeQuestionRequestProjection? Routed);

    private readonly record struct RuntimeToolActivityLaneProjection(
        RuntimeValueArrayProjection<RuntimeToolActivityProjection> Activities,
        RuntimeValueMapProjection<RuntimeSessionBoundTaskKeyProjection, RuntimeTaskActivitySummaryProjection> ChildSummaries);

    private readonly record struct RuntimeChildrenProjection(
        RuntimeValueArrayProjection<RuntimeChildTaskLifecycleProjection> Lifecycles,
        RuntimeValueArrayProjection<RuntimeSessionReferenceProjection> References);

    private readonly record struct RuntimeModelSelectionProjection(string ProviderId, string ModelId, string? Variant);

    private readonly record struct RuntimeModelOptionProjection(
        string ProviderId,
        string ModelId,
        string DisplayName,
        RuntimeValueArrayProjection<string> Variants,
        bool SupportsReasoning,
        string ProviderName,
        long? ContextWindowTokens);

    private readonly record struct RuntimeAgentOptionProjection(
        string Name,
        string? Description,
        OpenCodeAgentMode Mode,
        bool IsNative,
        bool IsHidden,
        string? Color,
        RuntimeModelSelectionProjection? DefaultModel,
        string? DefaultVariant);

    private readonly record struct RuntimeCommandOptionProjection(
        string Name,
        string? Description,
        OpenCodeCommandSource Source,
        string? Agent,
        string? Model,
        bool? RunsAsSubtask,
        RuntimeValueArrayProjection<string> Hints,
        string? DisabledReason);

    private readonly record struct RuntimeTaskOriginProjection(
        string ParentSessionId,
        string SourceMessageId,
        string ToolCallId,
        string ChildSessionId,
        string? Agent,
        bool Background,
        string? ChildTurnMessageId,
        OpenCodeTaskOriginAgentProvenance AgentProvenance);

    private readonly record struct RuntimeSessionReferenceProjection(
        string SessionId,
        string? ParentSessionId,
        string? Title,
        string? Description,
        string? Agent,
        RuntimeModelSelectionProjection? Model,
        string? SourceMessageId,
        string? SourceToolCallId,
        RuntimeTaskOriginProjection? TaskOrigin,
        bool TaskOriginAmbiguous);

    private readonly record struct RuntimeChildTaskLifecycleProjection(
        RuntimeSessionReferenceProjection ChildSession,
        string ParentSessionId,
        string SourceMessageId,
        string ToolCallId,
        OpenCodeToolStatus Status,
        string? ChildTurnMessageId,
        bool InvocationActivityAuthorized,
        OpenCodeTaskBindingAuthority Authority,
        string? OriginAgent,
        OpenCodeTaskOriginAgentProvenance OriginAgentProvenance,
        bool? OriginBackground,
        string? VerifiedDescription,
        OpenCodeTaskInputClassification InputClassification,
        OpenCodeTaskInputAgentProvenance InputAgentProvenance);

    // Observation timestamps alone do not alter the Controls presentation contract.
    private readonly record struct RuntimeTaskActivitySummaryProjection(
        string ToolName,
        OpenCodeToolStatus Status,
        string? Title,
        OpenCodeTaskActivitySummaryKind Kind,
        int? ToolCallCount,
        TimeSpan? Duration,
        int? RetryAttempt);

    private readonly record struct RuntimeSessionBoundTaskKeyProjection(
        string ParentSessionId,
        string SourceMessageId,
        string ToolCallId);

    private readonly record struct RuntimeCompactionRegionDescriptorProjection(
        string StartMessageId,
        DateTimeOffset StartCreatedAt,
        string MarkerId,
        DateTimeOffset MarkerCreatedAt,
        int PhysicalMessageCount,
        int SemanticMessageCount,
        string SummaryMessageId,
        string SummaryPreview,
        string? PrecedingSummaryMessageId);

    private readonly record struct RuntimeTranscriptSemanticRowProjection(
        string StableId,
        OpenCodeTranscriptSemanticRowKind Kind,
        RuntimeMessageProjection Message,
        string? OwnerMarkerId,
        string? SourceMessageId);

    private readonly record struct RuntimeTranscriptBaselineProjection(
        RuntimeValueArrayProjection<RuntimeCompactionRegionDescriptorProjection> Regions,
        RuntimeValueArrayProjection<RuntimeTranscriptSemanticRowProjection> CurrentRows);

    private readonly record struct RuntimeCompactionRegionBodyProjection(
        RuntimeCompactionRegionDescriptorProjection? Descriptor,
        OpenCodeCompactionRegionBodyStatus Status,
        RuntimeValueArrayProjection<RuntimeMessageProjection> Messages,
        string? Error,
        RuntimeValueArrayProjection<RuntimeTranscriptSemanticRowProjection> Rows,
        RuntimeTranscriptSemanticRowProjection? PrecedingSummaryRow);

    private readonly record struct RuntimeTodoItemProjection(
        string Content,
        OpenCodeTodoStatus Status,
        OpenCodeTodoPriority Priority,
        string? RawStatus,
        string? RawPriority);

    private readonly record struct RuntimeActionOptionProjection(
        OpenCodeRuntimeActionKind Kind,
        string DisplayName,
        bool RequiresHostPolicy,
        string? Description,
        string? DisabledReason,
        string? ShareUri,
        RuntimeValueArrayProjection<string> SupportedSourceMessageIds);

    private readonly record struct RuntimeToolActivityProjection(
        string CallId,
        string ToolName,
        OpenCodeToolStatus Status,
        string? Title,
        string? Summary,
        DateTimeOffset Timestamp,
        string? SourceMessageId);

    private readonly record struct RuntimeApprovalRequestProjection(
        string RequestId,
        string SessionId,
        string Permission,
        RuntimeValueArrayProjection<string> Patterns,
        string? ToolCallId,
        string? MessageId,
        RuntimeStringMapProjection Metadata);

    private readonly record struct RuntimeQuestionOptionProjection(string Label, string Description);

    private readonly record struct RuntimeQuestionPromptProjection(
        string Header,
        string Question,
        RuntimeValueArrayProjection<RuntimeQuestionOptionProjection> Options,
        bool AllowsMultiple,
        bool AllowsCustomAnswer);

    private readonly record struct RuntimeQuestionRequestProjection(
        string RequestId,
        string SessionId,
        RuntimeValueArrayProjection<RuntimeQuestionPromptProjection> Questions,
        string? ToolCallId,
        string? MessageId);

    private readonly record struct RuntimeSessionCapabilitiesProjection(
        bool SupportsModelSelection,
        bool SupportsVariantSelection,
        bool SupportsMarkdown,
        bool SupportsReasoning,
        bool SupportsCompactionMarkers,
        bool SupportsApprovalHandling,
        bool SupportsDiagnostics,
        bool SupportsMessageActions,
        bool SupportsAgentSelection,
        bool SupportsAgentMentions,
        bool SupportsFileMentions,
        bool SupportsSlashCommands,
        bool SupportsShellCommands,
        bool SupportsChildSessions,
        bool SupportsCompactionRecall,
        bool SupportsRuntimeActions,
        bool SupportsTaskProgress,
        bool SupportsStagedContext,
        bool SupportsVisibleContextHistory,
        bool SupportsSessionCatalog,
        bool SupportsActiveRunPromptFollowUp,
        OpenCodeRuntimeRouteSupport VisibleContextHistoryRouteState,
        OpenCodeRuntimeRouteSupport StagedContextRouteState,
        OpenCodeRuntimeRouteSupport CompactionRecallRouteState,
        OpenCodeRuntimeRouteSupport TaskProgressRouteState,
        OpenCodeRuntimeRouteSupport SessionCatalogRouteState,
        OpenCodeRuntimeRouteSupport ProviderCatalogRouteState,
        RuntimeValueArrayProjection<RuntimeModelOptionProjection> AvailableModels,
        RuntimeModelSelectionProjection? CurrentModel,
        RuntimeValueArrayProjection<string> AvailableVariants,
        string? CurrentVariant,
        RuntimeValueArrayProjection<RuntimeAgentOptionProjection> AvailableAgents,
        string? CurrentAgent,
        RuntimeValueArrayProjection<RuntimeCommandOptionProjection> AvailableCommands,
        RuntimeValueArrayProjection<RuntimeSessionReferenceProjection> ChildSessions,
        RuntimeValueArrayProjection<RuntimeActionOptionProjection> RuntimeActions,
        RuntimeValueArrayProjection<RuntimeTodoItemProjection> TodoItems);

    private readonly record struct RuntimeMessageMetadataProjection(
        RuntimeModelSelectionProjection? Model,
        string? Agent,
        string? ParentMessageId,
        string? FinishReason,
        DateTimeOffset? CompletedAt,
        bool IsSummaryMessage,
        OpenCodeMessageFailure? Failure);

    private readonly record struct RuntimeDiagnosticItemProjection(string Key, string Value);

    private readonly record struct RuntimeToolDisplayDetailProjection(string Label, string Value);

    private readonly record struct RuntimeToolPatchProgressFileProjection(
        string Path,
        string? Action,
        int? Additions,
        int? Deletions);

    private readonly record struct RuntimeToolPatchProgressProjection(
        string? PhaseText,
        string? SummaryText,
        RuntimeValueArrayProjection<RuntimeToolPatchProgressFileProjection> Files);

    private readonly record struct RuntimeToolDisplayProjection(
        string? Header,
        string? Title,
        string? StatusText,
        RuntimeValueArrayProjection<RuntimeToolDisplayDetailProjection> Details,
        RuntimeToolPatchProgressProjection? PatchProgress);

    private readonly record struct RuntimeToolPresentationFactsProjection(
        string? Description,
        string? Command,
        string? Pattern,
        string? Path,
        string? FilePath,
        string? Url,
        string? Query,
        string? SearchProvider,
        string? Name,
        string? SubagentType,
        OpenCodeTaskInputAgentProvenance InputAgentProvenance,
        long? Offset,
        long? Limit,
        int? MatchCount,
        int? QuestionCount,
        bool? ReplaceAll,
        bool? Background,
        bool BackgroundMalformed,
        string? TaskChildSessionId,
        string? TaskParentSessionId,
        string? TaskSuppliedSessionId,
        string? TaskChildTurnMessageId,
        string? TaskMetadataTitle,
        string? TaskMetadataDescription,
        string? TaskMetadataAgent,
        RuntimeModelSelectionProjection? TaskMetadataModel,
        bool? TaskMetadataBackground,
        bool TaskMetadataMalformed,
        OpenCodeTaskInputClassification TaskInputClassification);

    private enum RuntimeMessagePartKind
    {
        Retry,
        Text,
        Reasoning,
        Compaction,
        File,
        Tool,
        ChildSession,
    }

    private readonly record struct RuntimeMessagePartProjection(
        RuntimeMessagePartKind Kind,
        string? Text = null,
        OpenCodeTextFormat TextFormat = default,
        bool Flag1 = false,
        bool Flag2 = false,
        string? Value1 = null,
        string? Value2 = null,
        string? Value3 = null,
        string? Value4 = null,
        string? Value5 = null,
        string? Value6 = null,
        DateTimeOffset? StartedAt = null,
        DateTimeOffset? CompletedAt = null,
        OpenCodeToolStatus ToolStatus = default,
        RuntimeStringMapProjection StringMap = default,
        RuntimeToolDisplayProjection? ToolDisplay = null,
        RuntimeToolPresentationFactsProjection? ToolFacts = null,
        RuntimeSessionReferenceProjection? SessionReference = null,
        OpenCodeRetryMessagePart? Retry = null);

    private readonly record struct RuntimeMessageProjection(
        string Id,
        OpenCodeMessageRole Role,
        DateTimeOffset CreatedAt,
        RuntimeValueArrayProjection<RuntimeMessagePartProjection> Parts,
        RuntimeMessageMetadataProjection Metadata,
        RuntimeValueArrayProjection<RuntimeDiagnosticItemProjection> Diagnostics,
        OpenCodeMessageActionAvailability AvailableActions);

    private readonly struct RuntimeValueArrayProjection<T> : IEquatable<RuntimeValueArrayProjection<T>>
    {
        private readonly ImmutableArray<T> _values;

        private RuntimeValueArrayProjection(ImmutableArray<T> values)
        {
            _values = values;
        }

        public static RuntimeValueArrayProjection<T> Capture(IEnumerable<T> values) =>
            new(values.ToImmutableArray());

        public bool Equals(RuntimeValueArrayProjection<T> other) =>
            Values.SequenceEqual(other.Values, EqualityComparer<T>.Default);

        public override bool Equals(object? obj) =>
            obj is RuntimeValueArrayProjection<T> other && Equals(other);

        public override int GetHashCode() => 0;

        public static bool operator ==(RuntimeValueArrayProjection<T> left, RuntimeValueArrayProjection<T> right) =>
            left.Equals(right);

        public static bool operator !=(RuntimeValueArrayProjection<T> left, RuntimeValueArrayProjection<T> right) =>
            !left.Equals(right);

        private ImmutableArray<T> Values => _values.IsDefault ? ImmutableArray<T>.Empty : _values;
    }

    private readonly struct RuntimeStringMapProjection : IEquatable<RuntimeStringMapProjection>
    {
        private readonly ImmutableDictionary<string, string>? _values;

        private RuntimeStringMapProjection(ImmutableDictionary<string, string> values)
        {
            _values = values;
        }

        public static RuntimeStringMapProjection Capture(IEnumerable<KeyValuePair<string, string>> values) =>
            new(values.ToImmutableDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal));

        public bool Equals(RuntimeStringMapProjection other)
        {
            var left = _values ?? ImmutableDictionary<string, string>.Empty;
            var right = other._values ?? ImmutableDictionary<string, string>.Empty;
            return left.Count == right.Count
                && left.All(pair => right.TryGetValue(pair.Key, out var value)
                    && string.Equals(pair.Value, value, StringComparison.Ordinal));
        }

        public override bool Equals(object? obj) => obj is RuntimeStringMapProjection other && Equals(other);

        public override int GetHashCode() => 0;

        public static bool operator ==(RuntimeStringMapProjection left, RuntimeStringMapProjection right) => left.Equals(right);

        public static bool operator !=(RuntimeStringMapProjection left, RuntimeStringMapProjection right) => !left.Equals(right);
    }

    private readonly struct RuntimeStringSetProjection : IEquatable<RuntimeStringSetProjection>
    {
        private readonly ImmutableHashSet<string>? _values;

        private RuntimeStringSetProjection(ImmutableHashSet<string> values)
        {
            _values = values;
        }

        public static RuntimeStringSetProjection Capture(IEnumerable<string> values) =>
            new(values.ToImmutableHashSet(StringComparer.Ordinal));

        public bool Equals(RuntimeStringSetProjection other) =>
            (_values ?? ImmutableHashSet<string>.Empty).SetEquals(other._values ?? ImmutableHashSet<string>.Empty);

        public override bool Equals(object? obj) => obj is RuntimeStringSetProjection other && Equals(other);

        public override int GetHashCode() => 0;

        public static bool operator ==(RuntimeStringSetProjection left, RuntimeStringSetProjection right) => left.Equals(right);

        public static bool operator !=(RuntimeStringSetProjection left, RuntimeStringSetProjection right) => !left.Equals(right);
    }

    private readonly struct RuntimeValueMapProjection<TKey, TValue> : IEquatable<RuntimeValueMapProjection<TKey, TValue>>
        where TKey : notnull
    {
        private readonly ImmutableDictionary<TKey, TValue>? _values;

        private RuntimeValueMapProjection(ImmutableDictionary<TKey, TValue> values)
        {
            _values = values;
        }

        public static RuntimeValueMapProjection<TKey, TValue> Capture<TSourceKey, TSourceValue>(
            IEnumerable<KeyValuePair<TSourceKey, TSourceValue>> values,
            Func<TSourceKey, TKey> keyProjector,
            Func<TSourceValue, TValue> valueProjector)
            where TSourceKey : notnull =>
            new(values.ToImmutableDictionary(
                pair => keyProjector(pair.Key),
                pair => valueProjector(pair.Value)));

        public bool Equals(RuntimeValueMapProjection<TKey, TValue> other)
        {
            var left = _values ?? ImmutableDictionary<TKey, TValue>.Empty;
            var right = other._values ?? ImmutableDictionary<TKey, TValue>.Empty;
            return left.Count == right.Count
                && left.All(pair => right.TryGetValue(pair.Key, out var value)
                    && EqualityComparer<TValue>.Default.Equals(pair.Value, value));
        }

        public override bool Equals(object? obj) =>
            obj is RuntimeValueMapProjection<TKey, TValue> other && Equals(other);

        public override int GetHashCode() => 0;

        public static bool operator ==(
            RuntimeValueMapProjection<TKey, TValue> left,
            RuntimeValueMapProjection<TKey, TValue> right) => left.Equals(right);

        public static bool operator !=(
            RuntimeValueMapProjection<TKey, TValue> left,
            RuntimeValueMapProjection<TKey, TValue> right) => !left.Equals(right);
    }
}
