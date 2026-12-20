using TurnInlay.Core;

namespace TurnInlay.Controls;

[Flags]
internal enum TurnInlayRichTextSpanStyle
{
    None = 0,
    Emphasis = 1 << 0,
    Strong = 1 << 1,
    Strikethrough = 1 << 2,
    InlineCode = 1 << 3,
    Link = 1 << 4,
    ListMarker = 1 << 5,
}

internal enum TurnInlayRichTextLineRole
{
    Paragraph,
    Heading,
    ListItem,
}

internal enum TurnInlayRichTextListContinuationKind
{
    None,
    Marker,
    Continuation,
}

internal sealed record TurnInlayRichTextSpanSpec(
    string Text,
    TurnInlayRichTextSpanStyle Style,
    string? LinkId = null);

internal sealed record TurnInlayRichTextLinkSpec(
    string LinkId,
    int TextStart,
    int TextLength,
    string LabelText,
    string Target,
    TurnInlayExternalOpenKind Kind)
{
    public TurnInlayRichTextLinkViewItem Bind(string messageId)
    {
        return new TurnInlayRichTextLinkViewItem(
            LinkId,
            TextStart,
            TextLength,
            LabelText,
            new TurnInlayExternalTargetViewItem(messageId, Target, LabelText, Kind, "MarkdownLink", Target));
    }
}

internal sealed record TurnInlayRichTextLineSpec(
    string Text,
    TurnInlayRichTextLineRole Role,
    int HeadingLevel,
    int ListDepth,
    TurnInlayRichTextListContinuationKind ContinuationKind,
    IReadOnlyList<TurnInlayRichTextSpanSpec> Spans,
    IReadOnlyList<TurnInlayRichTextLinkSpec> LinkSpans)
{
    public bool RequiresRichOwner => LinkSpans.Count > 0 || Spans.Any(span => span.Style != TurnInlayRichTextSpanStyle.None);

    public TurnInlayRichTextLineViewItem Bind(string messageId)
    {
        return new TurnInlayRichTextLineViewItem(
            Text,
            Role,
            HeadingLevel,
            ListDepth,
            ContinuationKind,
            Spans.Select(static span => new TurnInlayRichTextSpanViewItem(span.Text, span.Style, span.LinkId)).ToArray(),
            LinkSpans.Select(link => link.Bind(messageId)).ToArray());
    }
}

internal sealed record TurnInlayRichTextSpanViewItem(
    string Text,
    TurnInlayRichTextSpanStyle Style,
    string? LinkId = null);

internal sealed record TurnInlayRichTextLinkViewItem(
    string LinkId,
    int TextStart,
    int TextLength,
    string LabelText,
    TurnInlayExternalTargetViewItem Target);

internal sealed record TurnInlayRichTextLineViewItem(
    string Text,
    TurnInlayRichTextLineRole Role,
    int HeadingLevel,
    int ListDepth,
    TurnInlayRichTextListContinuationKind ContinuationKind,
    IReadOnlyList<TurnInlayRichTextSpanViewItem> Spans,
    IReadOnlyList<TurnInlayRichTextLinkViewItem> LinkSpans)
{
    public bool RequiresRichOwner => LinkSpans.Count > 0 || Spans.Any(span => span.Style != TurnInlayRichTextSpanStyle.None);
}
