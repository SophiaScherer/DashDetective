using Avalonia;
using Avalonia.Controls;
using System;

namespace DashDetective.Shared.Layout;

/// <summary>
/// A key and its value on one line: the key keeps its own width until it would push the value out, then
/// wraps, giving up no more than 40 % of the row to a long value. Takes exactly those two children.
/// </summary>
public sealed class KeyValuePanel : Panel {
    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<KeyValuePanel, double>(nameof(Spacing));

    // At half, a one-word key that has room split mid-word at 200 % text.
    private const double ValueShare = 0.4;

    static KeyValuePanel() => AffectsMeasure<KeyValuePanel>(SpacingProperty);

    /// <summary>The gap between the key and the value.</summary>
    public double Spacing {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    /// <summary>The widest the key may be before it wraps: what the value leaves it, the value being
    /// guaranteed no more than its share of the row.</summary>
    internal static double KeyCap(double available, double gap, double valueWidth) {
        if (!double.IsFinite(available))
            return double.PositiveInfinity;

        var room = Math.Max(0, available - gap);
        return room - Math.Min(valueWidth, room * ValueShare);
    }

    protected override Size MeasureOverride(Size availableSize) {
        var (key, value) = (Children[0], Children[1]);

        // Unbounded first, for the width the value would like.
        value.Measure(Size.Infinity);
        var natural = value.DesiredSize.Width;

        key.Measure(new Size(KeyCap(availableSize.Width, Spacing, natural), double.PositiveInfinity));
        var left = double.IsFinite(availableSize.Width)
            ? Math.Max(0, availableSize.Width - key.DesiredSize.Width - Spacing)
            : natural;
        value.Measure(new Size(left, double.PositiveInfinity));

        return new Size(key.DesiredSize.Width + Spacing + value.DesiredSize.Width,
                        Math.Max(key.DesiredSize.Height, value.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize) {
        var (key, value) = (Children[0], Children[1]);

        var keyWidth = Math.Min(key.DesiredSize.Width, finalSize.Width);
        key.Arrange(new Rect(0, 0, keyWidth, finalSize.Height));

        // The value takes the rest, so it wraps flush against the row's right edge.
        var x = keyWidth + Spacing;
        value.Arrange(new Rect(x, 0, Math.Max(0, finalSize.Width - x), finalSize.Height));
        return finalSize;
    }
}
