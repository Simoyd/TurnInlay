using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using TurnInlay.Core;
using TurnInlay.Runtime;

namespace TurnInlay.Controls;

internal readonly record struct TurnInlayMessageRenderOptions(
    bool ShowMarkdown,
    bool ShowReasoning,
    bool ShowCompactionMarkers,
    bool ShowCompactionRecall,
    bool ShowDiagnostics,
    bool ShowMessageActions,
    bool AllowGranularActions,
    bool ShowChildSessions,
    IReadOnlySet<string> CompleteFinalOutputMessageIds,
    TurnInlayTranscriptToolReplacementContext ReplacementContext)
{
    public static TurnInlayMessageRenderOptions Create(
        TurnInlaySessionCapabilities capabilities,
        TurnInlayFeatureToggles toggles,
        bool diagnosticsEnabled,
        IReadOnlySet<string> completeFinalOutputMessageIds)
    {
        return new TurnInlayMessageRenderOptions(
            toggles.ShowMarkdown && capabilities.SupportsMarkdown,
            toggles.ShowReasoning && capabilities.SupportsReasoning,
            toggles.ShowCompactionMarkers && capabilities.SupportsCompactionMarkers,
            toggles.ShowCompactionRecall && capabilities.SupportsCompactionRecall,
            toggles.ShowDiagnostics && diagnosticsEnabled && capabilities.SupportsDiagnostics,
            toggles.ShowMessageActions && capabilities.SupportsMessageActions,
            true,
            toggles.ShowChildSessions,
            completeFinalOutputMessageIds,
            TurnInlayTranscriptToolReplacementContext.Empty);
    }
}

internal sealed record TurnInlayMessageRenderCacheEntry(
    int Dependencies,
    TurnInlayPreparedMessageDescription Description,
    long EstimatedBytes);

internal sealed record TurnInlayMarkdownRenderCacheEntry(TurnInlayMarkdownParseResult Result, long EstimatedBytes)
{
    internal HashSet<string> Owners { get; } = new(StringComparer.Ordinal);
}

internal readonly record struct TurnInlayMarkdownRenderRequest(string MessageId, int BlockOrdinal, string Markdown);

// Pure, immutable preparation data. No bindable detail instances or deferred factories.
internal sealed record TurnInlayPreparedMessageDescription(
    TurnInlayMessage Source,
    int Fingerprint,
    IReadOnlyList<TurnInlayMessagePart> Parts,
    IReadOnlyList<TurnInlayMarkdownRenderRequest> Markdown);

internal sealed class TurnInlayMessageRenderState
{
    // Weak identity keys reuse immutable body hashes without extending retained-body lifetime.
    private static readonly ConditionalWeakTable<string, RetainedContentHash> RetainedContentHashes = new();
    private sealed record RetainedContentHash(int Value);
    private const string EmptyProtocolAssistantNoticeText = "Response opened. No visible Content.";
    private const string HostVisibleContextMetadataSource = "host_visible_context";
    private const string RuntimeTerminalPromptMetadataSourceKey = "source";
    private const string RuntimeTerminalPromptErrorSource = "turninlay_runtime_prompt_error";
    private const string RuntimeTerminalPromptInterruptedSource = "turninlay_runtime_prompt_interrupted";
    private const int LargeGeneratedContextCollapseThreshold = 16 * 1024;
    private const int GeneratedContextPreviewLength = 640;

    private TurnInlayMessageRenderState(
        int fingerprint,
        string role,
        string timestamp,
        bool showHeader,
        IReadOnlyList<string> textSegments,
        IReadOnlyList<TurnInlayTextBlockViewItem> textBlocks,
        IReadOnlyList<TurnInlayTranscriptBlockViewItem> blocks,
        IReadOnlyList<string> reasoningSegments,
        IReadOnlyList<TurnInlayToolDetailViewItem> toolSegments,
        IReadOnlyList<TurnInlayCompactionMarkerViewItem> compactionSegments,
        IReadOnlyList<TurnInlaySessionReference> childSessions,
        IReadOnlyList<TurnInlayExternalTargetViewItem> files,
        IReadOnlyList<TurnInlayDiagnosticViewItem> diagnosticItems,
        TurnInlayMessageActionAvailability actions,
        string plainText,
        TurnInlayExternalTargetViewItem? primaryExternalTarget,
        bool isSummaryMessage,
        bool canHostPendingPromptActivityIndicator,
        bool isQueued,
        bool usesTightTrailingSpacing,
        string? turnFooterText)
    {
        Fingerprint = fingerprint;
        Role = role;
        Timestamp = timestamp;
        ShowHeader = showHeader;
        TextSegments = textSegments;
        TextBlocks = textBlocks;
        Blocks = blocks;
        ReasoningSegments = reasoningSegments;
        ToolSegments = toolSegments;
        CompactionSegments = compactionSegments;
        ChildSessions = childSessions;
        Files = files;
        DiagnosticItems = diagnosticItems;
        Actions = actions;
        PlainText = plainText;
        PrimaryExternalTarget = primaryExternalTarget;
        IsSummaryMessage = isSummaryMessage;
        CanHostPendingPromptActivityIndicator = canHostPendingPromptActivityIndicator;
        IsQueued = isQueued;
        UsesTightTrailingSpacing = usesTightTrailingSpacing;
        TurnFooterText = turnFooterText;
    }

    public int Fingerprint { get; }

    public string Role { get; }

    public string Timestamp { get; }

    public bool ShowHeader { get; }

    public IReadOnlyList<string> TextSegments { get; }

    public IReadOnlyList<TurnInlayTextBlockViewItem> TextBlocks { get; }

    public IReadOnlyList<TurnInlayTranscriptBlockViewItem> Blocks { get; }

    public IReadOnlyList<string> ReasoningSegments { get; }

    public IReadOnlyList<TurnInlayToolDetailViewItem> ToolSegments { get; }

    public IReadOnlyList<TurnInlayCompactionMarkerViewItem> CompactionSegments { get; }

    public IReadOnlyList<TurnInlaySessionReference> ChildSessions { get; }

    public IReadOnlyList<TurnInlayExternalTargetViewItem> Files { get; }

    public IReadOnlyList<TurnInlayDiagnosticViewItem> DiagnosticItems { get; }

    public TurnInlayMessageActionAvailability Actions { get; }

    public string PlainText { get; }

