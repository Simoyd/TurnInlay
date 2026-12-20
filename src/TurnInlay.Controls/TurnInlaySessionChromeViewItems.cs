using TurnInlay.Core;

namespace TurnInlay.Controls;

internal sealed record TurnInlayModelProviderViewItem(string ProviderId, string DisplayName);



internal sealed record TurnInlayToolActivityChipViewItem(
    string ToolName,
    string StatusText,
    string? SourceMessageId = null,
    string? ToolCallId = null,
    TurnInlaySessionReference? ChildSession = null)
{
    public bool CanOpenChildSession => ChildSession is not null;

    public bool IsStatusOnly => !CanOpenChildSession;

    public string DisplayText => $"{ToolName} {StatusText}";

    public string AutomationName => CanOpenChildSession
        ? $"Open child session for {ToolName}"
        : DisplayText;

    public string HelpText => CanOpenChildSession
        ? "Opens the child session for this task tool."
        : DisplayText;

    public static TurnInlayToolActivityChipViewItem Create(TurnInlayToolActivity activity)
    {
        return new TurnInlayToolActivityChipViewItem(
            string.IsNullOrWhiteSpace(activity.ToolName) ? "tool" : activity.ToolName,
            FormatStatus(activity.Status),
            SourceMessageId: string.IsNullOrWhiteSpace(activity.SourceMessageId) ? null : activity.SourceMessageId.Trim(),
            ToolCallId: string.IsNullOrWhiteSpace(activity.CallId) ? null : activity.CallId.Trim());
    }

    public static TurnInlayToolActivityChipViewItem Create(
        TurnInlayToolMessagePart part,
        string messageId,
        TurnInlaySessionReference? childSession)
    {
        var toolName = string.IsNullOrWhiteSpace(part.ToolName) ? "tool" : part.ToolName;
        return new TurnInlayToolActivityChipViewItem(
            toolName,
            FormatStatus(part.Status),
            string.IsNullOrWhiteSpace(messageId) ? null : messageId.Trim(),
            string.IsNullOrWhiteSpace(part.CallId) ? null : part.CallId.Trim(),
            childSession);
    }

    private static string FormatStatus(TurnInlayToolStatus status)
    {
        return status == TurnInlayToolStatus.Pending ? "Pending" : "Running";
    }
}



internal sealed record TurnInlayTodoItemViewItem(
    string Content,
    TurnInlayTodoStatus Status,
    string? RawStatus,
    string StatusText,
    TurnInlayTodoPriority Priority,
    string? RawPriority,
    string PriorityText)

{

    public bool IsInProgress => Status == TurnInlayTodoStatus.InProgress;

    public bool IsFinished => Status is TurnInlayTodoStatus.Completed or TurnInlayTodoStatus.Cancelled;

    public static TurnInlayTodoItemViewItem Create(TurnInlayTodoItem item)

    {

        return new TurnInlayTodoItemViewItem(
            item.Content,
            item.Status,
            item.RawStatus,
            FormatStatus(item),
            item.Priority,
            item.RawPriority,
            FormatPriority(item));

    }



    private static string FormatStatus(TurnInlayTodoItem item)

    {

        return item.Status switch

        {

            TurnInlayTodoStatus.Pending => "Pending",

            TurnInlayTodoStatus.InProgress => "Active",

            TurnInlayTodoStatus.Completed => "Done",

            TurnInlayTodoStatus.Cancelled => "Cancelled",

            TurnInlayTodoStatus.Failed => "Failed",

            _ => string.IsNullOrWhiteSpace(item.RawStatus) ? "Unknown" : item.RawStatus.Trim(),

        };

    }



    private static string FormatPriority(TurnInlayTodoItem item)

    {

        return item.Priority switch

        {

            TurnInlayTodoPriority.Low => "Low",

            TurnInlayTodoPriority.Medium => "Medium",

            TurnInlayTodoPriority.High => "High",

            _ => string.IsNullOrWhiteSpace(item.RawPriority) ? "Priority unknown" : item.RawPriority.Trim(),

        };

    }

}
