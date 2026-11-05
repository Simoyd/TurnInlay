using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Core.Tests;

public sealed class OpenCodeEditablePromptTests
{
    [Fact]
    public void RangeFreeEditsReusePartsAndRetainedBodies()
    {
        var parts = new OpenCodePromptPart[] { new OpenCodePromptFilePart("data:text/plain;base64,YQ==", "text/plain", "a.txt"), new OpenCodePromptSkillPart("skill") };
        var before = new OpenCodeEditablePrompt(new string('x', 100_000), parts);
        var after = OpenCodeEditablePrompts.EditText(before, before.Text + "y");
        Assert.Same(parts, after.Parts);
        Assert.Equal(before.Text + "y", after.Text);
    }
    [Theory]
    [InlineData("draft 😀", "@same", "draft 😀\n\n@same")]
    [InlineData("draft", "", "draft\n\n")]
    [InlineData("", "@same", "@same")]
    [InlineData("", "", "")]
    public void AppendUsesTuiBlankLineAndShiftsOnlyFollowingMentions(string before, string after, string expected)
    {
        var file = new OpenCodePromptFilePart("data:text/plain;base64,YQ==", "text/plain", "a.txt")
        { SourceUri = "file:///original.txt" };
        var existing = new OpenCodePromptSkillPart("skill-one");
        var mention = new OpenCodePromptMention(after, 0, after.Length);
        var following = new OpenCodePromptSkillPart("skill-two", mention);
        var result = OpenCodeEditablePrompts.Append(new(before, [file, existing]), new(after, [following]));

        Assert.Equal(expected, result.Text);
        Assert.Same(file, result.Parts[0]);
        Assert.Same(existing, result.Parts[1]);
        var shifted = Assert.IsType<OpenCodePromptSkillPart>(result.Parts[2]);
        Assert.Equal("skill-two", shifted.Id);
        Assert.Equal(mention with { Start = expected.Length - after.Length, End = expected.Length }, shifted.Mention);
    }

    [Fact]
    public void UnicodeEditingCommandConversionAndEqualityKeepDistinctTypedIdentities()
    {
        var first = new OpenCodePromptSkillPart("one", new("@same", 3, 8));
        var second = new OpenCodePromptSkillPart("two", new("@same", 9, 14));
        var draft = new OpenCodeEditablePrompt("😀 @same @same", [first, second]);
        var command = OpenCodeEditablePrompts.EditText(draft, "/review " + draft.Text);
        Assert.Equal(draft.Parts, OpenCodeEditablePrompts.ForCommand(command, 8));
        var edited = OpenCodeEditablePrompts.EditText(draft, "😀 changed @same");
        var remaining = Assert.IsType<OpenCodePromptSkillPart>(Assert.Single(edited.Parts));
        Assert.Equal("two", remaining.Id);
        Assert.Equal(new OpenCodePromptMention("@same", 11, 16), remaining.Mention);
        Assert.False(OpenCodeEditablePrompts.Equal(draft, draft with { Parts = [second, first] }));
        Assert.True(OpenCodeEditablePrompts.Equal(draft, draft with { Parts = draft.Parts.ToArray() }));
    }
}
