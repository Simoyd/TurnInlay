using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Controls;

internal readonly record struct OpenCodeMessageRenderOptions(
    bool ShowMarkdown,
    bool ShowReasoning,
    bool ShowCompactionMarkers,
    bool ShowCompactionRecall,
    bool ShowDiagnostics,
    bool ShowMessageActions,
    bool AllowGranularActions,
    bool ShowChildSessions,
    IReadOnlySet<string> CompleteFinalOutputMessageIds,
    OpenCodeTranscriptToolReplacementContext ReplacementContext)
{
    public static OpenCodeMessageRenderOptions Create(
        OpenCodeSessionCapabilities capabilities,
        OpenCodeFeatureToggles toggles,
        bool diagnosticsEnabled,
        IReadOnlySet<string> completeFinalOutputMessageIds)
    {
        return new OpenCodeMessageRenderOptions(
            toggles.ShowMarkdown && capabilities.SupportsMarkdown,
            toggles.ShowReasoning && capabilities.SupportsReasoning,
            toggles.ShowCompactionMarkers && capabilities.SupportsCompactionMarkers,
            toggles.ShowCompactionRecall && capabilities.SupportsCompactionRecall,
            toggles.ShowDiagnostics && diagnosticsEnabled && capabilities.SupportsDiagnostics,
            toggles.ShowMessageActions && capabilities.SupportsMessageActions,
            true,
            toggles.ShowChildSessions,
            completeFinalOutputMessageIds,
            OpenCodeTranscriptToolReplacementContext.Empty);
    }
}

internal sealed record OpenCodeMessageRenderCacheEntry(
    int Fingerprint,
    bool UsesStreamingMarkdown,
    OpenCodeMessageRenderState RenderState,
    long EstimatedBytes)
{
    internal OpenCodeMessage? Source { get; init; }
    internal int Dependencies { get; init; }
}

internal sealed record OpenCodeMarkdownRenderCacheEntry(OpenCodeMarkdownParseResult Result, long EstimatedBytes)
{
    internal HashSet<string> Owners { get; } = new(StringComparer.Ordinal);
}

internal readonly record struct OpenCodeMarkdownRenderRequest(string MessageId, int BlockOrdinal, string Markdown);

internal sealed class OpenCodeMessageRenderState
{
    // Weak identity keys reuse immutable body hashes without extending retained-body lifetime.
    private static readonly ConditionalWeakTable<string, RetainedContentHash> RetainedContentHashes = new();
    private sealed record RetainedContentHash(int Value);
    private const string EmptyProtocolAssistantNoticeText = "Response opened. No visible Content.";
    private const string HostVisibleContextMetadataSource = "host_visible_context";
    private const string RuntimeTerminalPromptMetadataSourceKey = "source";
    private const string RuntimeTerminalPromptErrorSource = "opencodeavalonia_runtime_prompt_error";
    private const string RuntimeTerminalPromptInterruptedSource = "opencodeavalonia_runtime_prompt_interrupted";
    private const int LargeGeneratedContextCollapseThreshold = 16 * 1024;
    private const int GeneratedContextPreviewLength = 640;

