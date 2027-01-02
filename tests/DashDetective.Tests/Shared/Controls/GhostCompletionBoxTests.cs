using DashDetective.Tests.Services.Theming;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace DashDetective.Tests.Shared.Controls;

/// <summary>Pins that the completion suffix follows the ghost brush after a theme switch and that the field takes its
/// placeholder as its screen-reader name, by source read since the control needs a render backend.</summary>
public class GhostCompletionBoxTests {
    private static string Source() =>
        File.ReadAllText(Path.Combine(PaletteFile.SourceRoot(), "src/Shared/Controls/GhostCompletionBox.axaml.cs"));

    [Fact]
    public void SuffixRun_ReappliesTheGhostBrushWhenItChanges() {
        var source = Source();

        Assert.Contains("Ghost.GetObservable(TextBlock.ForegroundProperty)", source);
        Assert.Contains("run.Foreground = brush;", source);
    }

    [Fact]
    public void Markup_TextBox_TakesItsPlaceholderAsName() {
        var box = XDocument
            .Load(Path.Combine(PaletteFile.SourceRoot(), "src", "Shared", "Controls", "GhostCompletionBox.axaml"))
            .Descendants().Single(e => e.Name.LocalName == "TextBox");

        Assert.Equal("{Binding $self.PlaceholderText}", (string?)box.Attribute("AutomationProperties.Name"));
    }
}
