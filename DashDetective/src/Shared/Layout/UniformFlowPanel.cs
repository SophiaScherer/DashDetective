using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using System;
using System.Collections.Generic;

namespace DashDetective.Shared.Layout;

/// <summary>
/// Lays children out in equal-width columns that wrap to a new row rather than shrinking past
/// <see cref="MinItemWidth"/>. Replaces a <c>UniformGrid</c> with a hardcoded <c>Columns</c>, which
/// squeezes its cells instead of reflowing. Column count comes from <see cref="FlowLayout"/>.
///
/// The panel owns the gutter via <see cref="ColumnSpacing"/> / <see cref="RowSpacing"/>, so call
/// sites drop the negative-margin-on-panel idiom — that cancellation assumes a fixed column count
/// and stops working once the count varies.
///
/// With <see cref="DragGrip"/> set it also drags to reorder, through the same
/// <see cref="ReorderablePanel"/> a <see cref="WidgetBoard"/> uses. Unlike a board, its children are
/// usually generated from a collection, so the ids come off the item view models and the order is
/// re-applied whenever the generator rebuilds them.
/// </summary>
public class UniformFlowPanel : ReorderablePanel {
    /// <summary>Narrowest a column may get before the panel wraps to another row. 0 disables wrapping.</summary>
    public static readonly StyledProperty<double> MinItemWidthProperty =
        AvaloniaProperty.Register<UniformFlowPanel, double>(nameof(MinItemWidth));

    /// <summary>Upper bound on columns however wide the panel gets. 0 (the default) means unlimited.</summary>
    public static readonly StyledProperty<int> MaxColumnsProperty =
        AvaloniaProperty.Register<UniformFlowPanel, int>(nameof(MaxColumns));

    public static readonly StyledProperty<double> ColumnSpacingProperty =
        AvaloniaProperty.Register<UniformFlowPanel, double>(nameof(ColumnSpacing));

    public static readonly StyledProperty<double> RowSpacingProperty =
        AvaloniaProperty.Register<UniformFlowPanel, double>(nameof(RowSpacing));

    /// <summary>What may start a drag here. Read once, when the panel enters the tree — set it in
    /// markup, not from a binding that changes later.</summary>
    public static readonly StyledProperty<ReorderGrip> DragGripProperty =
        AvaloniaProperty.Register<UniformFlowPanel, ReorderGrip>(nameof(DragGrip));

    /// <summary>Grow <see cref="MinItemWidth"/> with the text scale above 100 %, so a card stays wide
    /// enough for its value. Off by default: only a panel of text-bearing cards wants it.</summary>
    public static readonly StyledProperty<bool> MinItemWidthFollowsTextProperty =
        AvaloniaProperty.Register<UniformFlowPanel, bool>(nameof(MinItemWidthFollowsText));

    // The type ladder's caption rung at 100 %; the only thing text scale rewrites is that ladder.
    private const double CaptionSizeAtFullScale = 12;

    private readonly List<double> _rowHeights = new();
    private int _columns = 1;
    private double _textScale = 1;
    private IDisposable? _scaleSubscription;

    static UniformFlowPanel() {
        AffectsMeasure<UniformFlowPanel>(MinItemWidthProperty, MaxColumnsProperty,
                                         ColumnSpacingProperty, RowSpacingProperty,
                                         MinItemWidthFollowsTextProperty);
    }

    /// <summary>The minimum a column may shrink to: the base width times the text scale, above 100 % only.</summary>
    internal static double EffectiveMinWidth(double minItemWidth, double textScale, bool followsText) =>
        followsText ? minItemWidth * Math.Max(1, textScale) : minItemWidth;

    /// <summary>The scale the panel last observed. Settable for tests, which have no resource to watch.</summary>
    internal double TextScale {
        get => _textScale;
        set {
            if (_textScale == value)
                return;

            _textScale = value;
            InvalidateMeasure();
        }
    }

