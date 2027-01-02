using Avalonia;
using Avalonia.Controls;
using DashDetective.Shared.Layout;
using DashDetective.Tests.Services.Theming;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace DashDetective.Tests.Shared.Styles;

/// <summary>
/// A widget header wraps, then trims, what does not fit: the lead and the content drop to their own lines
/// rather than being squeezed to nothing by a long title.
/// </summary>
public class WidgetHeaderTests {
    [Fact]
    public void Header_WrapsTheContentUnderTheTitleAndLead() {
        var row = Row();
        var children = row.Elements().ToList();

        Assert.Equal("JustifiedWrapPanel", row.Name.LocalName);
        Assert.Equal(2, children.Count);
        Assert.Equal("{TemplateBinding HeaderContent}", (string?)children[1].Attribute("Content"));
    }

    /// <summary>Lays out the template's own panels with fixed-size stand-ins: a title that leaves no room
    /// beside it sends the lead to the next line, inside the row.</summary>
    [Fact]
    public void Header_LongTitle_DropsTheLeadToItsOwnLine() {
        var lead = new Border { Width = 80, Height = 20 };
        var row = (Control)Build(Row(), lead);

        row.Measure(new Size(300, double.PositiveInfinity));
        row.Arrange(new Rect(0, 0, 300, row.DesiredSize.Height));

        Assert.True(lead.Bounds.Top >= 20);
        Assert.True(lead.Bounds.Right <= 300);
    }

    /// <summary>A bare TextBlock in either slot is cut at the edge once it is wider than a whole line.</summary>
    [Fact]
    public void HeaderSlots_BoundText_Trims() {
        var views = Directory.GetFiles(Path.Combine(PaletteFile.SourceRoot(), "src"), "*View.axaml",
                                       SearchOption.AllDirectories);
        var text = views
            .SelectMany(view => XDocument.Load(view).Descendants())
            .Where(e => e.Name.LocalName is "WidgetPanel.HeaderLead" or "WidgetPanel.HeaderContent")
            .SelectMany(slot => slot.Descendants())
            .Where(e => e.Name.LocalName == "TextBlock"
                        && ((string?)e.Attribute("Text"))?.StartsWith("{Binding") == true)
            .ToList();

        Assert.NotEmpty(text);
        Assert.All(text, e => Assert.Equal("CharacterEllipsis", (string?)e.Attribute("TextTrimming")));
    }

    private static Control Build(XElement element, Control lead) {
        Panel? panel = element.Name.LocalName switch {
            "JustifiedWrapPanel" => new JustifiedWrapPanel(),
            "WrapPanel" => new WrapPanel(),
            "DockPanel" => new DockPanel(),
            _ => null
        };
        if (panel is null) {
            if ((string?)element.Attribute("Content") == "{TemplateBinding HeaderLead}")
                return lead;
            var isTitle = (string?)element.Attribute("Text") == "{TemplateBinding Title}";
            return new Border { Width = isTitle ? 260 : 20, Height = 20 };
        }

        foreach (var child in element.Elements()) {
            var control = Build(child, lead);
            if ((string?)child.Attribute("DockPanel.Dock") == "Left")
                DockPanel.SetDock(control, Dock.Left);
            panel.Children.Add(control);
        }
        return panel;
    }

    [Theory]
    [InlineData("Title")]
    [InlineData("Subtitle")]
    public void HeaderText_TrimsWithATooltip(string property) {
        var binding = $"{{TemplateBinding {property}}}";

        var text = Assert.Single(Template().Descendants(),
            e => e.Name.LocalName == "TextBlock" && (string?)e.Attribute("Text") == binding);

        Assert.Equal("CharacterEllipsis", (string?)text.Attribute("TextTrimming"));
        Assert.Equal(binding, (string?)text.Attribute("ToolTip.Tip"));
    }

    private static XElement Row() =>
        Assert.Single(Template().Descendants(), e => (string?)e.Attributes()
            .FirstOrDefault(a => a.Name.LocalName == "Name") == "PART_Header").Elements().First();

    private static XDocument Template() =>
        XDocument.Load(Path.Combine(PaletteFile.SourceRoot(), "src/Shared/Styles/Widgets.axaml"));
}