    public TurnInlayExternalTargetViewItem? PrimaryExternalTarget { get; }

    public bool IsSummaryMessage { get; }

    public bool CanHostPendingPromptActivityIndicator { get; }

    public bool IsQueued { get; }
    public string PendingStatusText { get; init; } = string.Empty;

    public bool UsesTightTrailingSpacing { get; }

    public string? TurnFooterText { get; }

    public static TurnInlayMessageRenderState Create(
        TurnInlayMessage message,
        TurnInlayMessageRenderOptions options,
        int fingerprint,
        bool suppressEmptyAssistantNotice,
        Func<TurnInlayMarkdownRenderRequest, TurnInlayMarkdownParseResult> getMarkdownParseResult,
        Action<TurnInlayToolDetailViewItem> restoreToolExpansionOverride,
        Action<ITurnInlayExpandableTranscriptDetail> restoreTranscriptDetailExpansionOverride,
        TurnInlayPreparedMessageDescription? description = null,
        IReadOnlyDictionary<TurnInlayMarkdownRenderRequest, TurnInlayPreparedMarkdownData>? preparedMarkdown = null)
    {
        if (IsSyntheticWorkingMessage(message))
        {
            var workingPart = message.Parts.OfType<TurnInlayWorkingSpanMessagePart>().FirstOrDefault();
            var hiddenMessages = workingPart?.Messages ?? Array.Empty<TurnInlayMessage>();
            var working = new TurnInlayWorkingSpanViewItem(TurnInlayTranscriptProjectionKeys.CreateWorkingExpansionKey(message.Id), hiddenMessages,
                workingPart?.DisplayText ?? "Working");
            restoreTranscriptDetailExpansionOverride(working);
            return new TurnInlayMessageRenderState(
                fingerprint,
                nameof(TurnInlayMessageRole.Assistant),
                string.Empty,
                false,
                Array.Empty<string>(),
                Array.Empty<TurnInlayTextBlockViewItem>(),
                [TurnInlayTranscriptBlockViewItem.CreateWorking(message.Id, working)],
                Array.Empty<string>(),
                Array.Empty<TurnInlayToolDetailViewItem>(),
                Array.Empty<TurnInlayCompactionMarkerViewItem>(),
                Array.Empty<TurnInlaySessionReference>(),
                Array.Empty<TurnInlayExternalTargetViewItem>(),
                Array.Empty<TurnInlayDiagnosticViewItem>(),
                TurnInlayMessageActionAvailability.None,
                string.Empty,
                null,
                false,
                false,
                false,
                true,
                null);
        }

        if (IsSyntheticCompactionSummaryMessage(message))
        {
            var summaryPart = message.Parts.OfType<TurnInlayCompactionSummaryMessagePart>().First();
            var summary = new TurnInlayCompactionSummaryViewItem(
                TurnInlayTranscriptProjectionKeys.CreateCompactionSummaryExpansionKey(message.Id),
                summaryPart.SummaryPreview,
                summaryPart.Descriptor,
                options.ShowCompactionRecall);
            restoreTranscriptDetailExpansionOverride(summary);
            return new TurnInlayMessageRenderState(
                fingerprint,
                nameof(TurnInlayMessageRole.Assistant),
                string.Empty,
                false,
                Array.Empty<string>(),
                Array.Empty<TurnInlayTextBlockViewItem>(),
                [TurnInlayTranscriptBlockViewItem.CreateCompactionSummary(message.Id, summary)],
                Array.Empty<string>(),
                Array.Empty<TurnInlayToolDetailViewItem>(),
                Array.Empty<TurnInlayCompactionMarkerViewItem>(),
                Array.Empty<TurnInlaySessionReference>(),
                Array.Empty<TurnInlayExternalTargetViewItem>(),
                Array.Empty<TurnInlayDiagnosticViewItem>(),
                TurnInlayMessageActionAvailability.None,
                summaryPart.SummaryPreview,
                null,
                false,
                false,
                false,
                false,
                null);
        }

        var visualMessageId = message.Id;
        var segment = message.Parts.OfType<TurnInlayRetrySegmentMessagePart>().FirstOrDefault();
        var source = segment?.Source ?? message;
        var prefix = segment is null ? Array.Empty<TurnInlayMessagePart>() : source.Parts.Take(segment.Start).ToArray();
        var isLastSegment = segment is null || segment.End == source.Parts.Count
            && !(source.Parts.LastOrDefault() is TurnInlayRetryMessagePart { StartedAt: not null } lastRetry
                  && (lastRetry.NextAttemptMessageId is null || lastRetry.NextAttemptMessageId == source.Id)
                  && segment.Preceding?.SourcePartId != lastRetry.SourcePartId);
        if (segment is not null)
        {
            message = source with
            {
                Parts = source.Parts.Skip(segment.Start).Take(segment.End - segment.Start).ToArray(),
                Metadata = source.Metadata with { Failure = isLastSegment ? source.Metadata.Failure : null },
                AvailableActions = segment.Start == 0 ? source.AvailableActions : TurnInlayMessageActionAvailability.None,
            };
        }

        var textSegments = message.Parts
            .OfType<TurnInlayTextMessagePart>()
            .Select(part => part.Text)
            .Where(static text => !string.IsNullOrWhiteSpace(text))
            .ToArray();
        var textBlocks = new List<TurnInlayTextBlockViewItem>();
        var reasoningSegments = new List<string>();
        var toolSegments = new List<TurnInlayToolDetailViewItem>();
        var compactionSegments = new List<TurnInlayCompactionMarkerViewItem>();
        var childSessions = new List<TurnInlaySessionReference>();
        var files = new List<TurnInlayExternalTargetViewItem>();
        var blocks = new List<TurnInlayTranscriptBlockViewItem>();
        var textBlockOrdinal = segment?.Start ?? 0;
        var reasoningOrdinal = prefix.OfType<TurnInlayReasoningMessagePart>().Count();
        var toolOrdinal = prefix.OfType<TurnInlayToolMessagePart>().Count();
        var compactionOrdinal = prefix.OfType<TurnInlayCompactionMessagePart>().Count();
        var fileOrdinal = prefix.OfType<TurnInlayFileMessagePart>().Count();
        var generatedContextOrdinal = prefix.OfType<TurnInlayTextMessagePart>().Count(ShouldCollapseGeneratedContext);

        if (segment?.Preceding is { } preceding)
        {
            blocks.Add(TurnInlayTranscriptBlockViewItem.CreateProtocolNotice(message.Id, RetryLabel(preceding)));
        }

        void AddText(TurnInlayTextMessagePart part)
        {
            var formattedAsMarkdown = options.ShowMarkdown && part.Format == TurnInlayTextFormat.Markdown;
            var text = part.Text;
            var request = new TurnInlayMarkdownRenderRequest(visualMessageId, textBlockOrdinal, text);
            var prepared = formattedAsMarkdown ? preparedMarkdown?.GetValueOrDefault(request) : null;
            var rendered = prepared?.Blocks ?? (formattedAsMarkdown
                ? getMarkdownParseResult(new TurnInlayMarkdownRenderRequest(visualMessageId, textBlockOrdinal, text)).Bind(message.Id)
                : [TurnInlayTextBlockViewItem.CreateParagraph(message.Id, text)]);
            if (prepared is null && !options.AllowGranularActions)
            {
                rendered = rendered.Select(static block => block.WithoutGranularActions()).ToArray();
            }
            textBlocks.AddRange(rendered);
            blocks.Add(TurnInlayTranscriptBlockViewItem.CreateText(message.Id, textBlockOrdinal++, rendered, text, options.AllowGranularActions, formattedAsMarkdown, prepared?.Rendered));
        }

        foreach (var part in description?.Parts ?? CoalesceDisplayParts(message, options))
        {
            switch (part)
            {
                case TurnInlaySkillMessagePart { Mention: null } skill:
                    var skillLabel = "Skill: " + skill.Name;
                    var skillText = TurnInlayTextBlockViewItem.CreateParagraph(message.Id, skillLabel);
                    textBlocks.Add(skillText);
                    textSegments = textSegments.Append(skillLabel).ToArray();
                    blocks.Add(TurnInlayTranscriptBlockViewItem.CreateText(message.Id, textBlockOrdinal++, [skillText], skillLabel));
                    break;
                case TurnInlayRetryMessagePart retry:
                    var retryState = retry.StartedAt is not null ? "started"
                        : retry.Disposition == TurnInlayRetryDisposition.Interrupted ? "cancelled before starting"
                        : "was scheduled; start not recorded";
                    blocks.Add(TurnInlayTranscriptBlockViewItem.CreateProviderNotice(message.Id,
                        TurnInlayTranscriptProjectionKeys.CreateRetrySegmentId(message.Id, retry.SourcePartId) + ":notice",
                        $"Attempt failed — {RetryLabel(retry)} {retryState}", retry.Failure.Reason));
                    break;
                case TurnInlayTextMessagePart textPart when !string.IsNullOrWhiteSpace(textPart.Text):
                    if (message.Metadata.BackgroundResult is { } result)
                    {
                        // Typed native notice; its unmodified text remains available only
                        // inside the existing disclosure/copy surface.
                        var detail = new TurnInlayGeneratedContextViewItem(
                            TurnInlayTranscriptProjectionKeys.CreateGeneratedContextExpansionKey(message.Id, generatedContextOrdinal),
                            message.Id, TurnInlayToolPresentation.BoundText(result.Description, TurnInlayToolPresentation.MaxBodyTextElements) ?? "Background result",
                            textPart.Text, string.Empty, Encoding.UTF8.GetByteCount(textPart.Text))
                        { BackgroundResult = result, AllowChildSessionNavigation = options.ShowChildSessions };
                        restoreTranscriptDetailExpansionOverride(detail);
                        blocks.Add(TurnInlayTranscriptBlockViewItem.CreateGeneratedContext(message.Id, generatedContextOrdinal++, detail));
                        break;
                    }

                    if (message.Metadata.Notice is { } notice)
                    {
                        var detail = new TurnInlayGeneratedContextViewItem(
                            TurnInlayTranscriptProjectionKeys.CreateGeneratedContextExpansionKey(message.Id, generatedContextOrdinal),
                            message.Id, notice.Label, textPart.Text, string.Empty, Encoding.UTF8.GetByteCount(textPart.Text))
                        { NativeNotice = notice };
                        restoreTranscriptDetailExpansionOverride(detail);
                        blocks.Add(TurnInlayTranscriptBlockViewItem.CreateGeneratedContext(message.Id, generatedContextOrdinal++, detail));
                        break;
                    }

                    if (TryGetRuntimeTerminalPromptKind(textPart, out var terminalKind))
                    {
                        textBlocks.Add(TurnInlayTextBlockViewItem.CreateParagraph(message.Id, textPart.Text));
                        blocks.Add(terminalKind == RuntimePromptTerminalKind.Error
                            ? TurnInlayTranscriptBlockViewItem.CreatePromptError(message.Id, textBlockOrdinal++, textPart.Text)
                            : TurnInlayTranscriptBlockViewItem.CreatePromptInterrupted(message.Id, textBlockOrdinal++, textPart.Text));
                        break;
                    }

                    if (ShouldCollapseGeneratedContext(textPart))
                    {
                        var generatedContext = CreateGeneratedContext(message.Id, generatedContextOrdinal, textPart);
                        restoreTranscriptDetailExpansionOverride(generatedContext);
                        blocks.Add(TurnInlayTranscriptBlockViewItem.CreateGeneratedContext(message.Id, generatedContextOrdinal++, generatedContext));
                        break;
                    }

                    AddText(textPart);
                    break;
                case TurnInlayReasoningMessagePart reasoningPart when options.ShowReasoning:
                    var sourceReasoningOrdinal = reasoningOrdinal++;
                    var presentation = TurnInlayReasoningPresentation.Create(reasoningPart);
                    if (presentation is not null)
                    {
                        reasoningSegments.Add(reasoningPart.Text);
                        var reasoning = new TurnInlayReasoningViewItem(message.Id, sourceReasoningOrdinal, presentation, options.AllowGranularActions);
                        restoreTranscriptDetailExpansionOverride(reasoning);
                        blocks.Add(TurnInlayTranscriptBlockViewItem.CreateReasoning(message.Id, sourceReasoningOrdinal, reasoning));
                    }
                    break;
                case TurnInlayToolMessagePart toolPart:
                    var tool = TurnInlayToolDetailViewItem.Create(toolPart, message.Id, toolOrdinal++, options.ReplacementContext, options.AllowGranularActions);
                    restoreToolExpansionOverride(tool);
                    toolSegments.Add(tool);
                    blocks.Add(TurnInlayTranscriptBlockViewItem.CreateTool(message.Id, tool));
                    break;
                case TurnInlayCompactionMessagePart compactionPart when options.ShowCompactionMarkers:
                    var compaction = CreateCompactionMarker(compactionPart);
                    compactionSegments.Add(compaction);
                    blocks.Add(TurnInlayTranscriptBlockViewItem.CreateCompaction(message.Id, compactionOrdinal++, compaction));
                    break;
                case TurnInlayChildSessionMessagePart childPart:
                    childSessions.Add(childPart.Reference);
                    blocks.Add(TurnInlayTranscriptBlockViewItem.CreateChildSession(message.Id, childPart.Reference, options.AllowGranularActions));
                    break;
                case TurnInlayFileMessagePart filePart:
                    var file = TurnInlayExternalTargetViewItem.FromFile(filePart, message.Id);
                    file = file with { CanActivate = file.CanActivate && options.AllowGranularActions };
                    files.Add(file);
                    blocks.Add(TurnInlayTranscriptBlockViewItem.CreateFile(message.Id, fileOrdinal++, file, options.AllowGranularActions));
                    break;
            }
        }

        if (message.Metadata.Notice is { } fact && blocks.Count == 0)
        {
            var text = TurnInlayTextBlockViewItem.CreateParagraph(message.Id, fact.Label);
            textBlocks.Add(text);
            blocks.Add(TurnInlayTranscriptBlockViewItem.CreateText(message.Id, textBlockOrdinal++, [text], fact.Label));
        }

        if (message.Metadata.Failure is { } failure)
        {
            var exhausted = source.Parts.OfType<TurnInlayRetryMessagePart>().LastOrDefault() is
                { Disposition: TurnInlayRetryDisposition.Exhausted } terminalRetry ? terminalRetry : null;
            var title = failure.IsInterrupted ? "Interrupted — stopped"
                : exhausted is not null ? $"Prompt failed — stopped after {exhausted.Attempt} {(exhausted.Attempt == 1 ? "retry" : "retries")}"
                : "Prompt failed — stopped";
            blocks.Add(TurnInlayTranscriptBlockViewItem.CreateProviderNotice(message.Id, message.Id + ":failure",
                title, failure.Reason + (exhausted is not null ? " No automatic retries remain." : string.Empty), failure.IsInterrupted));
        }

        if (blocks.Count == 0 && message.Role == TurnInlayMessageRole.Assistant && !suppressEmptyAssistantNotice)
        {
            blocks.Add(TurnInlayTranscriptBlockViewItem.CreateProtocolNotice(message.Id, EmptyProtocolAssistantNoticeText));
        }

        var toolSegmentArray = toolSegments.ToArray();

        var primaryExternalTarget = ResolvePrimaryExternalTarget(textBlocks, files);
        var actions = !options.ShowMessageActions
            ? TurnInlayMessageActionAvailability.None
            : options.AllowGranularActions
                ? message.AvailableActions
                : message.AvailableActions & TurnInlayMessageActionAvailability.Copy;
        var displayRole = ResolveDisplayRole(message.Role, textBlocks.Count, reasoningSegments.Count, toolSegments.Count, compactionSegments.Count, childSessions.Count, files.Count);
        var renderBlocks = AttachMessageActionHosts(blocks, actions);
        var timestamp = message.CreatedAt.LocalDateTime.ToString("g", CultureInfo.CurrentCulture);
        var diagnosticItems = CreateDiagnosticItems(message, options.ShowDiagnostics, timestamp);

        return new TurnInlayMessageRenderState(
            fingerprint,
            displayRole,
            timestamp,
            true,
            textSegments,
            textBlocks.ToArray(),
            renderBlocks,
            reasoningSegments.ToArray(),
            toolSegmentArray,
            compactionSegments.ToArray(),
            childSessions.ToArray(),
            files.ToArray(),
            diagnosticItems,
            actions,
            segment is null ? string.Join(Environment.NewLine, textSegments.Concat(reasoningSegments))
                : string.Join(Environment.NewLine, source.Parts.Select(part => part switch
                {
                    TurnInlayTextMessagePart text => text.Text,
                    TurnInlayReasoningMessagePart reasoning => reasoning.Text,
                    _ => null,
                }).Where(static text => !string.IsNullOrWhiteSpace(text))),
            primaryExternalTarget,
            message.Metadata.IsSummaryMessage,
            DetermineCanHostPendingPromptActivityIndicator(message),
            message.Metadata.PendingInput is not null,
            false,
            isLastSegment && message.Metadata.Failure is null ? CreateTurnFooterText(message, options) : null)
        { PendingStatusText = message.Metadata.PendingInput?.Status.ToString() ?? string.Empty };
    }

