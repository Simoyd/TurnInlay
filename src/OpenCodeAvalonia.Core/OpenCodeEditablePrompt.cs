namespace OpenCodeAvalonia.Core;

/// <summary>Editor text and captured parts. Mention offsets use UTF-16, like TextBox and native JavaScript strings.</summary>
public sealed record OpenCodeEditablePrompt(string Text, IReadOnlyList<OpenCodePromptPart> Parts)
{
    public static OpenCodeEditablePrompt Empty { get; } = new(string.Empty, Array.Empty<OpenCodePromptPart>());
    public bool HasContent => !string.IsNullOrWhiteSpace(Text) || Parts.Count > 0;
}

/// <summary>Value transformations for editing, recall and host persistence. Immutable bodies are never cloned.</summary>
public static class OpenCodeEditablePrompts
{
    public static bool Equal(OpenCodeEditablePrompt? left, OpenCodeEditablePrompt? right) =>
        ReferenceEquals(left, right) || left is not null && right is not null
        && left.Text == right.Text && left.Parts.SequenceEqual(right.Parts);

    public static OpenCodePromptMention? Mention(OpenCodePromptPart part) => part switch
    {
        OpenCodePromptFilePart file => file.Mention,
        OpenCodePromptAgentMentionPart agent => agent.Mention,
        OpenCodePromptSkillPart skill => skill.Mention,
        _ => null,
    };

    public static OpenCodePromptPart WithMention(OpenCodePromptPart part, OpenCodePromptMention mention) => part switch
    {
        OpenCodePromptFilePart file => file with { Mention = mention },
        OpenCodePromptAgentMentionPart agent => agent with { Mention = mention },
        OpenCodePromptSkillPart skill => skill with { Mention = mention },
        _ => part,
    };

    public static OpenCodeEditablePrompt EditText(OpenCodeEditablePrompt draft, string text)
    {
        if (draft.Text == text) return draft;
        // Plain drafts and attachment-only parts have no text ranges to relocate.
        if (!draft.Parts.Any(part => Mention(part) is not null)) return draft with { Text = text };
        var start = 0;
        while (start < draft.Text.Length && start < text.Length && draft.Text[start] == text[start]) start++;
        var oldEnd = draft.Text.Length;
        var newEnd = text.Length;
        while (oldEnd > start && newEnd > start && draft.Text[oldEnd - 1] == text[newEnd - 1]) { oldEnd--; newEnd--; }
        var delta = newEnd - oldEnd;
        var parts = new List<OpenCodePromptPart>();
        foreach (var part in draft.Parts)
        {
            var mention = Mention(part);
            if (mention is null || mention.End <= start) parts.Add(part);
            else if (mention.Start >= oldEnd) parts.Add(WithMention(part, mention with { Start = mention.Start + delta, End = mention.End + delta }));
            // Editing inside a mention retires its identity rather than guessing from its display name.
        }
        return new(text, parts.ToArray());
    }

    public static OpenCodeEditablePrompt Append(OpenCodeEditablePrompt draft, OpenCodeEditablePrompt addition)
    {
        var separator = draft.Text.Length > 0 ? "\n\n" : string.Empty;
        var offset = draft.Text.Length + separator.Length;
        return new(draft.Text + separator + addition.Text, draft.Parts.Concat(addition.Parts.Select(part =>
            Mention(part) is { } mention ? WithMention(part, mention with { Start = mention.Start + offset, End = mention.End + offset }) : part)).ToArray());
    }

    public static IReadOnlyList<OpenCodePromptPart> ForCommand(OpenCodeEditablePrompt draft, int argumentStart) =>
        draft.Parts.Where(part => Mention(part) is not { } mention || mention.Start >= argumentStart)
            .Select(part => Mention(part) is { } mention
                ? WithMention(part, mention with { Start = mention.Start - argumentStart, End = mention.End - argumentStart }) : part).ToArray();

    public static OpenCodePromptFilePart File(OpenCodePromptAttachment attachment) => new(attachment.Url, attachment.MimeType, attachment.FileName)
    { SourceUri = attachment.SourceUri, IsHostLocal = attachment.IsHostLocal, Description = attachment.Description };
}
