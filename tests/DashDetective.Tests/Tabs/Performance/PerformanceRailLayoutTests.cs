using DashDetective.Tabs.Performance;
using DashDetective.Tests.Services.Theming;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace DashDetective.Tests.Tabs.Performance;

/// <summary>
/// The contract the resource rail cards hold: at large text the reading moves under the name, and a
/// trimmed name or sub-label still offers its full text.
/// </summary>
public class PerformanceRailLayoutTests {
    [Theory]
    [InlineData(1.0, false)]
    [InlineData(1.2, false)]
    [InlineData(1.25, true)]
    [InlineData(2.0, true)]
    public void StacksReadings_Scale_StacksOnlyAtLargeText(double scale, bool expected) =>
        Assert.Equal(expected, PerformanceRailLayout.StacksReadings(scale));

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(0)]
    public void StacksReadings_UnusableScale_KeepsReadingBeside(double scale) =>
        Assert.False(PerformanceRailLayout.StacksReadings(scale));

    [Theory]
    [InlineData(1.0, 180)]
    [InlineData(1.75, 210)]
    [InlineData(double.NaN, 180)]
    public void MinRailWidth_Scale_RisesOnlyWhileStacked(double scale, double expected) =>
        Assert.Equal(expected, PerformanceRailLayout.MinRailWidth(scale));

    [Theory]
    [InlineData("resName", "{Binding Name}")]
    [InlineData("resSub", "{Binding Sub}")]
    public void RailCard_TrimmableText_TipsItsOwnText(string cssClass, string binding) {
        var text = Elements("TextBlock", cssClass).Single();

        Assert.Equal(binding, (string?)text.Attribute("Text"));
        Assert.Equal(binding, (string?)text.Attribute("ToolTip.Tip"));
    }

    // A local value outranks a style, so one here would silently pin the reading beside the name.
    [Fact]
    public void RailCard_Reading_IsPlacedByStylesAlone() {
        var reading = Elements("WrapPanel", "resReading").Single();

        foreach (var name in new[] { "Grid.Row", "Grid.Column", "Grid.ColumnSpan", "Orientation" })
            Assert.Null(reading.Attribute(name));
        Assert.All(reading.Elements(), line => Assert.Null(line.Attribute("HorizontalAlignment")));
    }

    private static IEnumerable<XElement> Elements(string type, string cssClass) =>
        XDocument.Load(Path.Combine(PaletteFile.SourceRoot(), "src/Tabs/Performance/PerformanceView.axaml"))
            .Descendants()
            .Where(e => e.Name.LocalName == type && (string?)e.Attribute("Classes") == cssClass);
}
