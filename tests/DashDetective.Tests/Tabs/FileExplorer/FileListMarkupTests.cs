using DashDetective.Tests.Services.Theming;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace DashDetective.Tests.Tabs.FileExplorer;

/// <summary>Pins the file list's markup settings that no render-free test can observe being lost.</summary>
public class FileListMarkupTests {
    private static readonly XElement View = XDocument.Load(Path.Combine(
        PaletteFile.SourceRoot(), "src/Tabs/FileExplorer/FileExplorerView.axaml")).Root!;

    private static XElement List => View.Descendants().Single(e => e.Name.LocalName == "ListBox");

    [Theory]
    [InlineData("SelectionMode", "Single")]
    [InlineData("AutoScrollToSelectedItem", "False")]
    [InlineData("ScrollViewer.HorizontalScrollBarVisibility", "Disabled")]
    [InlineData("IsTabStop", "False")]
    [InlineData("SelectedItem", "{Binding SelectedEntry, Mode=TwoWay}")]
    public void FileList_CarriesTheSetting(string attribute, string value) =>
        Assert.Equal(value, (string?)List.Attribute(attribute));

    [Fact]
    public void FileList_IsVirtualized() =>
        Assert.Contains(List.Descendants(), e => e.Name.LocalName == "VirtualizingStackPanel");

    /// <summary>A local value would outrank the hover and selection styles, so the rows never tinted.</summary>
    [Fact]
    public void FileRow_LeavesItsBackgroundToStyles() {
        var row = View.Descendants().Single(
            e => e.Name.LocalName == "Border" && (string?)e.Attribute("Classes") == "fileRow");

        Assert.Null(row.Attribute("Background"));
    }
}