    private static string RetryLabel(TurnInlayRetryMessagePart retry) => retry.MaxRetries is { } maximum
        ? $"Retry {retry.Attempt} of {maximum}" : $"Retry {retry.Attempt}";

    internal static TurnInlayPreparedMessageDescription Describe(TurnInlayMessage source, TurnInlayMessageRenderOptions options, bool suppressEmpty, bool streaming)
    {
        var segment = source.Parts.FirstOrDefault() as TurnInlayRetrySegmentMessagePart;
        var message = segment is null ? source : segment.Source with
        { Parts = segment.Source.Parts.Skip(segment.Start).Take(segment.End - segment.Start).ToArray() };
        var parts = CoalesceDisplayParts(message, options);
        var ordinal = segment?.Start ?? 0;
        var requests = new List<TurnInlayMarkdownRenderRequest>();
        foreach (var part in parts)
        {
            if (part is TurnInlaySkillMessagePart { Mention: null }) ordinal++;
            if (part is not TurnInlayTextMessagePart text || string.IsNullOrWhiteSpace(text.Text)) continue;
            if (IsOrdinaryText(message, text))
            {
                if (options.ShowMarkdown && text.Format == TurnInlayTextFormat.Markdown)
                    requests.Add(new(source.Id, ordinal, text.Text));
                ordinal++;
            }
            else if (TryGetRuntimeTerminalPromptKind(text, out _)) ordinal++;
        }
        return new(source, ComputeFingerprint(source, options, suppressEmpty, streaming), parts, requests);
    }

