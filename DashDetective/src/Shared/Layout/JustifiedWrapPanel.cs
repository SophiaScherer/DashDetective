using Avalonia;
using Avalonia.Controls;
using System;

namespace DashDetective.Shared.Layout;

/// <summary>
/// A justified <see cref="WrapPanel"/> that asks only for the width its children need. The stock one asks
/// for all it is offered, which stretches a content-sized parent such as the Settings column.
/// </summary>
internal sealed class JustifiedWrapPanel : WrapPanel {
    public JustifiedWrapPanel() => ItemsAlignment = WrapPanelItemsAlignment.Justify;

    protected override Size MeasureOverride(Size availableSize) {
        var size = base.MeasureOverride(availableSize);

        var width = 0.0;
        var shown = 0;
        foreach (var child in Children) {
            if (!child.IsVisible)
                continue;
            width += child.DesiredSize.Width;
            shown++;
        }
        width += ItemSpacing * Math.Max(0, shown - 1);

        return size.WithWidth(Math.Min(width, availableSize.Width));
    }
}
