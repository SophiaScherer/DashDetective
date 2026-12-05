namespace DashDetective.Tabs.Storage;

/// <summary>
/// The Partitions table's width floor. It is authored for text at 100 %, so it is multiplied by the text
/// scale: a fixed 440px that held six columns at 100 % ran them into each other at 150 %.
/// </summary>
internal static class PartitionsTableLayout {
    /// <summary>The panel's minimum width at 100 % text.</summary>
    internal const double BaseMinWidth = 440;

    /// <summary>The font size, in px at 100 % text, that <see cref="ScaleOf"/> measures against: the
    /// header's Caption rung.</summary>
    internal const double ReferenceFontSize = 12;

    /// <summary>The text scale a header at <paramref name="headerFontSize"/> implies, 1 at 100 %. An
    /// unusable size reads as 1.</summary>
    internal static double ScaleOf(double headerFontSize) =>
        double.IsFinite(headerFontSize) && headerFontSize > 0 ? headerFontSize / ReferenceFontSize : 1;

    /// <summary>The panel's minimum width at <paramref name="textScale"/>.</summary>
    internal static double MinWidth(double textScale) =>
        BaseMinWidth * (double.IsFinite(textScale) && textScale > 0 ? textScale : 1);
}