    private static bool IsOrdinaryText(TurnInlayMessage message, TurnInlayTextMessagePart part) =>
        message.Metadata.BackgroundResult is null && message.Metadata.Notice is null
        && !TryGetRuntimeTerminalPromptKind(part, out _) && !ShouldCollapseGeneratedContext(part);

    // The preparer and binder consume this exact ordered/coalesced description.
    // Invisible parts do not split a text run; real render boundaries do.
    private static IReadOnlyList<TurnInlayMessagePart> CoalesceDisplayParts(TurnInlayMessage message, TurnInlayMessageRenderOptions options)
    {
        var result = new List<TurnInlayMessagePart>();
        var pending = new List<TurnInlayTextMessagePart>();
        void Flush()
        {
            if (pending.Count == 0) return;
            result.Add(pending[0] with { Text = string.Join(Environment.NewLine, pending.Select(part => part.Text)) });
            pending.Clear();
        }
        foreach (var part in message.Parts)
        {
            if (part is TurnInlayTextMessagePart text)
            {
                if (string.IsNullOrWhiteSpace(text.Text)) continue;
                if (IsOrdinaryText(message, text))
                {
                    if (pending.Count > 0 && pending[0].Format != text.Format) Flush();
                    pending.Add(text);
                    continue;
                }
            }
            else if (part is TurnInlayReasoningMessagePart reasoning)
            {
                if (!options.ShowReasoning) continue;
                if (TurnInlayReasoningPresentation.Create(reasoning) is null)
                {
                    // Preserve source ordinals without splitting the surrounding text run.
                    result.Add(part);
                    continue;
                }
            }
            else if (part is TurnInlayCompactionMessagePart && !options.ShowCompactionMarkers) continue;
            else if (part is TurnInlaySkillMessagePart { Mention: not null }) continue;
            else if (part is not (TurnInlaySkillMessagePart or TurnInlayRetryMessagePart or TurnInlayToolMessagePart
                         or TurnInlayFileMessagePart or TurnInlayChildSessionMessagePart or TurnInlayCompactionMessagePart)) continue;
            Flush();
            result.Add(part);
        }
        Flush();
        return result.ToArray();
    }

