using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;

namespace OpenCodeAvalonia.Controls;

// Keeps the real presenter in width-aware layout while excluding unfinished content
// from painting, input and the accessible reading tree. No duplicate visual host.
internal sealed class TranscriptPresentationGate : Border
{
    public static readonly StyledProperty<bool> IsCommittedProperty =
        AvaloniaProperty.Register<TranscriptPresentationGate, bool>(nameof(IsCommitted), true);

    public bool IsCommitted
    {
        get => GetValue(IsCommittedProperty);
        set => SetValue(IsCommittedProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != IsCommittedProperty) return;
        SetCurrentValue(OpacityProperty, IsCommitted ? 1d : 0d);
        SetCurrentValue(IsHitTestVisibleProperty, IsCommitted);
        SetCurrentValue(IsEnabledProperty, IsCommitted);
        (ControlAutomationPeer.FromElement(this) as PresentationPeer)?.Refresh();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new PresentationPeer(this);

    private sealed class PresentationPeer(TranscriptPresentationGate owner) : ControlAutomationPeer(owner)
    {
        internal void Refresh() => InvalidateChildren();
        protected override IReadOnlyList<AutomationPeer> GetChildrenCore() => owner.IsCommitted ? base.GetChildrenCore() ?? [] : [];
    }
}
