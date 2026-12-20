using System.ComponentModel;
using TurnInlay.Core;

namespace TurnInlay.Controls;

internal sealed class TurnInlayQuestionRequestViewItem : ViewModelBase

{

    private TurnInlayQuestionRequestViewItem(string sessionId, string requestId, IReadOnlyList<TurnInlayQuestionPromptViewItem> prompts)

    {

        SessionId = sessionId;

        RequestId = requestId;

        Prompts = prompts;

    }



    public string SessionId { get; }



    public string RequestId { get; }



    public IReadOnlyList<TurnInlayQuestionPromptViewItem> Prompts { get; }



    public string DisplayTitle => Prompts.FirstOrDefault()?.Header ?? "Question";
    private bool _isResponsePending;
    public bool IsResponsePending
    {
        get => _isResponsePending;
        set { if (SetField(ref _isResponsePending, value)) OnPropertyChanged(nameof(PromptTitle)); }
    }
    public string PromptTitle => IsResponsePending ? "Sending response..." : "Input required";



    public static TurnInlayQuestionRequestViewItem Create(TurnInlayQuestionRequest request)

    {

        return new TurnInlayQuestionRequestViewItem(

            request.SessionId,

            request.RequestId,

            request.Questions.Select(TurnInlayQuestionPromptViewItem.Create).ToArray());

    }



    public TurnInlayQuestionResponse BuildResponse()

    {

        return new TurnInlayQuestionResponse(

            RequestId,

            Prompts.Select(prompt => (IReadOnlyList<string>)prompt.BuildAnswer().ToArray()).ToArray());

    }

}



internal sealed class TurnInlayApprovalReviewItem
{
    private TurnInlayApprovalReviewItem(
        string requestId,
        string sessionId,
        string status,
        string permission,
        IReadOnlyList<string> patterns,
        string? toolCallId,
        string? messageId,
        string decisionText,
        string? decisionMessage,
        bool isPending)
    {
        RequestId = requestId;
        SessionId = sessionId;
        Status = status;
        Permission = permission;
        Patterns = patterns;
        ToolCallId = toolCallId;
        MessageId = messageId;
        DecisionText = decisionText;
        DecisionMessage = decisionMessage;
        IsPending = isPending;
    }

    public string RequestId { get; }

    public string SessionId { get; }

    public string Status { get; }

    public string Permission { get; }

    public IReadOnlyList<string> Patterns { get; }

    public string? ToolCallId { get; }

    public string? MessageId { get; }

    public string DecisionText { get; }

    public string? DecisionMessage { get; }

    public bool IsPending { get; }

    public bool HasDecisionMessage => !string.IsNullOrWhiteSpace(DecisionMessage);

    public string PatternSummary => Patterns.Count switch
    {
        0 => "No patterns recorded",
        1 => Patterns[0],
        _ => $"{Patterns.Count} patterns: {string.Join(", ", Patterns.Take(3))}{(Patterns.Count > 3 ? ", ..." : string.Empty)}",
    };

    public string PatternDetail => Patterns.Count == 0 ? "No patterns recorded" : string.Join(Environment.NewLine, Patterns);

    public string ToolContext => string.IsNullOrWhiteSpace(ToolCallId) ? "Tool: not recorded" : $"Tool: {ToolCallId}";

    public string MessageContext => string.IsNullOrWhiteSpace(MessageId) ? "Message: not recorded" : $"Message: {MessageId}";

    public string AutomationName => $"{Status} approval {Permission}";

    public TurnInlayApprovalRequest? PendingRequest { get; private init; }
    public bool CanAlwaysAllow => PendingRequest?.CanAlwaysAllow == true;

    public static TurnInlayApprovalReviewItem ForPending(TurnInlayApprovalRequest request)
    {
        return new TurnInlayApprovalReviewItem(
            request.RequestId,
            request.SessionId,
            "Pending",
            request.Permission,
            request.Patterns,
            request.ToolCallId,
            request.MessageId,
            "Waiting for operator response",
            null,
            isPending: true) { PendingRequest = request };
    }

    public static TurnInlayApprovalReviewItem ForHistory(TurnInlayApprovalHistoryRecord record)
    {
        return new TurnInlayApprovalReviewItem(
            record.RequestId,
            record.SessionId,
            FormatStatus(record.Status),
            record.Permission,
            record.Patterns,
            record.ToolCallId,
            record.MessageId,
            FormatDecision(record),
            record.DecisionMessage,
            isPending: false);
    }

    private static string FormatStatus(TurnInlayApprovalRecordStatus status)
    {
        return status switch
        {
            TurnInlayApprovalRecordStatus.Pending => "Pending",
            TurnInlayApprovalRecordStatus.AllowedOnce => "Allowed once",
            TurnInlayApprovalRecordStatus.AlwaysAllowed => "Always allowed",
            TurnInlayApprovalRecordStatus.Rejected => "Rejected",
            _ => status.ToString(),
        };
    }

    private static string FormatDecision(TurnInlayApprovalHistoryRecord record)
    {
        var status = FormatStatus(record.Status);
        return record.ResolvedAtUtc is null
            ? status
            : $"{status} at {record.ResolvedAtUtc.Value.LocalDateTime:g}";
    }
}



internal sealed class TurnInlayQuestionPromptViewItem : INotifyPropertyChanged

{

    private TurnInlayQuestionOptionViewItem? _selectedSingleOption;

    private string? _customAnswer;



    private TurnInlayQuestionPromptViewItem(

        string header,

        string question,

        bool allowsMultiple,

        bool allowsCustomAnswer,

        IReadOnlyList<TurnInlayQuestionOptionViewItem> options)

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



    public IReadOnlyList<TurnInlayQuestionOptionViewItem> Options { get; }



    public bool IsSingleChoice => !AllowsMultiple;



    public TurnInlayQuestionOptionViewItem? SelectedSingleOption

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



    public static TurnInlayQuestionPromptViewItem Create(TurnInlayQuestionPrompt prompt)

    {

        var options = prompt.Options.Select(option => new TurnInlayQuestionOptionViewItem(option.Value, option.Label, option.Description)).ToArray();

        return new TurnInlayQuestionPromptViewItem(prompt.Header, prompt.Question, prompt.AllowsMultiple, prompt.AllowsCustomAnswer, options);

    }



    public IEnumerable<string> BuildAnswer()

    {

        foreach (var option in Options.Where(option => option.IsSelected))

        {

            yield return option.Value;

        }



        if (AllowsCustomAnswer && !string.IsNullOrWhiteSpace(CustomAnswer))

        {

            yield return CustomAnswer.Trim();

        }

    }

}



internal sealed class TurnInlayQuestionOptionViewItem : INotifyPropertyChanged

{

    private bool _isSelected;



    public TurnInlayQuestionOptionViewItem(string value, string label, string description)

    {

        Value = value;
        Label = label;

        Description = description;

    }



    public event PropertyChangedEventHandler? PropertyChanged;



    public string Value { get; }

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
