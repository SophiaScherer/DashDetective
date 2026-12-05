using DashDetective.Tests.Services.Theming;
using System;
using System.IO;
using Xunit;

namespace DashDetective.Tests.Shell;

/// <summary>
/// Pins how MainWindow wires its chrome: the custom title bar, and Back's place in the toolbar. Each of
/// these builds and runs either way; the symptom of losing one is a window that quietly keeps the system
/// title bar, draws Fluent's caption buttons, scales its title bar away from the buttons beside it, or
/// hides Back with the nav bar.
/// </summary>
public class MainWindowTests {
    private static readonly string Markup =
        File.ReadAllText(Path.Combine(PaletteFile.SourceRoot(), "src/Shell/MainWindow.axaml"));

    [Fact]
    public void Window_OptsIntoTheCustomTitleBar() =>
        Assert.Contains(@"controls:WindowChrome.Custom=""True""", Markup);

    /// <summary>The theme is set before the opt-in, so the decorations are never first built from
    /// Fluent's theme.</summary>
    [Fact]
    public void Window_SetsTheDecorationsThemeBeforeOptingIn() {
        var theme = Markup.IndexOf(@"WindowDecorationsTheme=""{StaticResource AppWindowDecorations}""",
                                   StringComparison.Ordinal);
        var optIn = Markup.IndexOf("controls:WindowChrome.Custom=", StringComparison.Ordinal);

        Assert.True(theme >= 0, "MainWindow no longer sets the AppWindowDecorations theme.");
        Assert.True(theme < optIn, "The decorations theme must be set before WindowChrome.Custom.");
    }

    /// <summary>The bar comes before the scale host rather than inside it: the caption buttons are drawn
    /// at the OS's scale, and a bar inside the host would stop lining up with them.</summary>
    [Fact]
    public void TitleBar_SitsOutsideAndAboveTheScaleHost() {
        var bar = Markup.IndexOf("<controls:TitleBar", StringComparison.Ordinal);
        var host = Markup.IndexOf("<controls:ScaleHost", StringComparison.Ordinal);
        var hostEnd = Markup.IndexOf("</controls:ScaleHost>", StringComparison.Ordinal);

        Assert.True(bar >= 0, "MainWindow no longer places a TitleBar.");
        Assert.True(bar < host, "The TitleBar must come before the ScaleHost, not inside it.");
        Assert.Equal(-1, Markup.IndexOf("<controls:TitleBar", host, hostEnd - host, StringComparison.Ordinal));
    }

    /// <summary>Back is window chrome rather than part of the nav bar, so it is on every page and
    /// collapsing or re-docking the bar cannot move or hide it.</summary>
    [Fact]
    public void BackButton_SitsInTheToolbarNotTheNavBar() {
        var navBar = File.ReadAllText(
            Path.Combine(PaletteFile.SourceRoot(), "src/Shell/Navigation/NavigationView.axaml"));

        Assert.Contains(@"Command=""{Binding GoBackCommand}""", Markup);
        Assert.DoesNotContain("GoBackCommand", navBar);
    }

    /// <summary>Both banners trim their message and carry it whole on a tooltip, so a long one never runs
    /// under the dismiss button on a narrow window or at a large text size.</summary>
    [Theory]
    [InlineData("AlertText")]
    [InlineData("NoticeText")]
    public void Banner_TrimsItsMessageAndKeepsItOnATooltip(string property) {
        var text = Markup.IndexOf($@"Text=""{{Binding {property}}}""", StringComparison.Ordinal);
        var end = Markup.IndexOf("/>", text, StringComparison.Ordinal);
        var element = Markup[Markup.LastIndexOf("<TextBlock", text, StringComparison.Ordinal)..end];

        Assert.Contains(@"TextTrimming=""CharacterEllipsis""", element);
        Assert.Contains($@"ToolTip.Tip=""{{Binding {property}}}""", element);
    }
}
