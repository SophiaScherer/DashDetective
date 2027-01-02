using DashDetective.Tabs.Storage;
using DashDetective.Tests.Services.Theming;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace DashDetective.Tests.Tabs.Storage;

/// <summary>Covers <see cref="PartitionsTableLayout"/>: the Partitions panel and table widths follow the
/// text scale, the panel's is a pack width the board can cap, and the table scrolls sideways inside it. Sizes
/// are passed in, never measured.</summary>
public class PartitionsTableLayoutTests {
    [Fact]
    public void TableMinWidth_OneHundredPercent_IsThePanelFloorLessItsChrome() {
        Assert.Equal(406, PartitionsTableLayout.TableMinWidth(1));
    }

    [Fact]
    public void TableMinWidth_LargerText_GrowsInProportion() {
        Assert.Equal(609, PartitionsTableLayout.TableMinWidth(1.5));
        Assert.Equal(812, PartitionsTableLayout.TableMinWidth(2));
    }

    [Fact]
    public void TableMinWidth_SmallerText_Shrinks() {
        Assert.True(PartitionsTableLayout.TableMinWidth(0.8) < PartitionsTableLayout.BaseTableMinWidth);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(double.NaN)]
    public void Widths_UnusableScale_ActAsOneHundredPercent(double scale) {
        Assert.Equal(406, PartitionsTableLayout.TableMinWidth(scale));
        Assert.Equal(440, PartitionsTableLayout.PanelPackWidth(scale));
    }

    [Fact]
    public void PanelPackWidth_LargerText_GrowsInProportion() {
        Assert.Equal(660, PartitionsTableLayout.PanelPackWidth(1.5));
        Assert.Equal(880, PartitionsTableLayout.PanelPackWidth(2));
    }

    /// <summary>The padding is a C# mirror of Dimensions.axaml's <c>PanelPadding</c>; nothing else would
    /// catch the table's floor drifting from the panel's chrome.</summary>
    [Fact]
    public void PanelPadding_MatchesTheDimensionsDefault() {
        var dimensions = File.ReadAllText(Path.Combine(PaletteFile.SourceRoot(), "src/Shared/Styles/Dimensions.axaml"));
        var authored = PartitionsTableLayout.PanelPadding.ToString(CultureInfo.InvariantCulture);

        Assert.Contains($"<Thickness x:Key=\"PanelPadding\">{authored}</Thickness>", dimensions,
                        StringComparison.Ordinal);
    }

    [Fact]
    public void View_PanelHasAFixedFloorAndABoundPackWidth() {
        var panel = View().Descendants()
            .Single(e => e.Name.LocalName == "WidgetPanel" && (string?)e.Attribute("WidgetId") == "storage.partitions");

        Assert.Equal("440", (string?)panel.Attribute("MinWidth"));
        Assert.Contains(panel.Attributes(), a => a.Name.LocalName == "WidgetBoard.PackWidth"
                                                 && a.Value == "{Binding Page.PartitionsPackWidth}");
    }

    [Fact]
    public void View_TableScrollsSidewaysOnly_PinnedToTheViewport() {
        var table = View().Descendants().Single(e => e.Name.LocalName == "WidgetTable");
        var scroller = table.Parent!;

        Assert.Equal("ScrollViewer", scroller.Name.LocalName);
        Assert.Equal("Auto", (string?)scroller.Attribute("HorizontalScrollBarVisibility"));
        Assert.Equal("Disabled", (string?)scroller.Attribute("VerticalScrollBarVisibility"));
        Assert.Equal("{Binding Page.PartitionsTableMinWidth}", (string?)table.Attribute("MinWidth"));
        Assert.Equal("{Binding #PartitionsScroll.Viewport.Width}", (string?)table.Attribute("Width"));
    }

    private static XDocument View() =>
        XDocument.Load(Path.Combine(PaletteFile.SourceRoot(), "src/Tabs/Storage/StorageView.axaml"));
}
