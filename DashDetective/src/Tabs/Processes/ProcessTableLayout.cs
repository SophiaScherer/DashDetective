using DashDetective.Shared.Layout;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DashDetective.Tabs.Processes;

/// <summary>
/// The Processes table's column arithmetic. Every column is always shown: below the width at which the
/// weighted split still clears each column's minimum, the table scrolls sideways instead of dropping
/// columns, so no reading is ever taken off screen.
///
/// The header and the shared row template both size off <see cref="Definitions"/>, so they cannot
/// drift out of alignment. Metrics come from <see cref="ProcessColumns"/>.
/// </summary>
public static class ProcessTableLayout {
    /// <summary>Gap between columns, matching the table's ColumnSpacing.</summary>
    internal const double Spacing = 4;

    /// <summary>The table's ColumnDefinitions for a column order — the weights permuted to match it,
    /// so reordering the columns is a matter of what this string says and nothing else.</summary>
    public static string Definitions(IReadOnlyList<ProcessColumnId> order) {
        var builder = new StringBuilder();
        foreach (var id in order) {
            if (builder.Length > 0)
                builder.Append(',');
            builder.Append(ProcessColumns.WeightOf(id).ToString(CultureInfo.InvariantCulture)).Append('*');
        }

        return builder.ToString();
    }

    /// <summary>The narrowest the table may be laid out at: the width where the weighted split still
    /// meets every column's minimum, plus the gaps between them. Narrower than this and the table
    /// scrolls horizontally. Order-independent — the same columns are present either way. Shares
    /// <see cref="WeightedRowLayout.RequiredWidth"/> with the widget board, so one piece of arithmetic
    /// answers "does this weighted row still fit".</summary>
    public static double MinTableWidth { get; } = RequiredWidth(1);

    /// <summary>The same floor at <paramref name="textScale"/>. Only the column minimums scale — they are
    /// widths of text, which grows with the Text size — and the gaps between columns stay put. An unusable
    /// scale reads as 100 %.</summary>
    public static double MinTableWidthAt(double textScale) =>
        RequiredWidth(double.IsFinite(textScale) && textScale > 0 ? textScale : 1);

    /// <summary>The page width at 100 % text below which the filter takes a line of its own: the actions,
    /// the selection count and a usable field no longer fit side by side.</summary>
    private const double FilterRowBreakpoint = 560;

    /// <summary>Whether the filter row stacks at this page width. An unmeasured width does not.</summary>
    internal static bool StacksFilterRow(double width, double textScale) =>
        width > 0 && width < FilterRowBreakpoint * textScale;

    /// <summary>The name cell's chevron slot: 16px, widening once the glyph (about 10px at 100 % text)
    /// outgrows it.</summary>
    internal static double ChevronSlotWidth(double textScale) => Math.Max(16, 10 * textScale);

    private static double RequiredWidth(double textScale) {
        var order = ProcessColumns.DefaultOrder;
        var weights = new double[order.Count];
        var minimums = new double[order.Count];
        for (var i = 0; i < order.Count; i++) {
            weights[i] = ProcessColumns.WeightOf(order[i]);
            minimums[i] = ProcessColumns.MinWidthOf(order[i]) * textScale;
        }

        return WeightedRowLayout.RequiredWidth(weights, minimums) + Spacing * (order.Count - 1);
    }
}
