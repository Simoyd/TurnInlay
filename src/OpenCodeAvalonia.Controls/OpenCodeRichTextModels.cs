using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

[Flags]
internal enum OpenCodeRichTextSpanStyle
{
    None = 0,
    Emphasis = 1 << 0,
    Strong = 1 << 1,
    Strikethrough = 1 << 2,
    InlineCode = 1 << 3,
    Link = 1 << 4,
    ListMarker = 1 << 5,
}

internal enum OpenCodeRichTextLineRole
{
    Paragraph,
    Heading,
    ListItem,
}

internal enum OpenCodeRichTextListContinuationKind
{
    None,
    Marker,
    Continuation,
}

internal sealed record OpenCodeRichTextSpanSpec(
    string Text,
    OpenCodeRichTextSpanStyle Style,
    string? LinkId = null);

internal sealed record OpenCodeRichTextLinkSpec(
    string LinkId,
    int TextStart,
    int TextLength,
    string LabelText,
    string Target,
    OpenCodeExternalOpenKind Kind)
{
    public OpenCodeRichTextLinkViewItem Bind(string messageId)
    {
        return new OpenCodeRichTextLinkViewItem(
            LinkId,
            TextStart,
            TextLength,
            LabelText,
            new OpenCodeExternalTargetViewItem(messageId, Target, LabelText, Kind, "MarkdownLink", Target));
    }
}

internal sealed record OpenCodeRichTextLineSpec(
    string Text,
    OpenCodeRichTextLineRole Role,
    int HeadingLevel,
    int ListDepth,
    OpenCodeRichTextListContinuationKind ContinuationKind,
    IReadOnlyList<OpenCodeRichTextSpanSpec> Spans,
    IReadOnlyList<OpenCodeRichTextLinkSpec> LinkSpans)
{
    public bool RequiresRichOwner => LinkSpans.Count > 0 || Spans.Any(span => span.Style != OpenCodeRichTextSpanStyle.None);

    public OpenCodeRichTextLineViewItem Bind(string messageId)
    {
        return new OpenCodeRichTextLineViewItem(
            Text,
            Role,
            HeadingLevel,
            ListDepth,
            ContinuationKind,
            Spans.Select(static span => new OpenCodeRichTextSpanViewItem(span.Text, span.Style, span.LinkId)).ToArray(),
            LinkSpans.Select(link => link.Bind(messageId)).ToArray());
    }
}

internal sealed record OpenCodeRichTextSpanViewItem(
    string Text,
    OpenCodeRichTextSpanStyle Style,
    string? LinkId = null);

internal sealed record OpenCodeRichTextLinkViewItem(
    string LinkId,
    int TextStart,
    int TextLength,
    string LabelText,
    OpenCodeExternalTargetViewItem Target);

internal sealed record OpenCodeRichTextLineViewItem(
    string Text,
    OpenCodeRichTextLineRole Role,
    int HeadingLevel,
    int ListDepth,
    OpenCodeRichTextListContinuationKind ContinuationKind,
    IReadOnlyList<OpenCodeRichTextSpanViewItem> Spans,
    IReadOnlyList<OpenCodeRichTextLinkViewItem> LinkSpans)
{
    public bool RequiresRichOwner => LinkSpans.Count > 0 || Spans.Any(span => span.Style != OpenCodeRichTextSpanStyle.None);
}
