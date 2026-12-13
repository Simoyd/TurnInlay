using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed class OpenCodeQuestionAnswerIdentityTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectionSubmitsValuesWithoutChangingDuplicateDisplayLabels(bool multiple)
    {
        var prompt = OpenCodeQuestionPromptViewItem.Create(new("Choice", "Choose", [
            new("Same", "") { Value = "first" }, new("Same", "") { Value = "second" },
        ], multiple, false));
        Assert.Equal(new[] { "Same", "Same" }, prompt.Options.Select(option => option.Label));
        if (multiple)
        {
            prompt.Options[0].IsSelected = true;
            prompt.Options[1].IsSelected = true;
        }
        else prompt.SelectedSingleOption = prompt.Options[1];
        Assert.Equal(multiple ? new[] { "first", "second" } : new[] { "second" }, prompt.BuildAnswer());
    }
}