    private static bool DetermineCanHostPendingPromptActivityIndicator(TurnInlayMessage message)
    {
        return message.Role == TurnInlayMessageRole.User
               && (message.Parts.OfType<TurnInlayFileMessagePart>().Any()
                   || message.Parts.OfType<TurnInlayTextMessagePart>().Any(IsRealPromptTextPart));
    }

    private static bool IsRealPromptTextPart(TurnInlayTextMessagePart part)
    {
        return !string.IsNullOrWhiteSpace(part.Text)
               && !part.IsSynthetic
               && !part.IsCompactionContinue
               && !part.IsCompactionReplay
               && (!part.Metadata.TryGetValue("source", out var source)
                   || !string.Equals(source, HostVisibleContextMetadataSource, StringComparison.Ordinal));
    }

    private static IReadOnlyList<TurnInlayDiagnosticViewItem> CreateDiagnosticItems(TurnInlayMessage message, bool showDiagnostics, string timestamp)
    {
        if (!showDiagnostics)
        {
            return Array.Empty<TurnInlayDiagnosticViewItem>();
        }

        var runtimeDiagnostics = message.Diagnostics.Select(TurnInlayDiagnosticViewItem.Create).ToArray();
        if (string.IsNullOrWhiteSpace(timestamp))
        {
            return runtimeDiagnostics;
        }

        var diagnosticItems = new TurnInlayDiagnosticViewItem[runtimeDiagnostics.Length + 1];
        diagnosticItems[0] = new TurnInlayDiagnosticViewItem("Timestamp", timestamp);
        Array.Copy(runtimeDiagnostics, 0, diagnosticItems, 1, runtimeDiagnostics.Length);
        return diagnosticItems;
    }

    private static string? CreateTurnFooterText(TurnInlayMessage message, TurnInlayMessageRenderOptions options)
    {
        if (!ShouldShowTurnFooter(message, options))
        {
            return null;
        }

        var agent = string.IsNullOrWhiteSpace(message.Metadata.Agent) ? null : message.Metadata.Agent.Trim();
        var model = TurnInlayModelDisplayFormatter.FormatConnectorModelVariant(message.Metadata.Model);
        return (agent, model) switch
        {
            (not null, not null) => $"{agent} - {model}",
            (not null, null) => agent,
            (null, not null) => model,
            _ => null,
        };
    }

    private static bool ShouldShowTurnFooter(TurnInlayMessage message, TurnInlayMessageRenderOptions options)
    {
        if (message.Role != TurnInlayMessageRole.Assistant
            || message.Metadata.IsSummaryMessage
            || (string.IsNullOrWhiteSpace(message.Metadata.Agent) && message.Metadata.Model is null))
        {
            return false;
        }

        return IsAcceptedTerminalFinish(message.Metadata.FinishReason)
               || options.CompleteFinalOutputMessageIds.Contains(message.Id);
    }

    internal static bool IsAcceptedTerminalFinish(string? finishReason)
    {
        if (string.IsNullOrWhiteSpace(finishReason))
        {
            return false;
        }

        var normalized = finishReason.Trim().Replace('_', '-').ToLowerInvariant();
        return normalized is not "tool-calls" and not "tool-call" and not "unknown";
    }

    private static bool ShouldCollapseGeneratedContext(TurnInlayTextMessagePart part)
    {
        return part.Text.Length >= LargeGeneratedContextCollapseThreshold
               && part.Metadata.TryGetValue("source", out var source)
               && string.Equals(source, HostVisibleContextMetadataSource, StringComparison.Ordinal);
    }

    private static TurnInlayGeneratedContextViewItem CreateGeneratedContext(string messageId, int ordinal, TurnInlayTextMessagePart part)
    {
        var label = part.Metadata.TryGetValue("label", out var metadataLabel) && !string.IsNullOrWhiteSpace(metadataLabel)
            ? metadataLabel.Trim()
            : "Generated context";
        var preview = part.Text.Length <= GeneratedContextPreviewLength
            ? part.Text
            : part.Text[..GeneratedContextPreviewLength] + "...";
        return new TurnInlayGeneratedContextViewItem(
            TurnInlayTranscriptProjectionKeys.CreateGeneratedContextExpansionKey(messageId, ordinal),
            messageId,
            label,
            part.Text,
            preview,
            Encoding.UTF8.GetByteCount(part.Text));
    }