    public bool MinItemWidthFollowsText {
        get => GetValue(MinItemWidthFollowsTextProperty);
        set => SetValue(MinItemWidthFollowsTextProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) {
        base.OnAttachedToVisualTree(e);
        _scaleSubscription?.Dispose();
        _scaleSubscription = this.GetResourceObservable("TextSizeCaption").Subscribe(new ScaleObserver(this));
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) {
        _scaleSubscription?.Dispose();
        _scaleSubscription = null;
        base.OnDetachedFromVisualTree(e);
    }

    private sealed class ScaleObserver(UniformFlowPanel panel) : IObserver<object?> {
        public void OnNext(object? value) {
            if (value is double size && size > 0)
                panel.TextScale = size / CaptionSizeAtFullScale;
        }

        public void OnError(Exception error) { }

        public void OnCompleted() { }
    }

    public double MinItemWidth {
        get => GetValue(MinItemWidthProperty);
        set => SetValue(MinItemWidthProperty, value);
    }

    public int MaxColumns {
        get => GetValue(MaxColumnsProperty);
        set => SetValue(MaxColumnsProperty, value);
    }

    /// <summary>Horizontal gap between columns.</summary>
    public double ColumnSpacing {
        get => GetValue(ColumnSpacingProperty);
        set => SetValue(ColumnSpacingProperty, value);
    }

    /// <summary>Vertical gap between rows.</summary>
    public double RowSpacing {
        get => GetValue(RowSpacingProperty);
        set => SetValue(RowSpacingProperty, value);
    }

    public ReorderGrip DragGrip {
        get => GetValue(DragGripProperty);
        set => SetValue(DragGripProperty, value);
    }

    protected override bool Reorderable => DragGrip != ReorderGrip.None;

    /// <summary>The whole item is the handle, minus anything inside it that takes clicks of its own —
    /// a press on a button in a card is aimed at the button.</summary>
    public override bool TryGetHandle(Visual source, out ReorderHandle handle) {
        handle = default;
        if (DragGrip == ReorderGrip.None)
            return false;

        Control? marked = null;
        foreach (var node in source.GetSelfAndVisualAncestors()) {
            if (node is Control candidate && ReferenceEquals(candidate.GetVisualParent(), this)) {
                if (!IsShown(candidate) || (DragGrip == ReorderGrip.Marked && marked is null))
                    return false;

                handle = new ReorderHandle(candidate, Inner(candidate), marked ?? candidate);
                return true;
            }

            if (node is Control element && Reorder.GetIsGrip(element))
                marked = element;

            // Below the item root, so this is a control the press belongs to rather than the card. A
            // marked grip has already said which part is draggable, so it needs no such rule.
            if (DragGrip == ReorderGrip.Item && node is Button or ToggleButton or TextBox or ComboBox or ScrollBar)
                return false;
        }

        return false;
    }

    protected override Size MeasureOverride(Size availableSize) {
        CollectVisible();
        _rowHeights.Clear();
        RowEnds.Clear();
        if (Visible.Count == 0) {
            _columns = 1;
            return default;
        }

        _columns = FlowLayout.ColumnCount(availableSize.Width,
                                          EffectiveMinWidth(MinItemWidth, _textScale, MinItemWidthFollowsText), ColumnSpacing,
                                          Visible.Count, MaxColumns);
        var itemWidth = FlowLayout.ItemWidth(availableSize.Width, _columns, ColumnSpacing);

        // An unconstrained slot (Auto column, horizontal StackPanel) has no width to divide, so let
        // the children ask for what they want and size the columns to the widest.
        var unconstrained = !double.IsFinite(availableSize.Width);
        var measureWidth = unconstrained ? double.PositiveInfinity : itemWidth;

        var rowHeight = 0.0;
        var widest = 0.0;
        for (var i = 0; i < Visible.Count; i++) {
            var child = Visible[i];

            // The dragged item keeps the width it was picked up at, so its content cannot re-wrap
            // under the cursor while the columns behind it reflow. The rest measure at the
            // pixel-snapped width their column will be arranged at.
            var childWidth = ReferenceEquals(child, Drag.Dragged)
                ? Drag.DragSize.Width
                : unconstrained
                    ? measureWidth
                    : SnappedWidth(child, i % _columns * (itemWidth + ColumnSpacing), itemWidth,
                                   availableSize.Width);
            child.Measure(new Size(childWidth, double.PositiveInfinity));
            rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
            widest = Math.Max(widest, child.DesiredSize.Width);
            if ((i + 1) % _columns == 0) {
                _rowHeights.Add(rowHeight);
                RowEnds.Add(i + 1);
                rowHeight = 0;
            }
        }
        if (Visible.Count % _columns != 0) {
            _rowHeights.Add(rowHeight);
            RowEnds.Add(Visible.Count);
        }

        if (unconstrained)
            itemWidth = widest;

        var height = 0.0;
        foreach (var h in _rowHeights)
            height += h;
        height += RowSpacing * Math.Max(0, _rowHeights.Count - 1);

        var totalWidth = itemWidth * _columns + ColumnSpacing * (_columns - 1);
        return new Size(totalWidth, height);
    }

    protected override Size ArrangeOverride(Size finalSize) {
        if (Visible.Count == 0 || _rowHeights.Count == 0)
            return finalSize;

        // Column count is kept from the measure pass so it stays in step with the row heights
        // measured against it; only the width is re-derived, since arrange can differ slightly.
        var itemWidth = FlowLayout.ItemWidth(finalSize.Width, _columns, ColumnSpacing);
        var y = 0.0;

        for (var row = 0; row < _rowHeights.Count; row++) {
            var rowHeight = _rowHeights[row];
            for (var column = 0; column < _columns; column++) {
                var index = row * _columns + column;
                if (index >= Visible.Count)
                    break;

                var x = column * (itemWidth + ColumnSpacing);
                Visible[index].Arrange(Placed(index, new Rect(x, y, itemWidth, rowHeight), finalSize));
            }
            y += rowHeight + RowSpacing;
        }

        return finalSize;
    }

}
