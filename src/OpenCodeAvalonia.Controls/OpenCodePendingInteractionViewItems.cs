using System.ComponentModel;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed class OpenCodeQuestionRequestViewItem

{

    private OpenCodeQuestionRequestViewItem(string requestId, IReadOnlyList<OpenCodeQuestionPromptViewItem> prompts)

    {

        RequestId = requestId;

        Prompts = prompts;

    }



    public string RequestId { get; }



    public IReadOnlyList<OpenCodeQuestionPromptViewItem> Prompts { get; }



    public string DisplayTitle => Prompts.FirstOrDefault()?.Header ?? "Question";



    public static OpenCodeQuestionRequestViewItem Create(OpenCodeQuestionRequest request)

    {

        return new OpenCodeQuestionRequestViewItem(

            request.RequestId,

            request.Questions.Select(OpenCodeQuestionPromptViewItem.Create).ToArray());

    }



    public OpenCodeQuestionResponse BuildResponse()

    {

        return new OpenCodeQuestionResponse(

            RequestId,

            Prompts.Select(prompt => (IReadOnlyList<string>)prompt.BuildAnswer().ToArray()).ToArray());

    }

}



internal sealed class OpenCodeDecisionReviewItem

{

    private OpenCodeDecisionReviewItem(string requestId, string kind, string summary, string detail, string status, bool isPending)

    {

        RequestId = requestId;

        Kind = kind;

        Summary = summary;

        Detail = detail;

        Status = status;

        IsPending = isPending;

    }



    public string RequestId { get; }



    public string Kind { get; }



    public string Summary { get; }



    public string Detail { get; }



    public string Status { get; }



    public bool IsPending { get; }



    public string AutomationName => $"{Status} {Kind} decision";



    public static OpenCodeDecisionReviewItem ForPendingApproval(string requestId, string permission, string patterns)

    {

        return new OpenCodeDecisionReviewItem(requestId, "Approval", permission, patterns, "Pending", true);

    }



    public static OpenCodeDecisionReviewItem ForPendingQuestion(string requestId, string title)

    {

        return new OpenCodeDecisionReviewItem(requestId, "Question", title, "Waiting for operator input", "Pending", true);

    }



    public static OpenCodeDecisionReviewItem ForApprovalResult(string requestId, OpenCodeApprovalReply reply, string permission)

    {

        var status = reply switch

        {

            OpenCodeApprovalReply.Once => "Allowed once",

            OpenCodeApprovalReply.Always => "Always allowed",

            OpenCodeApprovalReply.Reject => "Rejected",

            _ => reply.ToString(),

        };

        return new OpenCodeDecisionReviewItem(requestId, "Approval", permission, "Current session only", status, false);

    }



    public static OpenCodeDecisionReviewItem ForQuestionResult(string requestId, string summary, bool dismissed)

    {

        return new OpenCodeDecisionReviewItem(requestId, "Question", summary, "Current session only", dismissed ? "Dismissed" : "Answered", false);

    }

}



internal sealed class OpenCodeQuestionPromptViewItem : INotifyPropertyChanged

{

    private OpenCodeQuestionOptionViewItem? _selectedSingleOption;

    private string? _customAnswer;



    private OpenCodeQuestionPromptViewItem(

        string header,

        string question,

        bool allowsMultiple,

        bool allowsCustomAnswer,

        IReadOnlyList<OpenCodeQuestionOptionViewItem> options)

    {

        Header = header;

        Question = question;

        AllowsMultiple = allowsMultiple;

        AllowsCustomAnswer = allowsCustomAnswer;

        Options = options;

    }



    public event PropertyChangedEventHandler? PropertyChanged;



    public string Header { get; }



    public string Question { get; }



    public bool AllowsMultiple { get; }



    public bool AllowsCustomAnswer { get; }



    public IReadOnlyList<OpenCodeQuestionOptionViewItem> Options { get; }



    public bool IsSingleChoice => !AllowsMultiple;



    public OpenCodeQuestionOptionViewItem? SelectedSingleOption

    {

        get => _selectedSingleOption;

        set

        {

            if (ReferenceEquals(_selectedSingleOption, value))

            {

                return;

            }



            _selectedSingleOption = value;

            foreach (var option in Options)

            {

                option.IsSelected = ReferenceEquals(option, value);

            }



            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedSingleOption)));

        }

    }



    public string? CustomAnswer

    {

        get => _customAnswer;

        set

        {

            if (string.Equals(_customAnswer, value, StringComparison.Ordinal))

            {

                return;

            }



            _customAnswer = value;

            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CustomAnswer)));

        }

    }



    public static OpenCodeQuestionPromptViewItem Create(OpenCodeQuestionPrompt prompt)

    {

        var options = prompt.Options.Select(option => new OpenCodeQuestionOptionViewItem(option.Label, option.Description)).ToArray();

        return new OpenCodeQuestionPromptViewItem(prompt.Header, prompt.Question, prompt.AllowsMultiple, prompt.AllowsCustomAnswer, options);

    }



    public IEnumerable<string> BuildAnswer()

    {

        foreach (var option in Options.Where(option => option.IsSelected))

        {

            yield return option.Label;

        }



        if (AllowsCustomAnswer && !string.IsNullOrWhiteSpace(CustomAnswer))

        {

            yield return CustomAnswer.Trim();

        }

    }

}



internal sealed class OpenCodeQuestionOptionViewItem : INotifyPropertyChanged

{

    private bool _isSelected;



    public OpenCodeQuestionOptionViewItem(string label, string description)

    {

        Label = label;

        Description = description;

    }



    public event PropertyChangedEventHandler? PropertyChanged;



    public string Label { get; }



    public string Description { get; }



    public bool IsSelected

    {

        get => _isSelected;

        set

        {

            if (_isSelected == value)

            {

                return;

            }



            _isSelected = value;

            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));

        }

    }

}
