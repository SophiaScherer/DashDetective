using DashDetective.Tests.Services.Theming;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace DashDetective.Tests.Tabs.Performance;

/// <summary>
/// The detail pane fits beside the rail at the window minimum, and what does not fit inside it trims or
/// wraps rather than running off the page.
/// </summary>
public class PerformanceDetailPaneTests {
    /// <summary>The 640 minimum less the collapsed navigation rail, the resource rail and the splitter
    /// leaves under 300 at 200 % text.</summary>
    [Fact]
    public void DetailColumn_MinimumFitsTheNarrowestPage() {
        var column = View().Descendants().Where(e => e.Name.LocalName == "ColumnDefinition").Last();

        Assert.True(double.Parse((string)column.Attribute("MinWidth")!, CultureInfo.InvariantCulture) <= 220);
    }

    [Fact]
    public void ViewToggle_WrapsUnderTheCaptionAndCanStack() {
        var caption = Assert.Single(View().Descendants(),
            e => (string?)e.Attribute("Text") == "{Binding SelectedResource.ChartCaption}");
        var row = caption.Parent!;
        var toggle = row.Elements().Last();

        Assert.Equal("WrapPanel", row.Name.LocalName);
        Assert.Equal("Justify", (string?)row.Attribute("ItemsAlignment"));
        Assert.Equal("WrapPanel", Assert.Single(toggle.Elements()).Name.LocalName);
        Assert.Equal("{Binding SelectedResource.ChartCaption}", (string?)caption.Attribute("ToolTip.Tip"));
    }

    [Fact]
    public void JumpLink_LabelCanTrim() {
        var lead = Assert.Single(View().Descendants(), e => e.Name.LocalName == "WidgetPanel.HeaderLead");
        var label = Assert.Single(lead.Descendants(), e => e.Name.LocalName == "TextBlock");

        Assert.Equal("CharacterEllipsis", (string?)label.Attribute("TextTrimming"));
        Assert.DoesNotContain(lead.Descendants(), e => e.Name.LocalName == "StackPanel");
    }

    /// <summary>A MinWidth on the card holds in a narrower pane and cuts its values off.</summary>
    [Fact]
    public void DetailsCard_HasNoMinimumWidth() {
        var details = Assert.Single(View().Descendants(),
            e => (string?)e.Attribute("ItemsSource") == "{Binding SelectedResource.Details}");

        Assert.All(details.Ancestors().TakeWhile(e => e.Name.LocalName != "ScrollViewer"),
            e => Assert.Null(e.Attribute("MinWidth")));
    }

    private static XDocument View() =>
        XDocument.Load(Path.Combine(PaletteFile.SourceRoot(), "src/Tabs/Performance/PerformanceView.axaml"));
}