    private OpenCodeMessageRenderState(
        int fingerprint,
        string role,
        string timestamp,
        bool showHeader,
        IReadOnlyList<string> textSegments,
        IReadOnlyList<OpenCodeTextBlockViewItem> textBlocks,
        IReadOnlyList<OpenCodeTranscriptBlockViewItem> blocks,
        IReadOnlyList<string> reasoningSegments,
        IReadOnlyList<OpenCodeToolDetailViewItem> toolSegments,
        IReadOnlyList<OpenCodeCompactionMarkerViewItem> compactionSegments,
        IReadOnlyList<OpenCodeSessionReference> childSessions,
        IReadOnlyList<OpenCodeExternalTargetViewItem> files,
        IReadOnlyList<OpenCodeDiagnosticViewItem> diagnosticItems,
        OpenCodeMessageActionAvailability actions,
        string plainText,
        OpenCodeExternalTargetViewItem? primaryExternalTarget,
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

    public IReadOnlyList<OpenCodeTextBlockViewItem> TextBlocks { get; }

    public IReadOnlyList<OpenCodeTranscriptBlockViewItem> Blocks { get; }

    public IReadOnlyList<string> ReasoningSegments { get; }

    public IReadOnlyList<OpenCodeToolDetailViewItem> ToolSegments { get; }

    public IReadOnlyList<OpenCodeCompactionMarkerViewItem> CompactionSegments { get; }

    public IReadOnlyList<OpenCodeSessionReference> ChildSessions { get; }

    public IReadOnlyList<OpenCodeExternalTargetViewItem> Files { get; }

    public IReadOnlyList<OpenCodeDiagnosticViewItem> DiagnosticItems { get; }

    public OpenCodeMessageActionAvailability Actions { get; }

    public string PlainText { get; }

    public OpenCodeExternalTargetViewItem? PrimaryExternalTarget { get; }

    public bool IsSummaryMessage { get; }

    public bool CanHostPendingPromptActivityIndicator { get; }

    public bool IsQueued { get; }
    public string PendingStatusText { get; init; } = string.Empty;

    public bool UsesTightTrailingSpacing { get; }

    public string? TurnFooterText { get; }

    public static OpenCodeMessageRenderState Create(
        OpenCodeMessage message,
        OpenCodeMessageRenderOptions options,
        int fingerprint,
        bool suppressEmptyAssistantNotice,
        Func<OpenCodeMarkdownRenderRequest, OpenCodeMarkdownParseResult> getMarkdownParseResult,
        Action<OpenCodeToolDetailViewItem> restoreToolExpansionOverride,
        Action<IOpenCodeExpandableTranscriptDetail> restoreTranscriptDetailExpansionOverride)
    {
        if (IsSyntheticWorkingMessage(message))
        {
            var workingPart = message.Parts.OfType<OpenCodeWorkingSpanMessagePart>().FirstOrDefault();
            var hiddenMessages = workingPart?.Messages ?? Array.Empty<OpenCodeMessage>();
            var working = new OpenCodeWorkingSpanViewItem(OpenCodeTranscriptProjectionKeys.CreateWorkingExpansionKey(message.Id), hiddenMessages,
                previous => CreateNestedMessageViewItems(hiddenMessages, options, getMarkdownParseResult,
                    restoreToolExpansionOverride, restoreTranscriptDetailExpansionOverride, previous: previous, tightTrailingSpacing: true),
                workingPart?.DisplayText ?? "Working");
            restoreTranscriptDetailExpansionOverride(working);
            return new OpenCodeMessageRenderState(
                fingerprint,
                nameof(OpenCodeMessageRole.Assistant),
                string.Empty,
                false,
                Array.Empty<string>(),
                Array.Empty<OpenCodeTextBlockViewItem>(),
                [OpenCodeTranscriptBlockViewItem.CreateWorking(message.Id, working)],
                Array.Empty<string>(),
                Array.Empty<OpenCodeToolDetailViewItem>(),
                Array.Empty<OpenCodeCompactionMarkerViewItem>(),
                Array.Empty<OpenCodeSessionReference>(),
                Array.Empty<OpenCodeExternalTargetViewItem>(),
                Array.Empty<OpenCodeDiagnosticViewItem>(),
                OpenCodeMessageActionAvailability.None,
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
            var summaryPart = message.Parts.OfType<OpenCodeCompactionSummaryMessagePart>().First();
            var summary = new OpenCodeCompactionSummaryViewItem(
                OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryExpansionKey(message.Id),
                summaryPart.SummaryPreview,
                summaryPart.Descriptor,
                options.ShowCompactionRecall,
                nestedMessages => CreateNestedMessageViewItems(
                    nestedMessages,
                    options,
                    getMarkdownParseResult,
                    restoreToolExpansionOverride,
                    restoreTranscriptDetailExpansionOverride,
                    suppressEmptySummaryNotices: true));
            restoreTranscriptDetailExpansionOverride(summary);
            return new OpenCodeMessageRenderState(
                fingerprint,
                nameof(OpenCodeMessageRole.Assistant),
                string.Empty,
                false,
                Array.Empty<string>(),
                Array.Empty<OpenCodeTextBlockViewItem>(),
                [OpenCodeTranscriptBlockViewItem.CreateCompactionSummary(message.Id, summary)],
                Array.Empty<string>(),
                Array.Empty<OpenCodeToolDetailViewItem>(),
                Array.Empty<OpenCodeCompactionMarkerViewItem>(),
                Array.Empty<OpenCodeSessionReference>(),
                Array.Empty<OpenCodeExternalTargetViewItem>(),
                Array.Empty<OpenCodeDiagnosticViewItem>(),
                OpenCodeMessageActionAvailability.None,
                summaryPart.SummaryPreview,
                null,
                false,
                false,
                false,
                false,
                null);
        }

        var visualMessageId = message.Id;
        var segment = message.Parts.OfType<OpenCodeRetrySegmentMessagePart>().FirstOrDefault();
        var source = segment?.Source ?? message;
        var prefix = segment is null ? Array.Empty<OpenCodeMessagePart>() : source.Parts.Take(segment.Start).ToArray();
        var isLastSegment = segment is null || segment.End == source.Parts.Count
            && !(source.Parts.LastOrDefault() is OpenCodeRetryMessagePart { StartedAt: not null } lastRetry
                  && (lastRetry.NextAttemptMessageId is null || lastRetry.NextAttemptMessageId == source.Id)
                  && segment.Preceding?.SourcePartId != lastRetry.SourcePartId);
        if (segment is not null)
        {
            message = source with
            {
                Parts = source.Parts.Skip(segment.Start).Take(segment.End - segment.Start).ToArray(),
                Metadata = source.Metadata with { Failure = isLastSegment ? source.Metadata.Failure : null },
                AvailableActions = segment.Start == 0 ? source.AvailableActions : OpenCodeMessageActionAvailability.None,
            };
        }

        var textSegments = message.Parts
            .OfType<OpenCodeTextMessagePart>()
            .Select(part => part.Text)
            .Where(static text => !string.IsNullOrWhiteSpace(text))
            .ToArray();
        var textBlocks = new List<OpenCodeTextBlockViewItem>();
        var reasoningSegments = new List<string>();
        var toolSegments = new List<OpenCodeToolDetailViewItem>();
        var compactionSegments = new List<OpenCodeCompactionMarkerViewItem>();
        var childSessions = new List<OpenCodeSessionReference>();
        var files = new List<OpenCodeExternalTargetViewItem>();
        var blocks = new List<OpenCodeTranscriptBlockViewItem>();
        var pendingTextParts = new List<OpenCodeTextMessagePart>();
        var textBlockOrdinal = segment?.Start ?? 0;
        var reasoningOrdinal = prefix.OfType<OpenCodeReasoningMessagePart>().Count();
        var toolOrdinal = prefix.OfType<OpenCodeToolMessagePart>().Count();
        var compactionOrdinal = prefix.OfType<OpenCodeCompactionMessagePart>().Count();
        var fileOrdinal = prefix.OfType<OpenCodeFileMessagePart>().Count();
        var generatedContextOrdinal = prefix.OfType<OpenCodeTextMessagePart>().Count(ShouldCollapseGeneratedContext);

        if (segment?.Preceding is { } preceding)
        {
            blocks.Add(OpenCodeTranscriptBlockViewItem.CreateProtocolNotice(message.Id, RetryLabel(preceding)));
        }

        void FlushPendingTextParts()
        {
            if (pendingTextParts.Count == 0)
            {
                return;
            }

            var formattedAsMarkdown = options.ShowMarkdown && pendingTextParts.Any(part => part.Format == OpenCodeTextFormat.Markdown);
            var text = string.Join(Environment.NewLine, pendingTextParts.Select(part => part.Text).Where(static value => !string.IsNullOrWhiteSpace(value)));
            pendingTextParts.Clear();
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            var rendered = formattedAsMarkdown
                ? getMarkdownParseResult(new OpenCodeMarkdownRenderRequest(visualMessageId, textBlockOrdinal, text)).Bind(message.Id)
                : [OpenCodeTextBlockViewItem.CreateParagraph(message.Id, text)];
            if (!options.AllowGranularActions)
            {
                rendered = rendered.Select(static block => block.WithoutGranularActions()).ToArray();
            }
            textBlocks.AddRange(rendered);
            blocks.Add(OpenCodeTranscriptBlockViewItem.CreateText(message.Id, textBlockOrdinal++, rendered, text, options.AllowGranularActions, formattedAsMarkdown));
        }

        foreach (var part in message.Parts)
        {
            switch (part)
            {
                case OpenCodeSkillMessagePart { Mention: null } skill:
                    FlushPendingTextParts();
                    var skillLabel = "Skill: " + skill.Name;
                    var skillText = OpenCodeTextBlockViewItem.CreateParagraph(message.Id, skillLabel);
                    textBlocks.Add(skillText);
                    textSegments = textSegments.Append(skillLabel).ToArray();
                    blocks.Add(OpenCodeTranscriptBlockViewItem.CreateText(message.Id, textBlockOrdinal++, [skillText], skillLabel));
                    break;
                case OpenCodeRetryMessagePart retry:
                    FlushPendingTextParts();
                    var retryState = retry.StartedAt is not null ? "started"
                        : retry.Disposition == OpenCodeRetryDisposition.Interrupted ? "cancelled before starting"
                        : "was scheduled; start not recorded";
                    blocks.Add(OpenCodeTranscriptBlockViewItem.CreateProviderNotice(message.Id,
                        OpenCodeTranscriptProjectionKeys.CreateRetrySegmentId(message.Id, retry.SourcePartId) + ":notice",
                        $"Attempt failed — {RetryLabel(retry)} {retryState}", retry.Failure.Reason));
                    break;
                case OpenCodeTextMessagePart textPart when !string.IsNullOrWhiteSpace(textPart.Text):
                    if (message.Metadata.BackgroundResult is { } result)
                    {
                        FlushPendingTextParts();
                        // Typed native notice; its unmodified text remains available only
                        // inside the existing disclosure/copy surface.
                        var detail = new OpenCodeGeneratedContextViewItem(
                            OpenCodeTranscriptProjectionKeys.CreateGeneratedContextExpansionKey(message.Id, generatedContextOrdinal),
                            message.Id, OpenCodeToolPresentation.BoundText(result.Description, OpenCodeToolPresentation.MaxBodyTextElements) ?? "Background result",
                            textPart.Text, string.Empty, Encoding.UTF8.GetByteCount(textPart.Text))
                        { BackgroundResult = result, AllowChildSessionNavigation = options.ShowChildSessions };
                        restoreTranscriptDetailExpansionOverride(detail);
                        blocks.Add(OpenCodeTranscriptBlockViewItem.CreateGeneratedContext(message.Id, generatedContextOrdinal++, detail));
                        break;
                    }

                    if (message.Metadata.Notice is { } notice)
                    {
                        FlushPendingTextParts();
                        var detail = new OpenCodeGeneratedContextViewItem(
                            OpenCodeTranscriptProjectionKeys.CreateGeneratedContextExpansionKey(message.Id, generatedContextOrdinal),
                            message.Id, notice.Label, textPart.Text, string.Empty, Encoding.UTF8.GetByteCount(textPart.Text))
                        { NativeNotice = notice };
                        restoreTranscriptDetailExpansionOverride(detail);
                        blocks.Add(OpenCodeTranscriptBlockViewItem.CreateGeneratedContext(message.Id, generatedContextOrdinal++, detail));
                        break;
                    }

                    if (TryGetRuntimeTerminalPromptKind(textPart, out var terminalKind))
                    {
                        FlushPendingTextParts();
                        textBlocks.Add(OpenCodeTextBlockViewItem.CreateParagraph(message.Id, textPart.Text));
                        blocks.Add(terminalKind == RuntimePromptTerminalKind.Error
                            ? OpenCodeTranscriptBlockViewItem.CreatePromptError(message.Id, textBlockOrdinal++, textPart.Text)
                            : OpenCodeTranscriptBlockViewItem.CreatePromptInterrupted(message.Id, textBlockOrdinal++, textPart.Text));
                        break;
                    }

                    if (ShouldCollapseGeneratedContext(textPart))
                    {
                        FlushPendingTextParts();
                        var generatedContext = CreateGeneratedContext(message.Id, generatedContextOrdinal, textPart);
                        restoreTranscriptDetailExpansionOverride(generatedContext);
                        blocks.Add(OpenCodeTranscriptBlockViewItem.CreateGeneratedContext(message.Id, generatedContextOrdinal++, generatedContext));
                        break;
                    }

                    if (pendingTextParts.Count > 0 && pendingTextParts[^1].Format != textPart.Format)
                    {
                        FlushPendingTextParts();
                    }

                    pendingTextParts.Add(textPart);
                    break;
                case OpenCodeReasoningMessagePart reasoningPart when options.ShowReasoning:
                    var sourceReasoningOrdinal = reasoningOrdinal++;
                    var presentation = OpenCodeReasoningPresentation.Create(reasoningPart);
                    if (presentation is not null)
                    {
                        FlushPendingTextParts();
                        reasoningSegments.Add(reasoningPart.Text);
                        var reasoning = new OpenCodeReasoningViewItem(message.Id, sourceReasoningOrdinal, presentation, options.AllowGranularActions);
                        restoreTranscriptDetailExpansionOverride(reasoning);
                        blocks.Add(OpenCodeTranscriptBlockViewItem.CreateReasoning(message.Id, sourceReasoningOrdinal, reasoning));
                    }
                    break;
                case OpenCodeToolMessagePart toolPart:
                    FlushPendingTextParts();
                    var tool = OpenCodeToolDetailViewItem.Create(toolPart, message.Id, toolOrdinal++, options.ReplacementContext, options.AllowGranularActions);
                    restoreToolExpansionOverride(tool);
                    toolSegments.Add(tool);
                    blocks.Add(OpenCodeTranscriptBlockViewItem.CreateTool(message.Id, tool));
                    break;
                case OpenCodeCompactionMessagePart compactionPart when options.ShowCompactionMarkers:
                    FlushPendingTextParts();
                    var compaction = CreateCompactionMarker(compactionPart);
                    compactionSegments.Add(compaction);
                    blocks.Add(OpenCodeTranscriptBlockViewItem.CreateCompaction(message.Id, compactionOrdinal++, compaction));
                    break;
                case OpenCodeChildSessionMessagePart childPart:
                    FlushPendingTextParts();
                    childSessions.Add(childPart.Reference);
                    blocks.Add(OpenCodeTranscriptBlockViewItem.CreateChildSession(message.Id, childPart.Reference, options.AllowGranularActions));
                    break;
                case OpenCodeFileMessagePart filePart:
                    FlushPendingTextParts();
                    var file = OpenCodeExternalTargetViewItem.FromFile(filePart, message.Id);
                    file = file with { CanActivate = file.CanActivate && options.AllowGranularActions };
                    files.Add(file);
                    blocks.Add(OpenCodeTranscriptBlockViewItem.CreateFile(message.Id, fileOrdinal++, file, options.AllowGranularActions));
                    break;
            }
        }

        FlushPendingTextParts();

        if (message.Metadata.Notice is { } fact && blocks.Count == 0)
        {
            var text = OpenCodeTextBlockViewItem.CreateParagraph(message.Id, fact.Label);
            textBlocks.Add(text);
            blocks.Add(OpenCodeTranscriptBlockViewItem.CreateText(message.Id, textBlockOrdinal++, [text], fact.Label));
        }

        if (message.Metadata.Failure is { } failure)
        {
            var exhausted = source.Parts.OfType<OpenCodeRetryMessagePart>().LastOrDefault() is
                { Disposition: OpenCodeRetryDisposition.Exhausted } terminalRetry ? terminalRetry : null;
            var title = failure.IsInterrupted ? "Interrupted — stopped"
                : exhausted is not null ? $"Prompt failed — stopped after {exhausted.Attempt} {(exhausted.Attempt == 1 ? "retry" : "retries")}"
                : "Prompt failed — stopped";
            blocks.Add(OpenCodeTranscriptBlockViewItem.CreateProviderNotice(message.Id, message.Id + ":failure",
                title, failure.Reason + (exhausted is not null ? " No automatic retries remain." : string.Empty), failure.IsInterrupted));
        }

        if (blocks.Count == 0 && message.Role == OpenCodeMessageRole.Assistant && !suppressEmptyAssistantNotice)
        {
            blocks.Add(OpenCodeTranscriptBlockViewItem.CreateProtocolNotice(message.Id, EmptyProtocolAssistantNoticeText));
        }

        var toolSegmentArray = toolSegments.ToArray();

        var primaryExternalTarget = ResolvePrimaryExternalTarget(textBlocks, files);
        var actions = !options.ShowMessageActions
            ? OpenCodeMessageActionAvailability.None
            : options.AllowGranularActions
                ? message.AvailableActions
                : message.AvailableActions & OpenCodeMessageActionAvailability.Copy;
        var displayRole = ResolveDisplayRole(message.Role, textBlocks.Count, reasoningSegments.Count, toolSegments.Count, compactionSegments.Count, childSessions.Count, files.Count);
        var renderBlocks = AttachMessageActionHosts(blocks, actions);
        var timestamp = message.CreatedAt.LocalDateTime.ToString("g", CultureInfo.CurrentCulture);
        var diagnosticItems = CreateDiagnosticItems(message, options.ShowDiagnostics, timestamp);

        return new OpenCodeMessageRenderState(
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
                    OpenCodeTextMessagePart text => text.Text,
                    OpenCodeReasoningMessagePart reasoning => reasoning.Text,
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

    private static string RetryLabel(OpenCodeRetryMessagePart retry) => retry.MaxRetries is { } maximum
        ? $"Retry {retry.Attempt} of {maximum}" : $"Retry {retry.Attempt}";

    private static bool DetermineCanHostPendingPromptActivityIndicator(OpenCodeMessage message)
    {
        return message.Role == OpenCodeMessageRole.User
               && (message.Parts.OfType<OpenCodeFileMessagePart>().Any()
                   || message.Parts.OfType<OpenCodeTextMessagePart>().Any(IsRealPromptTextPart));
    }

    private static bool IsRealPromptTextPart(OpenCodeTextMessagePart part)
    {
        return !string.IsNullOrWhiteSpace(part.Text)
               && !part.IsSynthetic
               && !part.IsCompactionContinue
               && !part.IsCompactionReplay
               && (!part.Metadata.TryGetValue("source", out var source)
                   || !string.Equals(source, HostVisibleContextMetadataSource, StringComparison.Ordinal));
    }

    private static IReadOnlyList<OpenCodeDiagnosticViewItem> CreateDiagnosticItems(OpenCodeMessage message, bool showDiagnostics, string timestamp)
    {
        if (!showDiagnostics)
        {
            return Array.Empty<OpenCodeDiagnosticViewItem>();
        }

        var runtimeDiagnostics = message.Diagnostics.Select(OpenCodeDiagnosticViewItem.Create).ToArray();
        if (string.IsNullOrWhiteSpace(timestamp))
        {
            return runtimeDiagnostics;
        }

        var diagnosticItems = new OpenCodeDiagnosticViewItem[runtimeDiagnostics.Length + 1];
        diagnosticItems[0] = new OpenCodeDiagnosticViewItem("Timestamp", timestamp);
        Array.Copy(runtimeDiagnostics, 0, diagnosticItems, 1, runtimeDiagnostics.Length);
        return diagnosticItems;
    }

    private static string? CreateTurnFooterText(OpenCodeMessage message, OpenCodeMessageRenderOptions options)
    {
        if (!ShouldShowTurnFooter(message, options))
        {
            return null;
        }

        var agent = string.IsNullOrWhiteSpace(message.Metadata.Agent) ? null : message.Metadata.Agent.Trim();
        var model = OpenCodeModelDisplayFormatter.FormatConnectorModelVariant(message.Metadata.Model);
        return (agent, model) switch
        {
            (not null, not null) => $"{agent} - {model}",
            (not null, null) => agent,
            (null, not null) => model,
            _ => null,
        };
    }

    private static bool ShouldShowTurnFooter(OpenCodeMessage message, OpenCodeMessageRenderOptions options)
    {
        if (message.Role != OpenCodeMessageRole.Assistant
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

    private static bool ShouldCollapseGeneratedContext(OpenCodeTextMessagePart part)
    {
        return part.Text.Length >= LargeGeneratedContextCollapseThreshold
               && part.Metadata.TryGetValue("source", out var source)
               && string.Equals(source, HostVisibleContextMetadataSource, StringComparison.Ordinal);
    }

    private static OpenCodeGeneratedContextViewItem CreateGeneratedContext(string messageId, int ordinal, OpenCodeTextMessagePart part)
    {
        var label = part.Metadata.TryGetValue("label", out var metadataLabel) && !string.IsNullOrWhiteSpace(metadataLabel)
            ? metadataLabel.Trim()
            : "Generated context";
        var preview = part.Text.Length <= GeneratedContextPreviewLength
            ? part.Text
            : part.Text[..GeneratedContextPreviewLength] + "...";
        return new OpenCodeGeneratedContextViewItem(
            OpenCodeTranscriptProjectionKeys.CreateGeneratedContextExpansionKey(messageId, ordinal),
            messageId,
            label,
            part.Text,
            preview,
            Encoding.UTF8.GetByteCount(part.Text));
    }

    private static IReadOnlyList<OpenCodeTranscriptBlockViewItem> AttachMessageActionHosts(
        IReadOnlyList<OpenCodeTranscriptBlockViewItem> blocks,
        OpenCodeMessageActionAvailability actions)
    {
        if (!actions.HasFlag(OpenCodeMessageActionAvailability.Copy)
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

        var attached = new OpenCodeTranscriptBlockViewItem[blocks.Count];
        for (var index = 0; index < blocks.Count; index++)
        {
            var block = blocks[index];
            attached[index] = index == hostIndex ? block.WithMessageActionClusterHost() : block;
        }

        return attached;
    }

    private static bool CanHostMessageActionCluster(OpenCodeTranscriptBlockViewItem block)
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

    private static int FindLastMessageActionHost(IReadOnlyList<OpenCodeTranscriptBlockViewItem> blocks, Func<OpenCodeTranscriptBlockViewItem, bool> predicate)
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

    private static OpenCodeMessageViewItem CreateNestedMessageViewItem(
        OpenCodeMessage message,
        OpenCodeMessageRenderOptions options,
        Func<OpenCodeMarkdownRenderRequest, OpenCodeMarkdownParseResult> getMarkdownParseResult,
        Action<OpenCodeToolDetailViewItem> restoreToolExpansionOverride,
        Action<IOpenCodeExpandableTranscriptDetail> restoreTranscriptDetailExpansionOverride,
        bool suppressEmptySummaryNotices = false,
        bool useTightTrailingSpacing = false,
        OpenCodeMessageViewItem? previous = null)
    {
        var suppressEmptyAssistantNotice = suppressEmptySummaryNotices && message.Metadata.IsSummaryMessage;
        var fingerprint = ComputeFingerprint(message, options, suppressEmptyAssistantNotice);
        if (previous is { HasRenderState: true } && previous.RenderFingerprint == fingerprint)
        {
            previous.SetUsesTightTrailingSpacing(useTightTrailingSpacing);
            return previous;
        }
        var renderState = Create(
            message,
            options,
            fingerprint,
            suppressEmptyAssistantNotice,
            getMarkdownParseResult,
            restoreToolExpansionOverride,
            restoreTranscriptDetailExpansionOverride);
        var viewItem = previous ?? new OpenCodeMessageViewItem(message.Id);
        viewItem.Apply(renderState);
        viewItem.SetUsesTightTrailingSpacing(useTightTrailingSpacing);
        return viewItem;
    }

    private static IReadOnlyList<OpenCodeMessageViewItem> CreateNestedMessageViewItems(
        IReadOnlyList<OpenCodeMessage> messages,
        OpenCodeMessageRenderOptions options,
        Func<OpenCodeMarkdownRenderRequest, OpenCodeMarkdownParseResult> getMarkdownParseResult,
        Action<OpenCodeToolDetailViewItem> restoreToolExpansionOverride,
        Action<IOpenCodeExpandableTranscriptDetail> restoreTranscriptDetailExpansionOverride,
        bool suppressEmptySummaryNotices = false,
        IReadOnlyList<OpenCodeMessageViewItem>? previous = null,
        bool tightTrailingSpacing = false)
    {
        var previousById = previous?.GroupBy(item => item.Id).ToDictionary(group => group.Key, group => new Queue<OpenCodeMessageViewItem>(group));
        var sources = messages.SelectMany(OpenCodeControlViewModel.ProjectRetryAttempts).ToArray();
        return sources
            .Select((message, index) => CreateNestedMessageViewItem(
                message,
                options,
                getMarkdownParseResult,
                restoreToolExpansionOverride,
                restoreTranscriptDetailExpansionOverride,
                suppressEmptySummaryNotices, tightTrailingSpacing && index == sources.Length - 1,
                previousById?.GetValueOrDefault(message.Id)?.TryDequeue(out var old) == true ? old : null))
            .ToArray();
    }

    private static string ResolveDisplayRole(
        OpenCodeMessageRole role,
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

    private static void AddFileFingerprint(ref HashCode hash, OpenCodeFileMessagePart file)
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

    public static int ComputeFingerprint(OpenCodeMessage message, OpenCodeMessageRenderOptions options, bool suppressEmptyAssistantNotice, bool useStreamingMarkdown = false)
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
                case OpenCodeRetrySegmentMessagePart segment:
                    hash.Add(segment.Start);
                    hash.Add(segment.End);
                    hash.Add(segment.Preceding);
                    hash.Add(ComputeFingerprint(segment.Source, options, suppressEmptyAssistantNotice, useStreamingMarkdown));
                    break;
                case OpenCodeRetryMessagePart retry:
                    hash.Add(retry);
                    break;
                case OpenCodeSkillMessagePart skill:
                    hash.Add(skill);
                    break;
                case OpenCodeTextMessagePart text:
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
                case OpenCodeReasoningMessagePart reasoning when options.ShowReasoning:
                    hash.Add(2);
                    hash.Add(reasoning.Text, StringComparer.Ordinal);
                    hash.Add((int)reasoning.Format);
                    hash.Add(reasoning.StartedAt?.UtcTicks ?? 0L);
                    hash.Add(reasoning.CompletedAt?.UtcTicks ?? 0L);
                    break;
                case OpenCodeCompactionMessagePart compaction when options.ShowCompactionMarkers:
                    hash.Add(3);
                    hash.Add(compaction.IsAutomatic);
                    hash.Add(compaction.IsOverflow);
                    hash.Add(compaction.MarkerId, StringComparer.Ordinal);
                    hash.Add(compaction.TailStartMessageId, StringComparer.Ordinal);
                    break;
                case OpenCodeFileMessagePart file:
                    hash.Add(4);
                    AddFileFingerprint(ref hash, file);
                    break;
                case OpenCodeToolMessagePart tool:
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
                            case OpenCodeTextMessagePart textResult:
                                hash.Add(1);
                                hash.Add(textResult.Text, StringComparer.Ordinal);
                                break;
                            case OpenCodeFileMessagePart fileResult:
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
                case OpenCodeChildSessionMessagePart child:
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
                case OpenCodeWorkingSpanMessagePart working:
                    hash.Add(working.DisplayText, StringComparer.Ordinal);
                    hash.Add(7);
                    foreach (var hiddenMessage in working.Messages)
                    {
                        hash.Add(ComputeFingerprint(hiddenMessage, options, suppressEmptyAssistantNotice: false));
                    }

                    break;
                case OpenCodeCompactionSummaryMessagePart summary:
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

    internal static int ComputeDependencies(OpenCodeMessage message, OpenCodeMessageRenderOptions options, bool suppressEmpty, bool streaming)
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
        foreach (var id in OpenCodeControlViewModel.EnumerateProjectedSourceIds(message))
            hash.Add(options.CompleteFinalOutputMessageIds.Contains(id));
        hash.Add(options.ReplacementContext.GetMessageFingerprint(message), StringComparer.Ordinal);
        return hash.ToHashCode();
    }

    private static bool IsSyntheticWorkingMessage(OpenCodeMessage message)
    {
        return OpenCodeTranscriptProjectionKeys.IsSyntheticWorkingMessageId(message.Id);
    }

    private static bool IsSyntheticCompactionSummaryMessage(OpenCodeMessage message)
    {
        return OpenCodeTranscriptProjectionKeys.IsSyntheticCompactionSummaryMessageId(message.Id);
    }

    private static bool TryGetRuntimeTerminalPromptKind(OpenCodeTextMessagePart part, out RuntimePromptTerminalKind kind)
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

    private static OpenCodeCompactionMarkerViewItem CreateCompactionMarker(OpenCodeCompactionMessagePart part)
    {
        var text = part.IsOverflow
            ? "Compacted - context overflow"
            : "Compacted - earlier transcript content summarized";
        return new OpenCodeCompactionMarkerViewItem(text);
    }

    internal static OpenCodeExternalTargetViewItem? ResolvePrimaryExternalTarget(
        IReadOnlyList<OpenCodeTextBlockViewItem> textBlocks,
        IReadOnlyList<OpenCodeExternalTargetViewItem> files)
    {
        var targets = textBlocks
            .SelectMany(block => block.Links)
            .Concat(files)
            .DistinctBy(target => (target.Kind, target.Target, target.DisplayName), EqualityComparer<(OpenCodeExternalOpenKind, string, string)>.Default)
            .ToArray();

        return targets.Length == 1 ? targets[0] : null;
    }
}
