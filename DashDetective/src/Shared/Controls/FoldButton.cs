using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using System;

namespace DashDetective.Shared.Controls;

/// <summary>
/// A <see cref="WidgetPanel"/>'s fold chevron: a plain Button that also exposes the UI Automation
/// ExpandCollapse pattern, so a screen reader hears whether the widget is open or shut. Not a
/// ToggleButton, whose checked and pressed states Fluent would need undone.
/// </summary>
public class FoldButton : Button {
    public static readonly StyledProperty<bool> IsExpandedProperty =
        AvaloniaProperty.Register<FoldButton, bool>(nameof(IsExpanded), defaultValue: true);

    // The chevron styles select the exact Button type, so a subclass borrows its style key.
    protected override Type StyleKeyOverride => typeof(Button);

    /// <summary>Whether the widget's body is showing. Set by the owning panel, never by the user directly.</summary>
    public bool IsExpanded {
        get => GetValue(IsExpandedProperty);
        set => SetValue(IsExpandedProperty, value);
    }

    /// <summary>Folds or unfolds as a click would; the panel's Click handler owns the actual state.</summary>
    internal void Toggle() => OnClick();

    /// <summary>The pattern state for an expanded flag.</summary>
    internal static ExpandCollapseState StateFor(bool expanded) =>
        expanded ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed;

    // Held so a state change reaches the peer without creating one for every chevron on screen.
    private FoldButtonPeer? _peer;

    protected override AutomationPeer OnCreateAutomationPeer() => _peer = new FoldButtonPeer(this);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);

        if (change.Property == IsExpandedProperty && change.OldValue is bool old && change.NewValue is bool now)
            _peer?.Raise(old, now);
    }

    private sealed class FoldButtonPeer(FoldButton owner) : ButtonAutomationPeer(owner), IExpandCollapseProvider {
        public ExpandCollapseState ExpandCollapseState => StateFor(owner.IsExpanded);

        public bool ShowsMenu => false;

        public void Expand() {
            EnsureEnabled();
            if (!owner.IsExpanded)
                owner.Toggle();
        }

        public void Collapse() {
            EnsureEnabled();
            if (owner.IsExpanded)
                owner.Toggle();
        }

        public void Raise(bool wasExpanded, bool isExpanded) =>
            RaisePropertyChangedEvent(ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty,
                                      StateFor(wasExpanded), StateFor(isExpanded));
    }
}
