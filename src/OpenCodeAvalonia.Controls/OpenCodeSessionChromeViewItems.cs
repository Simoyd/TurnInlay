using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed record OpenCodeModelProviderViewItem(string ProviderId, string DisplayName);



internal sealed record OpenCodeToolActivityChipViewItem(string ToolName, string StatusText)

{

    public static OpenCodeToolActivityChipViewItem Create(OpenCodeToolActivity activity)

    {

        return new OpenCodeToolActivityChipViewItem(

            string.IsNullOrWhiteSpace(activity.ToolName) ? "tool" : activity.ToolName,

            activity.Status == OpenCodeToolStatus.Pending ? "Pending" : "Running");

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
