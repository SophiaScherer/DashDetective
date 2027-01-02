using Avalonia;
using Avalonia.Controls;
using DashDetective.Shared.Layout;
using Xunit;

namespace DashDetective.Tests.Shared.Layout;

/// <summary>
/// Two children share a line with the second at the far end, or the second drops under the first. Either
/// way the panel asks only for what the children need. Sizes are given, so no font is measured.
/// </summary>
public class JustifiedWrapPanelTests {
    [Fact]
    public void Measure_ChildrenThatFit_AsksForTheirWidthNotTheWholeOffer() {
        var panel = Panel(100, 50);

        panel.Measure(new Size(300, double.PositiveInfinity));

        Assert.Equal(new Size(158, 20), panel.DesiredSize);
    }

    [Fact]
    public void Measure_HiddenChild_AddsNoGap() {
        var panel = Panel(100, 50);
        panel.Children[1].IsVisible = false;

        panel.Measure(new Size(300, double.PositiveInfinity));

        Assert.Equal(new Size(100, 20), panel.DesiredSize);
    }

    [Fact]
    public void Arrange_ChildrenThatFit_PutsTheSecondAtTheFarEnd() {
        var panel = Panel(100, 50);

        Layout(panel, 300);

        Assert.Equal(new Rect(250, 0, 50, 20), panel.Children[1].Bounds);
    }

    [Fact]
    public void Arrange_ChildrenThatDoNotFit_DropsTheSecondToItsOwnLine() {
        var panel = Panel(100, 250);

        Layout(panel, 300);

        Assert.Equal(new Rect(0, 24, 250, 20), panel.Children[1].Bounds);
    }

    private static JustifiedWrapPanel Panel(double first, double second) {
        var panel = new JustifiedWrapPanel { ItemSpacing = 8, LineSpacing = 4 };
        panel.Children.Add(new Border { Width = first, Height = 20 });
        panel.Children.Add(new Border { Width = second, Height = 20 });
        return panel;
    }

    private static void Layout(Control panel, double width) {
        panel.Measure(new Size(width, double.PositiveInfinity));
        panel.Arrange(new Rect(0, 0, width, panel.DesiredSize.Height));
    }
}
