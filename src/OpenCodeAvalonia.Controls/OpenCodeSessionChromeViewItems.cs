using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed record OpenCodeModelProviderViewItem(string ProviderId, string DisplayName);



internal sealed record OpenCodeToolActivityChipViewItem(
    string ToolName,
    string StatusText,
    string? SourceMessageId = null,
    string? ToolCallId = null,
    OpenCodeSessionReference? ChildSession = null)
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

    public static OpenCodeToolActivityChipViewItem Create(OpenCodeToolActivity activity)
    {
        return new OpenCodeToolActivityChipViewItem(
            string.IsNullOrWhiteSpace(activity.ToolName) ? "tool" : activity.ToolName,
            FormatStatus(activity.Status),
            SourceMessageId: string.IsNullOrWhiteSpace(activity.SourceMessageId) ? null : activity.SourceMessageId.Trim(),
            ToolCallId: string.IsNullOrWhiteSpace(activity.CallId) ? null : activity.CallId.Trim());
    }

    public static OpenCodeToolActivityChipViewItem Create(
        OpenCodeToolMessagePart part,
        string messageId,
        OpenCodeSessionReference? childSession)
    {
        var toolName = string.IsNullOrWhiteSpace(part.ToolName) ? "tool" : part.ToolName;
        return new OpenCodeToolActivityChipViewItem(
            toolName,
            FormatStatus(part.Status),
            string.IsNullOrWhiteSpace(messageId) ? null : messageId.Trim(),
            string.IsNullOrWhiteSpace(part.CallId) ? null : part.CallId.Trim(),
            childSession);
    }

    private static string FormatStatus(OpenCodeToolStatus status)
    {
        return status == OpenCodeToolStatus.Pending ? "Pending" : "Running";
    }
}



internal sealed record OpenCodeTodoItemViewItem(
    string Content,
    OpenCodeTodoStatus Status,
    string? RawStatus,
    string StatusText,
    OpenCodeTodoPriority Priority,
    string? RawPriority,
    string PriorityText)

{

    public bool IsInProgress => Status == OpenCodeTodoStatus.InProgress;

    public bool IsFinished => Status is OpenCodeTodoStatus.Completed or OpenCodeTodoStatus.Cancelled;

    public static OpenCodeTodoItemViewItem Create(OpenCodeTodoItem item)

    {

        return new OpenCodeTodoItemViewItem(
            item.Content,
            item.Status,
            item.RawStatus,
            FormatStatus(item),
            item.Priority,
            item.RawPriority,
            FormatPriority(item));

    }



    private static string FormatStatus(OpenCodeTodoItem item)

    {

        return item.Status switch

        {

            OpenCodeTodoStatus.Pending => "Pending",

            OpenCodeTodoStatus.InProgress => "Active",

            OpenCodeTodoStatus.Completed => "Done",

            OpenCodeTodoStatus.Cancelled => "Cancelled",

            OpenCodeTodoStatus.Failed => "Failed",

            _ => string.IsNullOrWhiteSpace(item.RawStatus) ? "Unknown" : item.RawStatus.Trim(),

        };

    }



    private static string FormatPriority(OpenCodeTodoItem item)

    {

        return item.Priority switch

        {

            OpenCodeTodoPriority.Low => "Low",

            OpenCodeTodoPriority.Medium => "Medium",

            OpenCodeTodoPriority.High => "High",

            _ => string.IsNullOrWhiteSpace(item.RawPriority) ? "Priority unknown" : item.RawPriority.Trim(),

        };

    }

}
