using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace OpenCodeAvalonia.Controls;

internal sealed class SelectableRichProseText : SelectableTextBlock
{
    private const double InfiniteMeasureFallbackWidth = 640;
    private const double MinimumWrappedMeasureWidth = 1;

    public static readonly StyledProperty<IReadOnlyList<OpenCodeTextBlockViewItem>> BlocksProperty =
        AvaloniaProperty.Register<SelectableRichProseText, IReadOnlyList<OpenCodeTextBlockViewItem>>(
            nameof(Blocks),
            Array.Empty<OpenCodeTextBlockViewItem>());

    public IReadOnlyList<OpenCodeTextBlockViewItem> Blocks
    {
        get => GetValue(BlocksProperty);
        set => SetValue(BlocksProperty, value ?? Array.Empty<OpenCodeTextBlockViewItem>());
    }

    protected override Type StyleKeyOverride => typeof(SelectableTextBlock);

    protected override Size MeasureOverride(Size availableSize)
    {
        if (TextWrapping != TextWrapping.NoWrap
            && (!double.IsFinite(availableSize.Width) || availableSize.Width < MinimumWrappedMeasureWidth))
        {
            availableSize = new Size(FindFiniteMeasureWidth(), availableSize.Height);
        }

        return base.MeasureOverride(availableSize);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == BlocksProperty)
        {
            RebuildInlines();
        }
    }

    private void RebuildInlines()
    {
        var inlines = new InlineCollection();

        Text = null;
        for (var index = 0; index < Blocks.Count; index++)
        {
            var block = Blocks[index];
            var separator = index < Blocks.Count - 1 ? "\n" : string.Empty;

            if (block.IsHeading)
            {
                if (block.Text.Length > 0)
                {
                    inlines.Add(new Run(block.Text + separator)
                    {
                        FontWeight = FontWeight.SemiBold,
                    });
                }

                continue;
            }

            if (block.DisplayText.Length > 0)
            {
                inlines.Add(new Run(block.DisplayText + separator));
            }
        }

        Inlines = inlines;
    }

    private double FindFiniteMeasureWidth()
    {
        foreach (var ancestor in this.GetVisualAncestors().OfType<Control>())
        {
            var width = ancestor.Bounds.Width;
            if (double.IsFinite(width) && width >= MinimumWrappedMeasureWidth)
            {
                return width;
            }
        }

        return InfiniteMeasureFallbackWidth;
    }
}
