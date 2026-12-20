using TurnInlay.Core;

namespace TurnInlay.Core.Tests;

public sealed class TurnInlayEditablePromptTests
{
    [Fact]
    public void RangeFreeEditsReusePartsAndRetainedBodies()
    {
        var parts = new TurnInlayPromptPart[] { new TurnInlayPromptFilePart("data:text/plain;base64,YQ==", "text/plain", "a.txt"), new TurnInlayPromptSkillPart("skill") };
        var before = new TurnInlayEditablePrompt(new string('x', 100_000), parts);
        var after = TurnInlayEditablePrompts.EditText(before, before.Text + "y");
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
        var file = new TurnInlayPromptFilePart("data:text/plain;base64,YQ==", "text/plain", "a.txt")
        { SourceUri = "file:///original.txt" };
        var existing = new TurnInlayPromptSkillPart("skill-one");
        var mention = new TurnInlayPromptMention(after, 0, after.Length);
        var following = new TurnInlayPromptSkillPart("skill-two", mention);
        var result = TurnInlayEditablePrompts.Append(new(before, [file, existing]), new(after, [following]));

        Assert.Equal(expected, result.Text);
        Assert.Same(file, result.Parts[0]);
        Assert.Same(existing, result.Parts[1]);
        var shifted = Assert.IsType<TurnInlayPromptSkillPart>(result.Parts[2]);
        Assert.Equal("skill-two", shifted.Id);
        Assert.Equal(mention with { Start = expected.Length - after.Length, End = expected.Length }, shifted.Mention);
    }

    [Fact]
    public void UnicodeEditingCommandConversionAndEqualityKeepDistinctTypedIdentities()
    {
        var first = new TurnInlayPromptSkillPart("one", new("@same", 3, 8));
        var second = new TurnInlayPromptSkillPart("two", new("@same", 9, 14));
        var draft = new TurnInlayEditablePrompt("😀 @same @same", [first, second]);
        var command = TurnInlayEditablePrompts.EditText(draft, "/review " + draft.Text);
        Assert.Equal(draft.Parts, TurnInlayEditablePrompts.ForCommand(command, 8));
        var edited = TurnInlayEditablePrompts.EditText(draft, "😀 changed @same");
        var remaining = Assert.IsType<TurnInlayPromptSkillPart>(Assert.Single(edited.Parts));
        Assert.Equal("two", remaining.Id);
        Assert.Equal(new TurnInlayPromptMention("@same", 11, 16), remaining.Mention);
        Assert.False(TurnInlayEditablePrompts.Equal(draft, draft with { Parts = [second, first] }));
        Assert.True(TurnInlayEditablePrompts.Equal(draft, draft with { Parts = draft.Parts.ToArray() }));
    }
}
