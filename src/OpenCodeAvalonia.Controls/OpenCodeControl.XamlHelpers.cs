using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed class MessageSideActionPanel : Panel
{
    public static readonly StyledProperty<double> ActionGapProperty =
        AvaloniaProperty.Register<MessageSideActionPanel, double>(nameof(ActionGap), 4);

    public static readonly StyledProperty<HorizontalAlignment> ContentHorizontalAlignmentProperty =
        AvaloniaProperty.Register<MessageSideActionPanel, HorizontalAlignment>(nameof(ContentHorizontalAlignment), HorizontalAlignment.Left);

    public double ActionGap
    {
        get => GetValue(ActionGapProperty);
        set => SetValue(ActionGapProperty, value);
    }

    public HorizontalAlignment ContentHorizontalAlignment
    {
        get => GetValue(ContentHorizontalAlignmentProperty);
        set => SetValue(ContentHorizontalAlignmentProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var content = Children.Count > 0 ? Children[0] : null;
        var actions = Children.Count > 1 ? Children[1] : null;
        var actionsVisible = actions?.IsVisible == true;

        var actionSize = default(Size);
        if (actionsVisible)
        {
            actions!.Measure(availableSize);
            actionSize = actions.DesiredSize;
        }

        var gap = actionsVisible ? ActionGap : 0;
        var contentAvailableWidth = double.IsInfinity(availableSize.Width)
            ? availableSize.Width
            : Math.Max(0, availableSize.Width - actionSize.Width - gap);

        content?.Measure(new Size(contentAvailableWidth, availableSize.Height));
        var contentSize = content?.DesiredSize ?? default;
        var desiredWidth = contentSize.Width + (actionsVisible ? gap + actionSize.Width : 0);
        var desiredHeight = Math.Max(contentSize.Height, actionSize.Height);

        if (!double.IsInfinity(availableSize.Width))
        {
            desiredWidth = Math.Min(desiredWidth, availableSize.Width);
        }

        return new Size(desiredWidth, desiredHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var content = Children.Count > 0 ? Children[0] : null;
        var actions = Children.Count > 1 ? Children[1] : null;
        var actionsVisible = actions?.IsVisible == true;
        var actionWidth = actionsVisible ? actions!.DesiredSize.Width : 0;
        var gap = actionsVisible ? ActionGap : 0;
        var contentWidth = Math.Min(content?.DesiredSize.Width ?? 0, Math.Max(0, finalSize.Width - actionWidth - gap));
        var totalWidth = contentWidth + (actionsVisible ? gap + actionWidth : 0);
        var startX = ContentHorizontalAlignment switch
        {
            HorizontalAlignment.Right => Math.Max(0, finalSize.Width - totalWidth),
            HorizontalAlignment.Center => Math.Max(0, (finalSize.Width - totalWidth) / 2),
            HorizontalAlignment.Stretch => 0,
            _ => 0,
        };

        if (ContentHorizontalAlignment == HorizontalAlignment.Stretch)
        {
            contentWidth = Math.Max(0, finalSize.Width - actionWidth - gap);
        }

        content?.Arrange(new Rect(startX, 0, contentWidth, finalSize.Height));
        if (actionsVisible)
        {
            var contentHeight = Math.Min(finalSize.Height, content?.DesiredSize.Height ?? finalSize.Height);
            var actionY = Math.Max(0, contentHeight - actions!.DesiredSize.Height);
            actions.Arrange(new Rect(startX + contentWidth + gap, actionY, actionWidth, actions.DesiredSize.Height));
        }

        return finalSize;
    }
}

internal sealed class MessageHorizontalAlignmentConverter : Avalonia.Data.Converters.IValueConverter
{
    public static MessageHorizontalAlignmentConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return IsUserRole(value) ? HorizontalAlignment.Right : HorizontalAlignment.Left;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }

    internal static bool IsUserRole(object? value)
    {
        return value is string role && string.Equals(role, nameof(OpenCodeMessageRole.User), StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsToolRole(object? value)
    {
        return value is string role && string.Equals(role, "Tool", StringComparison.OrdinalIgnoreCase);
    }
}

internal sealed class MessageRoleForegroundConverter : Avalonia.Data.Converters.IValueConverter
{
    public static MessageRoleForegroundConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (MessageHorizontalAlignmentConverter.IsUserRole(value))
        {
            return Brush.Parse("#7AA2F7");
        }

        if (MessageHorizontalAlignmentConverter.IsToolRole(value))
        {
            return Brush.Parse("#7DD3FC");
        }

        return value is string role && string.Equals(role, nameof(OpenCodeMessageRole.Assistant), StringComparison.OrdinalIgnoreCase)
            ? Brush.Parse("#8FD694")
            : Brush.Parse("#B9C4D2");
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

internal sealed class PositiveCountVisibilityConverter : Avalonia.Data.Converters.IValueConverter
{
    public static PositiveCountVisibilityConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is int count && count > 0;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

internal sealed class SyntaxTokenForegroundConverter : Avalonia.Data.Converters.IValueConverter
{
    public static SyntaxTokenForegroundConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value switch
        {
            OpenCodeSyntaxTokenKind.Keyword => Brush.Parse("#8AA4FF"),
            OpenCodeSyntaxTokenKind.String => Brush.Parse("#A7D59C"),
            OpenCodeSyntaxTokenKind.Comment => Brush.Parse("#7A8A99"),
            OpenCodeSyntaxTokenKind.Number => Brush.Parse("#F0C674"),
            OpenCodeSyntaxTokenKind.Type => Brush.Parse("#F7A072"),
            OpenCodeSyntaxTokenKind.Tag => Brush.Parse("#F28482"),
            OpenCodeSyntaxTokenKind.Attribute => Brush.Parse("#84D2F6"),
            OpenCodeSyntaxTokenKind.Operator => Brush.Parse("#D0D7DE"),
            OpenCodeSyntaxTokenKind.Punctuation => Brush.Parse("#9AA5B1"),
            _ => Brush.Parse("#E6EDF3"),
        };
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
