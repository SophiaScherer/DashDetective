namespace DashDetective.Tabs.Performance;

/// <summary>How a resource rail card lays out at a given text scale.</summary>
internal static class PerformanceRailLayout {
    /// <summary>The text scale above which a name and its reading no longer fit side by side.</summary>
    private const double StackAbove = 1.2;

    /// <summary>Whether the reading moves under the name. An unusable scale keeps it beside.</summary>
    internal static bool StacksReadings(double textScale) =>
        double.IsFinite(textScale) && textScale > StackAbove;

    /// <summary>The rail column's floor. Stacked, a reading like "999 Mbps" runs past its card below
    /// 210px.</summary>
    internal static double MinRailWidth(double textScale) => StacksReadings(textScale) ? 210 : 180;
}
