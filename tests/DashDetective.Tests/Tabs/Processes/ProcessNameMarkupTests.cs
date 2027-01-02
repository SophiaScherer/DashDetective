using DashDetective.Tests.Services.Theming;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace DashDetective.Tests.Tabs.Processes;

/// <summary>Pins that the process table's controls bind a screen-reader name.</summary>
public class ProcessNameMarkupTests {
    private static string? Name(XElement element) => (string?)element.Attribute("AutomationProperties.Name");

    private static List<XElement> Buttons(string click) =>
        XDocument.Load(Path.Combine(PaletteFile.SourceRoot(), "src", "Tabs", "Processes", "ProcessesView.axaml"))
            .Descendants()
            .Where(e => e.Name.LocalName == "Button" && (string?)e.Attribute("Click") == click)
            .ToList();

    [Theory]
    [InlineData("OnRowCheckClick", "{Binding SelectName}")]
    [InlineData("OnChevronClick", "{Binding ExpandName}")]
    public void Markup_RowButtons_BindTheirName(string click, string binding) =>
        Assert.Equal(binding, Name(Assert.Single(Buttons(click))));

    [Fact]
    public void Markup_GroupButtons_BindEachGroupsName() {
        Assert.Equal(["{Binding AppsFoldName}", "{Binding BackgroundFoldName}", "{Binding WindowsFoldName}"],
                     Buttons("OnGroupToggleClick").Select(Name));
        Assert.Equal(["{Binding AppsSelectTip}", "{Binding BackgroundSelectTip}", "{Binding WindowsSelectTip}"],
                     Buttons("OnGroupCheckClick").Select(e => (string?)e.Attribute("ToolTip.Tip")));
    }
}
