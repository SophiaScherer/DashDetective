using DashDetective.Shared.Controls;
using DashDetective.Tests.Services.Theming;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace DashDetective.Tests.Shared.Controls;

/// <summary>Pins what a sortable column header announces: its label, and the direction in words while it
/// is the active sort.</summary>
public class SortableColumnHeaderTests {
    [Theory]
    [InlineData("", "NAME")]
    [InlineData("↑", "NAME, sorted ascending")]
    [InlineData("↓", "NAME, sorted descending")]
    public void AccessibleName_SaysTheSortInWords(string arrow, string expected) =>
        Assert.Equal(expected, SortableColumnHeader.AccessibleName("NAME", arrow));

    [Fact]
    public void Markup_Button_BindsItsName() {
        var button = XDocument
            .Load(Path.Combine(PaletteFile.SourceRoot(), "src", "Shared", "Controls", "SortableColumnHeader.axaml"))
            .Descendants().Single(e => e.Name.LocalName == "Button");
        var name = button.Elements().Single(e => e.Name.LocalName == "AutomationProperties.Name");

        Assert.Equal(["#Root.Text", "#Root.Column.Arrow"],
                     name.Descendants().Where(e => e.Name.LocalName == "Binding")
                         .Select(e => (string?)e.Attribute("Path")));
    }
}
