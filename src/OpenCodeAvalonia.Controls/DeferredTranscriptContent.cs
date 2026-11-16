using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Metadata;

namespace OpenCodeAvalonia.Controls;

// A template boundary, not an invisible eagerly constructed detail tree. Owns no
// subscriptions or cache; removing its child drops bindings and source references.
internal sealed class DeferredTranscriptContent : Decorator
{
    public DeferredTranscriptContent() => IsVisible = false;

    public static readonly StyledProperty<bool> IsContentEnabledProperty =
        AvaloniaProperty.Register<DeferredTranscriptContent, bool>(nameof(IsContentEnabled));
    public static readonly StyledProperty<IDataTemplate?> BodyTemplateProperty =
        AvaloniaProperty.Register<DeferredTranscriptContent, IDataTemplate?>(nameof(BodyTemplate));
    public static readonly AttachedProperty<OpenCodeMessageViewItem?> MessageProperty =
        AvaloniaProperty.RegisterAttached<DeferredTranscriptContent, Control, OpenCodeMessageViewItem?>("Message", inherits: true);

    public static OpenCodeMessageViewItem? GetMessage(Control control) => control.GetValue(MessageProperty);
    public static void SetMessage(Control control, OpenCodeMessageViewItem? value) => control.SetValue(MessageProperty, value);
    public OpenCodeMessageViewItem? Message => GetValue(MessageProperty);

    public bool IsContentEnabled
    {
        get => GetValue(IsContentEnabledProperty);
        set => SetValue(IsContentEnabledProperty, value);
    }

    [Content]
    public IDataTemplate? BodyTemplate
    {
        get => GetValue(BodyTemplateProperty);
        set => SetValue(BodyTemplateProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != IsContentEnabledProperty && change.Property != BodyTemplateProperty
            && change.Property != DataContextProperty) return;

        SetCurrentValue(IsVisibleProperty, IsContentEnabled);
        if (!IsContentEnabled || BodyTemplate is null || DataContext is null)
        {
            Child = null;
            return;
        }

        // DataContext can be replaced while a row/template is recycled. Reuse only
        // the same template's child, never a different kind's old namescope.
        if (change.Property == DataContextProperty && Child is not null)
        {
            Child.DataContext = DataContext;
            return;
        }
        var child = BodyTemplate.Build(DataContext);
        if (child is not null) child.DataContext = DataContext;
        Child = child;
    }
}