    private static IReadOnlyList<TurnInlayTranscriptBlockViewItem> AttachMessageActionHosts(
        IReadOnlyList<TurnInlayTranscriptBlockViewItem> blocks,
        TurnInlayMessageActionAvailability actions)
    {
        if (!actions.HasFlag(TurnInlayMessageActionAvailability.Copy)
            || blocks.Count == 0)
        {
            return blocks.ToArray();
        }

        var hostIndex = FindLastMessageActionHost(blocks, static block => block.IsText);
        if (hostIndex < 0)
        {
            hostIndex = FindLastMessageActionHost(blocks, CanHostMessageActionCluster);
        }

        if (hostIndex < 0)
        {
            return blocks.ToArray();
        }

        var attached = new TurnInlayTranscriptBlockViewItem[blocks.Count];
        for (var index = 0; index < blocks.Count; index++)
        {
            var block = blocks[index];
            attached[index] = index == hostIndex ? block.WithMessageActionClusterHost() : block;
        }

        return attached;
    }

    private static bool CanHostMessageActionCluster(TurnInlayTranscriptBlockViewItem block)
    {
        return block.IsText
            || block.IsGeneratedContext
            || block.IsReasoning
            || block.IsTool
            || block.IsChildSession
            || block.IsFile
            || block.IsCompaction
            || block.IsProtocolNotice
            || block.IsPromptError
            || block.IsPromptInterrupted;
    }

    private static int FindLastMessageActionHost(IReadOnlyList<TurnInlayTranscriptBlockViewItem> blocks, Func<TurnInlayTranscriptBlockViewItem, bool> predicate)
    {
        for (var index = blocks.Count - 1; index >= 0; index--)
        {
            if (predicate(blocks[index]))
            {
                return index;
            }
        }

        return -1;
    }

    private static string ResolveDisplayRole(
        TurnInlayMessageRole role,
        int textBlockCount,
        int reasoningCount,
        int toolCount,
        int compactionCount,
        int childSessionCount,
        int fileCount)
    {
        _ = textBlockCount;
        _ = reasoningCount;
        _ = toolCount;
        _ = compactionCount;
        _ = childSessionCount;
        _ = fileCount;
        return role.ToString();
    }

    private static void AddFileFingerprint(ref HashCode hash, TurnInlayFileMessagePart file)
    {
        hash.Add(file.Target, StringComparer.Ordinal);
        hash.Add(file.MimeType, StringComparer.Ordinal);
        hash.Add(file.FileName, StringComparer.Ordinal);
        hash.Add(file.RetainedFile is not null);
        if (file.RetainedFile is not { } retained) return;
        hash.Add(retained.Base64 is not null);
        if (retained.Base64 is { } body)
            hash.Add(RetainedContentHashes.GetValue(body, static text => new(StringComparer.Ordinal.GetHashCode(text))).Value);
        hash.Add(retained.MimeType, StringComparer.Ordinal);
        hash.Add(retained.FileName, StringComparer.Ordinal);
        hash.Add(retained.SourceUri, StringComparer.Ordinal);
        hash.Add(retained.Description, StringComparer.Ordinal);
        hash.Add(retained.Mention);
    }

