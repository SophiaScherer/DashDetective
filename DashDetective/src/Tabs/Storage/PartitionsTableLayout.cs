namespace DashDetective.Tabs.Storage;

/// <summary>
/// The Partitions panel's and table's widths. Both are authored for text at 100 %, where a fixed width ran
/// the columns together at 150 %, so both follow the text scale.
/// </summary>
internal static class PartitionsTableLayout {
    /// <summary>The room the panel wants before sharing a row, at 100 % text.</summary>
    internal const double BasePanelWidth = 440;

    /// <summary>Mirrors Dimensions.axaml's <c>PanelPadding</c>.</summary>
    internal const double PanelPadding = 16;

    // Padding and the 1px border, both sides: what separates the table's width from the panel's.
    private const double PanelChrome = 2 * PanelPadding + 2 * 1;

    /// <summary>The table's minimum width at 100 % text.</summary>
    internal const double BaseTableMinWidth = BasePanelWidth - PanelChrome;

    /// <summary>The panel's <c>WidgetBoard.PackWidth</c>: scaled, which keeps Disk Activity off its row.
    /// The board caps it at the page.</summary>
    internal static double PanelPackWidth(double textScale) => BasePanelWidth * Usable(textScale);

    /// <summary>The table's floor, below which it scrolls sideways inside its panel.</summary>
    internal static double TableMinWidth(double textScale) => BaseTableMinWidth * Usable(textScale);

    // An unusable scale reads as 100 %.
    private static double Usable(double textScale) =>
        double.IsFinite(textScale) && textScale > 0 ? textScale : 1;
}
