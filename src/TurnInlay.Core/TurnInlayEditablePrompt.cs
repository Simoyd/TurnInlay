namespace TurnInlay.Core;

/// <summary>Editor text and captured parts. Mention offsets use UTF-16, like TextBox and native JavaScript strings.</summary>
public sealed record TurnInlayEditablePrompt(string Text, IReadOnlyList<TurnInlayPromptPart> Parts)
{
    public static TurnInlayEditablePrompt Empty { get; } = new(string.Empty, Array.Empty<TurnInlayPromptPart>());
    public bool HasContent => !string.IsNullOrWhiteSpace(Text) || Parts.Count > 0;
}

/// <summary>Value transformations for editing, recall and host persistence. Immutable bodies are never cloned.</summary>
public static class TurnInlayEditablePrompts
{
    public static bool Equal(TurnInlayEditablePrompt? left, TurnInlayEditablePrompt? right) =>
        ReferenceEquals(left, right) || left is not null && right is not null
        && left.Text == right.Text && left.Parts.SequenceEqual(right.Parts);

    public static TurnInlayPromptMention? Mention(TurnInlayPromptPart part) => part switch
    {
        TurnInlayPromptFilePart file => file.Mention,
        TurnInlayPromptAgentMentionPart agent => agent.Mention,
        TurnInlayPromptSkillPart skill => skill.Mention,
        _ => null,
    };

    public static TurnInlayPromptPart WithMention(TurnInlayPromptPart part, TurnInlayPromptMention mention) => part switch
    {
        TurnInlayPromptFilePart file => file with { Mention = mention },
        TurnInlayPromptAgentMentionPart agent => agent with { Mention = mention },
        TurnInlayPromptSkillPart skill => skill with { Mention = mention },
        _ => part,
    };

    public static TurnInlayEditablePrompt EditText(TurnInlayEditablePrompt draft, string text)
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
        var parts = new List<TurnInlayPromptPart>();
        foreach (var part in draft.Parts)
        {
            var mention = Mention(part);
            if (mention is null || mention.End <= start) parts.Add(part);
            else if (mention.Start >= oldEnd) parts.Add(WithMention(part, mention with { Start = mention.Start + delta, End = mention.End + delta }));
            // Editing inside a mention retires its identity rather than guessing from its display name.
        }
        return new(text, parts.ToArray());
    }

    public static TurnInlayEditablePrompt Append(TurnInlayEditablePrompt draft, TurnInlayEditablePrompt addition)
    {
        var separator = draft.Text.Length > 0 ? "\n\n" : string.Empty;
        var offset = draft.Text.Length + separator.Length;
        return new(draft.Text + separator + addition.Text, draft.Parts.Concat(addition.Parts.Select(part =>
            Mention(part) is { } mention ? WithMention(part, mention with { Start = mention.Start + offset, End = mention.End + offset }) : part)).ToArray());
    }

    public static IReadOnlyList<TurnInlayPromptPart> ForCommand(TurnInlayEditablePrompt draft, int argumentStart) =>
        draft.Parts.Where(part => Mention(part) is not { } mention || mention.Start >= argumentStart)
            .Select(part => Mention(part) is { } mention
                ? WithMention(part, mention with { Start = mention.Start - argumentStart, End = mention.End - argumentStart }) : part).ToArray();

    public static TurnInlayPromptFilePart File(TurnInlayPromptAttachment attachment) => new(attachment.Url, attachment.MimeType, attachment.FileName)
    { SourceUri = attachment.SourceUri, IsHostLocal = attachment.IsHostLocal, Description = attachment.Description };
}