    public static int ComputeFingerprint(TurnInlayMessage message, TurnInlayMessageRenderOptions options, bool suppressEmptyAssistantNotice, bool useStreamingMarkdown = false)
    {
        var hash = new HashCode();
        hash.Add(message.Id, StringComparer.Ordinal);
        hash.Add(suppressEmptyAssistantNotice);
        hash.Add(useStreamingMarkdown);
        hash.Add(IsSyntheticWorkingMessage(message));
        hash.Add(IsSyntheticCompactionSummaryMessage(message));
        hash.Add((int)message.Role);
        hash.Add(message.CreatedAt.UtcTicks);
        hash.Add(message.Metadata.IsSummaryMessage);
        hash.Add(message.Metadata.Agent, StringComparer.Ordinal);
        hash.Add(message.Metadata.FinishReason, StringComparer.Ordinal);
        hash.Add(message.Metadata.Failure);
        hash.Add(message.Metadata.PendingInput);
        hash.Add(message.Metadata.BackgroundResult);
        hash.Add(message.Metadata.Notice?.Kind);
        hash.Add(message.Metadata.Notice?.Label, StringComparer.Ordinal);
        hash.Add(message.Metadata.Notice?.SkillId, StringComparer.Ordinal);
        hash.Add(message.Metadata.Notice?.PreviousAgent, StringComparer.Ordinal);
        hash.Add(message.Metadata.Notice?.PreviousModel);
        hash.Add(message.Metadata.Notice?.Directory, StringComparer.Ordinal);
        hash.Add(message.Metadata.Notice?.PreviousDirectory, StringComparer.Ordinal);
        foreach (var path in message.Metadata.Notice?.InstructionSources ?? []) hash.Add(path, StringComparer.Ordinal);
        hash.Add(message.Metadata.CompletedAt?.UtcTicks ?? 0L);
        hash.Add(message.Metadata.Model?.ProviderId, StringComparer.Ordinal);
        hash.Add(message.Metadata.Model?.ModelId, StringComparer.Ordinal);
        hash.Add(message.Metadata.Model?.Variant, StringComparer.Ordinal);
        hash.Add(options.CompleteFinalOutputMessageIds.Contains(message.Id));
        hash.Add(CultureInfo.CurrentCulture.Name, StringComparer.Ordinal);
        hash.Add(options.ShowMarkdown);
        hash.Add(options.ShowReasoning);
        hash.Add(options.ShowCompactionMarkers);
        hash.Add(options.ShowCompactionRecall);
        hash.Add(options.ShowDiagnostics);
        hash.Add(options.ShowMessageActions);
        hash.Add(options.AllowGranularActions);
        hash.Add(options.ShowChildSessions);
        hash.Add(options.ReplacementContext.GetMessageFingerprint(message), StringComparer.Ordinal);

        foreach (var part in message.Parts)
        {
            switch (part)
            {
                case TurnInlayRetrySegmentMessagePart segment:
                    hash.Add(segment.Start);
                    hash.Add(segment.End);
                    hash.Add(segment.Preceding);
                    hash.Add(ComputeFingerprint(segment.Source, options, suppressEmptyAssistantNotice, useStreamingMarkdown));
                    break;
                case TurnInlayRetryMessagePart retry:
                    hash.Add(retry);
                    break;
                case TurnInlaySkillMessagePart skill:
                    hash.Add(skill);
                    break;
                case TurnInlayTextMessagePart text:
                    hash.Add(1);
                    hash.Add(text.Text, StringComparer.Ordinal);
                    hash.Add((int)text.Format);
                    hash.Add(text.IsSynthetic);
                    foreach (var detail in text.Metadata.OrderBy(detail => detail.Key, StringComparer.Ordinal))
                    {
                        hash.Add(detail.Key, StringComparer.Ordinal);
                        hash.Add(detail.Value, StringComparer.Ordinal);
                    }
                    break;
                case TurnInlayReasoningMessagePart reasoning when options.ShowReasoning:
                    hash.Add(2);
                    hash.Add(reasoning.Text, StringComparer.Ordinal);
                    hash.Add((int)reasoning.Format);
                    hash.Add(reasoning.StartedAt?.UtcTicks ?? 0L);
                    hash.Add(reasoning.CompletedAt?.UtcTicks ?? 0L);
                    break;
                case TurnInlayCompactionMessagePart compaction when options.ShowCompactionMarkers:
                    hash.Add(3);
                    hash.Add(compaction.IsAutomatic);
                    hash.Add(compaction.IsOverflow);
                    hash.Add(compaction.MarkerId, StringComparer.Ordinal);
                    hash.Add(compaction.TailStartMessageId, StringComparer.Ordinal);
                    break;
                case TurnInlayFileMessagePart file:
                    hash.Add(4);
                    AddFileFingerprint(ref hash, file);
                    break;
                case TurnInlayToolMessagePart tool:
                    hash.Add(5);
                    hash.Add(tool.CallId, StringComparer.Ordinal);
                    hash.Add(tool.ToolName, StringComparer.Ordinal);
                    hash.Add((int)tool.Status);
                    hash.Add(tool.Title, StringComparer.Ordinal);
                    hash.Add(tool.Summary, StringComparer.Ordinal);
                    hash.Add(tool.ErrorText, StringComparer.Ordinal);
                    hash.Add(tool.Input, StringComparer.Ordinal);
                    foreach (var result in tool.ResultContent)
                    {
                        // Default record hashing includes Text.Metadata dictionary identity.
                        // Use the fields consumed by ordered tool-result presentation instead.
                        switch (result)
                        {
                            case TurnInlayTextMessagePart textResult:
                                hash.Add(1);
                                hash.Add(textResult.Text, StringComparer.Ordinal);
                                break;
                            case TurnInlayFileMessagePart fileResult:
                                hash.Add(4);
                                AddFileFingerprint(ref hash, fileResult);
                                break;
                        }
                    }
                    foreach (var detail in tool.Details.OrderBy(detail => detail.Key, StringComparer.Ordinal))
                    {
                        hash.Add(detail.Key, StringComparer.Ordinal);
                        hash.Add(detail.Value, StringComparer.Ordinal);
                    }

                    if (tool.DisplayDescriptor is { } descriptor)
                    {
                        hash.Add(1);
                        hash.Add(descriptor.Header, StringComparer.Ordinal);
                        hash.Add(descriptor.Title, StringComparer.Ordinal);
                        hash.Add(descriptor.StatusText, StringComparer.Ordinal);
                        foreach (var detail in descriptor.Details)
                        {
                            hash.Add(detail.Label, StringComparer.Ordinal);
                            hash.Add(detail.Value, StringComparer.Ordinal);
                        }

                        if (descriptor.PatchProgress is { } patch)
                        {
                            hash.Add(1);
                            hash.Add(patch.PhaseText, StringComparer.Ordinal);
                            hash.Add(patch.SummaryText, StringComparer.Ordinal);
                            foreach (var file in patch.Files)
                            {
                                hash.Add(file.Path, StringComparer.Ordinal);
                                hash.Add(file.Action, StringComparer.Ordinal);
                                hash.Add(file.Additions);
                                hash.Add(file.Deletions);
                            }
                        }
                        else
                        {
                            hash.Add(0);
                        }
                    }
                    else
                    {
                        hash.Add(0);
                    }

                    if (tool.PresentationFacts is { } facts)
                    {
                        hash.Add(1);
                        hash.Add(facts.Description, StringComparer.Ordinal);
                        hash.Add(facts.Command, StringComparer.Ordinal);
                        hash.Add(facts.Pattern, StringComparer.Ordinal);
                        hash.Add(facts.Path, StringComparer.Ordinal);
                        hash.Add(facts.FilePath, StringComparer.Ordinal);
                        hash.Add(facts.Url, StringComparer.Ordinal);
                        hash.Add(facts.Query, StringComparer.Ordinal);
                        hash.Add(facts.SearchProvider, StringComparer.Ordinal);
                        hash.Add(facts.Name, StringComparer.Ordinal);
                        hash.Add(facts.SubagentType, StringComparer.Ordinal);
                        hash.Add((int)facts.InputAgentProvenance);
                        hash.Add(facts.Offset);
                        hash.Add(facts.Limit);
                        hash.Add(facts.MatchCount);
                        hash.Add(facts.QuestionCount);
                        hash.Add(facts.ReplaceAll);
                        hash.Add(facts.Background);
                        hash.Add(facts.BackgroundMalformed);
                        hash.Add(facts.TaskChildSessionId, StringComparer.Ordinal);
                        hash.Add(facts.TaskParentSessionId, StringComparer.Ordinal);
                        hash.Add(facts.TaskMetadataTitle, StringComparer.Ordinal);
                        hash.Add(facts.TaskMetadataDescription, StringComparer.Ordinal);
                        hash.Add(facts.TaskMetadataAgent, StringComparer.Ordinal);
                        hash.Add(facts.TaskMetadataModel?.ProviderId, StringComparer.Ordinal);
                        hash.Add(facts.TaskMetadataModel?.ModelId, StringComparer.Ordinal);
                        hash.Add(facts.TaskMetadataModel?.Variant, StringComparer.Ordinal);
                        hash.Add(facts.TaskMetadataBackground);
                        hash.Add(facts.TaskMetadataMalformed);
                        hash.Add((int)facts.TaskInputClassification);
                    }
                    else
                    {
                        hash.Add(0);
                    }
                    break;
                case TurnInlayChildSessionMessagePart child:
                    hash.Add(6);
                    hash.Add(child.Reference.SessionId, StringComparer.Ordinal);
                    hash.Add(child.Reference.ParentSessionId, StringComparer.Ordinal);
                    hash.Add(child.Reference.Title, StringComparer.Ordinal);
                    hash.Add(child.Reference.Description, StringComparer.Ordinal);
                    hash.Add(child.Reference.SourceMessageId, StringComparer.Ordinal);
                    hash.Add(child.Reference.SourceToolCallId, StringComparer.Ordinal);
                    hash.Add(child.Reference.TaskOriginAmbiguous);
                    if (child.Reference.TaskOrigin is { } childOrigin)
                    {
                        hash.Add(childOrigin.ParentSessionId, StringComparer.Ordinal);
                        hash.Add(childOrigin.SourceMessageId, StringComparer.Ordinal);
                        hash.Add(childOrigin.ToolCallId, StringComparer.Ordinal);
                        hash.Add(childOrigin.ChildSessionId, StringComparer.Ordinal);
                        hash.Add(childOrigin.Agent, StringComparer.Ordinal);
                        hash.Add((int)childOrigin.AgentProvenance);
                        hash.Add(childOrigin.Background);
                    }
                    break;
                case TurnInlayWorkingSpanMessagePart working:
                    hash.Add(working.DisplayText, StringComparer.Ordinal);
                    hash.Add(7);
                    foreach (var hiddenMessage in working.Messages)
                    {
                        hash.Add(ComputeFingerprint(hiddenMessage, options, suppressEmptyAssistantNotice: false));
                    }

                    break;
                case TurnInlayCompactionSummaryMessagePart summary:
                    hash.Add(8);
                    hash.Add(summary.SummaryPreview, StringComparer.Ordinal);
                    if (summary.Descriptor is { } regionDescriptor)
                    {
                        hash.Add(regionDescriptor.StartMessageId, StringComparer.Ordinal);
                        hash.Add(regionDescriptor.StartCreatedAt);
                        hash.Add(regionDescriptor.MarkerId, StringComparer.Ordinal);
                        hash.Add(regionDescriptor.MarkerCreatedAt);
                        hash.Add(regionDescriptor.PhysicalMessageCount);
                        hash.Add(regionDescriptor.SemanticMessageCount);
                        hash.Add(regionDescriptor.SummaryMessageId, StringComparer.Ordinal);
                        hash.Add(regionDescriptor.PrecedingSummaryMessageId, StringComparer.Ordinal);
                    }

                    break;
            }
        }

        if (options.ShowDiagnostics)
        {
            foreach (var diagnostic in message.Diagnostics)
            {
                hash.Add(diagnostic.Key, StringComparer.Ordinal);
                hash.Add(diagnostic.Value, StringComparer.Ordinal);
            }
        }

        hash.Add(options.ShowMessageActions ? (int)message.AvailableActions : 0);
        return hash.ToHashCode();
    }

