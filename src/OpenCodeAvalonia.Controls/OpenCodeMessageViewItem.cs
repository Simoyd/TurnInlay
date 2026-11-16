using System.ComponentModel;
using System.Globalization;
using OpenCodeAvalonia.Core;
namespace OpenCodeAvalonia.Controls;
internal sealed class OpenCodeMessageViewItem : INotifyPropertyChanged
{
    private int _renderFingerprint;
    private bool _hasRenderState;
    private string _role = string.Empty;
    private string _timestamp = string.Empty;
    private bool _showHeader = true;
    private IReadOnlyList<string> _textSegments = Array.Empty<string>();
    private IReadOnlyList<OpenCodeTextBlockViewItem> _textBlocks = Array.Empty<OpenCodeTextBlockViewItem>();
    private IReadOnlyList<OpenCodeTranscriptBlockViewItem> _blocks = Array.Empty<OpenCodeTranscriptBlockViewItem>();
    private IReadOnlyList<string> _reasoningSegments = Array.Empty<string>();
    private IReadOnlyList<OpenCodeToolDetailViewItem> _toolSegments = Array.Empty<OpenCodeToolDetailViewItem>();
    private IReadOnlyList<OpenCodeCompactionMarkerViewItem> _compactionSegments = Array.Empty<OpenCodeCompactionMarkerViewItem>();
    private IReadOnlyList<OpenCodeSessionReference> _childSessions = Array.Empty<OpenCodeSessionReference>();
    private IReadOnlyList<OpenCodeExternalTargetViewItem> _files = Array.Empty<OpenCodeExternalTargetViewItem>();
    private IReadOnlyList<OpenCodeDiagnosticViewItem> _diagnosticItems = Array.Empty<OpenCodeDiagnosticViewItem>();
    private OpenCodeMessageActionAvailability _actions;
    private string _plainText = string.Empty;
    private OpenCodeExternalTargetViewItem? _primaryExternalTarget;
    private bool _showInlineThinkingIndicator;
    private bool _isDiagnosticsDisclosureOpen;
    private bool _isSummaryMessage;
    private bool _canHostPendingPromptActivityIndicator;
    private bool _isQueued;
    private bool _usesTightTrailingSpacing;
    private bool _canFork;
    private bool _canRevert;
    private string? _turnFooterText;
    private string _inlineThinkingIndicatorText = "Thinking";
    private string _inlineThinkingIndicatorDots = ".";
    private bool _isPresentationPreparing;
    public OpenCodeMessageViewItem(string id)
    {
        Id = id;
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    public string Id { get; }
    public string Role => _role;
    public string Timestamp => _timestamp;
    public bool ShowHeader => _showHeader;
    public IReadOnlyList<string> TextSegments => _textSegments;
    public IReadOnlyList<OpenCodeTextBlockViewItem> TextBlocks => _textBlocks;
    public IReadOnlyList<OpenCodeTranscriptBlockViewItem> Blocks => _blocks;
    public int TranscriptBracketColumn => Blocks.Count == 1 && Blocks[0].IsCompactionSummary
        ? 0
        : Blocks.Count == 1 && Blocks[0].IsWorking
            ? 2
            : string.Equals(Role, nameof(OpenCodeMessageRole.User), StringComparison.OrdinalIgnoreCase)
                ? 6
                : 4;
    public IReadOnlyList<string> ReasoningSegments => _reasoningSegments;
    public IReadOnlyList<OpenCodeToolDetailViewItem> ToolSegments => _toolSegments;
    public IReadOnlyList<OpenCodeCompactionMarkerViewItem> CompactionSegments => _compactionSegments;
    public IReadOnlyList<OpenCodeSessionReference> ChildSessions => _childSessions;
    public IReadOnlyList<OpenCodeExternalTargetViewItem> Files => _files;
    public IReadOnlyList<OpenCodeDiagnosticViewItem> DiagnosticItems => _diagnosticItems;
    public OpenCodeMessageActionAvailability Actions => _actions;
    public string PlainText => _plainText;
    public OpenCodeExternalTargetViewItem? PrimaryExternalTarget => _primaryExternalTarget;
    public bool ShowInlineThinkingIndicator => _showInlineThinkingIndicator;
    public string InlineThinkingIndicatorText => _inlineThinkingIndicatorText;
    public string InlineThinkingIndicatorDots => _inlineThinkingIndicatorDots;
    public bool HasText => TextBlocks.Count > 0;
    public bool HasReasoning => ReasoningSegments.Count > 0;
    public bool HasToolSegments => ToolSegments.Count > 0;
    public bool HasCompactionMarkers => CompactionSegments.Count > 0;
    public bool HasChildSessions => ChildSessions.Count > 0;
    public bool HasFiles => Files.Count > 0;
    public bool HasDiagnostics => DiagnosticItems.Count > 0;
    public bool IsDiagnosticsDisclosureOpen => _isDiagnosticsDisclosureOpen;
    public bool IsSummaryMessage => _isSummaryMessage;
    public bool IsQueued => _isQueued;
    public string QueuedStatusText { get; private set; } = string.Empty;
    public bool UsesTightTrailingSpacing => _usesTightTrailingSpacing;
    public string? TurnFooterText => _turnFooterText;
    public bool HasTurnFooter => !string.IsNullOrWhiteSpace(TurnFooterText);
    internal int RenderFingerprint => _renderFingerprint;
    internal bool HasRenderState => _hasRenderState;
    public bool IsPresentationPreparing => _isPresentationPreparing;
    internal void SetPresentationPreparing(bool value)
    {
        if (_isPresentationPreparing == value) return;
        _isPresentationPreparing = value;
        OnPropertyChanged(nameof(IsPresentationPreparing));
    }
    internal void ApplyMarkdown(int ordinal, OpenCodeMarkdownParseResult result)
    {
        var blocks = _blocks.ToArray();
        var index = Array.FindIndex(blocks, block => block.IsText
            && block.Key == OpenCodeTranscriptProjectionKeys.CreateTextBlockKey(block.MessageId, ordinal));
        if (index < 0) return;
        var block = blocks[index];
        var rendered = result.Bind(block.MessageId);
        if (!block.AllowsGranularActions) rendered = rendered.Select(item => item.WithoutGranularActions()).ToArray();
        blocks[index] = block.WithTextBlocks(rendered);
        _blocks = blocks;
        _textBlocks = blocks.SelectMany(item => item.TextBlocks).ToArray();
        _primaryExternalTarget = OpenCodeMessageRenderState.ResolvePrimaryExternalTarget(_textBlocks, _files);
        OnPropertyChanged(nameof(Blocks));
        OnPropertyChanged(nameof(TextBlocks));
        OnPropertyChanged(nameof(HasText));
        OnPropertyChanged(nameof(PrimaryExternalTarget));
        OnPropertyChanged(nameof(CanOpenExternal));
    }
    public string DiagnosticsLabel => DiagnosticItems.Count == 1
        ? "Debug 1"
        : $"Debug {DiagnosticItems.Count.ToString(CultureInfo.InvariantCulture)}";
    public bool CanCopy => Actions.HasFlag(OpenCodeMessageActionAvailability.Copy);
    public bool CanRetry => string.Equals(Role, nameof(OpenCodeMessageRole.User), StringComparison.OrdinalIgnoreCase)
        && Actions.HasFlag(OpenCodeMessageActionAvailability.Retry);
    public bool CanOpenExternal => PrimaryExternalTarget is not null;
    public bool CanFork => _canFork;
    public bool CanRevert => _canRevert;
    public bool HasMessageContextActions => CanCopy || CanFork || CanRevert;
    public bool CanHostAssistantActivityIndicator => string.Equals(Role, nameof(OpenCodeMessageRole.Assistant), StringComparison.OrdinalIgnoreCase);
    public bool CanHostPendingPromptActivityIndicator => _canHostPendingPromptActivityIndicator;
    public bool Apply(OpenCodeMessageRenderState renderState)
    {
        if (_hasRenderState && _renderFingerprint == renderState.Fingerprint)
        {
            return false;
        }
        _hasRenderState = true;
        _renderFingerprint = renderState.Fingerprint;
        _role = renderState.Role;
        _timestamp = renderState.Timestamp;
        _showHeader = renderState.ShowHeader;
        _textSegments = renderState.TextSegments;
        _textBlocks = renderState.TextBlocks;
        PreserveVolatileExpansionState(_blocks, renderState.Blocks);
        _blocks = renderState.Blocks;
        _reasoningSegments = renderState.ReasoningSegments;
        _toolSegments = MergeToolExpansionState(_toolSegments, renderState.ToolSegments);
        _compactionSegments = renderState.CompactionSegments;
        _childSessions = renderState.ChildSessions;
        _files = renderState.Files;
        _diagnosticItems = renderState.DiagnosticItems;
        _actions = renderState.Actions;
        _plainText = renderState.PlainText;
        _primaryExternalTarget = renderState.PrimaryExternalTarget;
        _isSummaryMessage = renderState.IsSummaryMessage;
        _canHostPendingPromptActivityIndicator = renderState.CanHostPendingPromptActivityIndicator;
        _isQueued = renderState.IsQueued;
        QueuedStatusText = renderState.PendingStatusText;
        OnPropertyChanged(nameof(QueuedStatusText));
        _usesTightTrailingSpacing = renderState.UsesTightTrailingSpacing;
        _turnFooterText = renderState.TurnFooterText;
        if (_diagnosticItems.Count == 0)
        {
            SetDiagnosticsDisclosureOpen(false);
        }
        OnPropertyChanged(nameof(Role));
        OnPropertyChanged(nameof(Timestamp));
        OnPropertyChanged(nameof(ShowHeader));
        OnPropertyChanged(nameof(TextSegments));
        OnPropertyChanged(nameof(TextBlocks));
        OnPropertyChanged(nameof(Blocks));
        OnPropertyChanged(nameof(TranscriptBracketColumn));
        OnPropertyChanged(nameof(ReasoningSegments));
        OnPropertyChanged(nameof(ToolSegments));
        OnPropertyChanged(nameof(CompactionSegments));
        OnPropertyChanged(nameof(ChildSessions));
        OnPropertyChanged(nameof(Files));
        OnPropertyChanged(nameof(DiagnosticItems));
        OnPropertyChanged(nameof(Actions));
        OnPropertyChanged(nameof(PlainText));
        OnPropertyChanged(nameof(PrimaryExternalTarget));
        OnPropertyChanged(nameof(HasText));
        OnPropertyChanged(nameof(HasReasoning));
        OnPropertyChanged(nameof(HasToolSegments));
        OnPropertyChanged(nameof(HasCompactionMarkers));
        OnPropertyChanged(nameof(HasChildSessions));
        OnPropertyChanged(nameof(HasFiles));
        OnPropertyChanged(nameof(HasDiagnostics));
        OnPropertyChanged(nameof(IsDiagnosticsDisclosureOpen));
        OnPropertyChanged(nameof(IsSummaryMessage));
        OnPropertyChanged(nameof(IsQueued));
        OnPropertyChanged(nameof(QueuedStatusText));
        OnPropertyChanged(nameof(UsesTightTrailingSpacing));
        OnPropertyChanged(nameof(TurnFooterText));
        OnPropertyChanged(nameof(HasTurnFooter));
        OnPropertyChanged(nameof(DiagnosticsLabel));
        OnPropertyChanged(nameof(CanCopy));
        OnPropertyChanged(nameof(CanRetry));
        OnPropertyChanged(nameof(CanOpenExternal));
        OnPropertyChanged(nameof(HasMessageContextActions));
        OnPropertyChanged(nameof(CanHostAssistantActivityIndicator));
        OnPropertyChanged(nameof(CanHostPendingPromptActivityIndicator));
        return true;
    }

    private static void PreserveVolatileExpansionState(
        IReadOnlyList<OpenCodeTranscriptBlockViewItem> currentBlocks,
        IReadOnlyList<OpenCodeTranscriptBlockViewItem> nextBlocks)
    {
        if (currentBlocks.Count == 0 || nextBlocks.Count == 0)
        {
            return;
        }

        var matchedCurrent = new bool[currentBlocks.Count];
        foreach (var nextBlock in nextBlocks)
        {
            var currentIndex = FindMatchingBlock(currentBlocks, nextBlock, matchedCurrent);
            if (currentIndex < 0)
            {
                continue;
            }

            var currentBlock = currentBlocks[currentIndex];
            matchedCurrent[currentIndex] = true;
            PreserveExpansion(currentBlock.Reasoning, nextBlock.Reasoning);
            PreserveExpansion(currentBlock.GeneratedContext, nextBlock.GeneratedContext);
            PreserveExpansion(currentBlock.Working, nextBlock.Working);
            PreserveExpansion(currentBlock.CompactionSummary, nextBlock.CompactionSummary);

            if (currentBlock.Working is { } currentWorking && nextBlock.Working is { } nextWorking)
                PreserveNestedMessageExpansion(currentWorking.MaterializedMessages, nextWorking.MaterializedMessages);

            if (currentBlock.CompactionSummary is { IsExpanded: true } currentSummary
                && nextBlock.CompactionSummary is { } nextSummary)
            {
                nextSummary.RestoreExpansionState(true, currentSummary.HasOperatorExpansionState);
                PreserveNestedMessageExpansion(currentSummary.Messages, nextSummary.Messages);
            }
        }
    }

    private static int FindMatchingBlock(
        IReadOnlyList<OpenCodeTranscriptBlockViewItem> current,
        OpenCodeTranscriptBlockViewItem next,
        bool[] matchedCurrent)
    {
        for (var index = 0; index < current.Count; index++)
        {
            if (!matchedCurrent[index]
                && string.Equals(current[index].Key, next.Key, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private static void PreserveExpansion(
        IOpenCodeExpandableTranscriptDetail? current,
        IOpenCodeExpandableTranscriptDetail? next)
    {
        if (current is not null && next is not null && current.HasOperatorExpansionState)
        {
            next.RestoreExpansionState(current.IsExpanded, hasOperatorExpansionState: true);
        }
    }

    private static void PreserveNestedMessageExpansion(
        IReadOnlyList<OpenCodeMessageViewItem> current,
        IReadOnlyList<OpenCodeMessageViewItem> next)
    {
        var matchedCurrent = new bool[current.Count];
        foreach (var nextMessage in next)
        {
            var currentIndex = FindMatchingMessage(current, nextMessage, matchedCurrent);
            if (currentIndex >= 0)
            {
                matchedCurrent[currentIndex] = true;
                PreserveVolatileExpansionState(current[currentIndex].Blocks, nextMessage.Blocks);
            }
        }
    }

    private static int FindMatchingMessage(
        IReadOnlyList<OpenCodeMessageViewItem> current,
        OpenCodeMessageViewItem next,
        bool[] matchedCurrent)
    {
        for (var index = 0; index < current.Count; index++)
        {
            if (!matchedCurrent[index]
                && string.Equals(current[index].Id, next.Id, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    public void SetRuntimeSourceActions(bool canFork, bool canRevert)
    {
        if (_canFork == canFork && _canRevert == canRevert)
        {
            return;
        }

        _canFork = canFork;
        _canRevert = canRevert;
        OnPropertyChanged(nameof(CanFork));
        OnPropertyChanged(nameof(CanRevert));
        OnPropertyChanged(nameof(HasMessageContextActions));
    }
    public void InvalidateRenderState()
    {
        _hasRenderState = false;
    }
    public void SetInlineThinkingIndicator(bool isVisible, string text, string dots)
    {
        if (_showInlineThinkingIndicator != isVisible)
        {
            _showInlineThinkingIndicator = isVisible;
            OnPropertyChanged(nameof(ShowInlineThinkingIndicator));
        }
        if (!string.Equals(_inlineThinkingIndicatorText, text, StringComparison.Ordinal))
        {
            _inlineThinkingIndicatorText = text;
            OnPropertyChanged(nameof(InlineThinkingIndicatorText));
        }
        if (!string.Equals(_inlineThinkingIndicatorDots, dots, StringComparison.Ordinal))
        {
            _inlineThinkingIndicatorDots = dots;
            OnPropertyChanged(nameof(InlineThinkingIndicatorDots));
        }
    }
    public void SetUsesTightTrailingSpacing(bool usesTightTrailingSpacing)
    {
        if (_usesTightTrailingSpacing == usesTightTrailingSpacing)
        {
            return;
        }
        _usesTightTrailingSpacing = usesTightTrailingSpacing;
        OnPropertyChanged(nameof(UsesTightTrailingSpacing));
    }
    public void SetDiagnosticsDisclosureOpen(bool isOpen)
    {
        if (_isDiagnosticsDisclosureOpen == isOpen)
        {
            return;
        }
        _isDiagnosticsDisclosureOpen = isOpen;
        OnPropertyChanged(nameof(IsDiagnosticsDisclosureOpen));
    }
    private void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
    private static IReadOnlyList<OpenCodeToolDetailViewItem> MergeToolExpansionState(
        IReadOnlyList<OpenCodeToolDetailViewItem> previous,
        IReadOnlyList<OpenCodeToolDetailViewItem> next)
    {
        if (previous.Count == 0 || next.Count == 0)
        {
            return next;
        }
        var matchedPrevious = new bool[previous.Count];
        for (var nextIndex = 0; nextIndex < next.Count; nextIndex++)
        {
            var previousIndex = FindMatchingToolSegment(previous, next[nextIndex], matchedPrevious);
            if (previousIndex < 0)
            {
                continue;
            }
            var previousSegment = previous[previousIndex];
            if (previousSegment.HasOperatorExpansionState
                || previousSegment.IsExpandedByDefault == next[nextIndex].IsExpandedByDefault)
            {
                next[nextIndex].RestoreExpansionState(previousSegment.IsExpanded, previousSegment.HasOperatorExpansionState);
            }
            matchedPrevious[previousIndex] = true;
        }
        return next;
    }
    private static int FindMatchingToolSegment(
        IReadOnlyList<OpenCodeToolDetailViewItem> previous,
        OpenCodeToolDetailViewItem next,
        bool[] matchedPrevious)
    {
        for (var index = 0; index < previous.Count; index++)
        {
            if (!matchedPrevious[index]
                && string.Equals(previous[index].ExpansionKey, next.ExpansionKey, StringComparison.Ordinal))
            {
                return index;
            }
        }
        return -1;
    }
}