    internal static int ComputeDependencies(TurnInlayMessage message, TurnInlayMessageRenderOptions options, bool suppressEmpty, bool streaming)
    {
        var hash = new HashCode();
        hash.Add(suppressEmpty); hash.Add(streaming);
        hash.Add(options.ShowMarkdown); hash.Add(options.ShowReasoning);
        hash.Add(options.ShowCompactionMarkers); hash.Add(options.ShowCompactionRecall);
        hash.Add(options.ShowDiagnostics); hash.Add(options.ShowMessageActions);
        hash.Add(options.AllowGranularActions); hash.Add(options.ShowChildSessions);
        hash.Add(CultureInfo.CurrentCulture.Name, StringComparer.Ordinal);
        // A group's descendants can gain/lose Final metadata or task decoration
        // without replacing the canonical transcript source reference.
        foreach (var id in TurnInlayTranscriptProjection.EnumerateProjectedSourceIds(message))
            hash.Add(options.CompleteFinalOutputMessageIds.Contains(id));
        hash.Add(options.ReplacementContext.GetMessageFingerprint(message), StringComparer.Ordinal);
        return hash.ToHashCode();
    }

    private static bool IsSyntheticWorkingMessage(TurnInlayMessage message)
    {
        return TurnInlayTranscriptProjectionKeys.IsSyntheticWorkingMessageId(message.Id);
    }

    private static bool IsSyntheticCompactionSummaryMessage(TurnInlayMessage message)
    {
        return TurnInlayTranscriptProjectionKeys.IsSyntheticCompactionSummaryMessageId(message.Id);
    }

    private static bool TryGetRuntimeTerminalPromptKind(TurnInlayTextMessagePart part, out RuntimePromptTerminalKind kind)
    {
        kind = RuntimePromptTerminalKind.Error;
        if (!part.Metadata.TryGetValue(RuntimeTerminalPromptMetadataSourceKey, out var source))
        {
            return false;
        }

        if (string.Equals(source, RuntimeTerminalPromptErrorSource, StringComparison.Ordinal))
        {
            kind = RuntimePromptTerminalKind.Error;
            return true;
        }

        if (string.Equals(source, RuntimeTerminalPromptInterruptedSource, StringComparison.Ordinal))
        {
            kind = RuntimePromptTerminalKind.Interrupted;
            return true;
        }

        return false;
    }

    private enum RuntimePromptTerminalKind
    {
        Error,
        Interrupted,
    }

    private static TurnInlayCompactionMarkerViewItem CreateCompactionMarker(TurnInlayCompactionMessagePart part)
    {
        var text = part.IsOverflow
            ? "Compacted - context overflow"
            : "Compacted - earlier transcript content summarized";
        return new TurnInlayCompactionMarkerViewItem(text);
    }

    internal static TurnInlayExternalTargetViewItem? ResolvePrimaryExternalTarget(
        IReadOnlyList<TurnInlayTextBlockViewItem> textBlocks,
        IReadOnlyList<TurnInlayExternalTargetViewItem> files)
    {
        var targets = textBlocks
            .SelectMany(block => block.Links)
            .Concat(files)
            .DistinctBy(target => (target.Kind, target.Target, target.DisplayName), EqualityComparer<(TurnInlayExternalOpenKind, string, string)>.Default)
            .ToArray();

        return targets.Length == 1 ? targets[0] : null;
    }
}
