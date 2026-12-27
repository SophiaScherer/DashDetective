using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using DashDetective.Shared;
using Xunit;

namespace DashDetective.Tests.Shared;

/// <summary>Pins that <see cref="ThemeResources"/> finds a resource an ancestor holds, the way the app's
/// dictionaries reach every control, and asks with the element's theme variant. Reading only the element's
/// own dictionary made every lookup return its fallback, so chart axis labels ignored the text size.</summary>
public class ThemeResourcesTests {
    private static (Border Parent, Border Child) Tree() {
        var child = new Border();
        var parent = new Border { Child = child };
        return (parent, child);
    }

    [Fact]
    public void TextSize_KeyOnAnAncestor_ReturnsTheAncestorsValue() {
        var (parent, child) = Tree();
        parent.Resources["TextSizeMicro"] = 22.0;

        Assert.Equal(22.0, child.TextSize("TextSizeMicro", 10));
    }

    [Fact]
    public void TextSize_MissingKey_ReturnsTheFallback() {
        var (_, child) = Tree();

        Assert.Equal(10, child.TextSize("TextSizeMicro", 10));
    }

    [Fact]
    public void Radius_KeyOnAnAncestor_ReturnsItsTopLeft() {
        var (parent, child) = Tree();
        parent.Resources["RadiusPanel"] = new CornerRadius(9);

        Assert.Equal(9, child.Radius("RadiusPanel", 4));
    }

    [Fact]
    public void Shadow_KeyOnAnAncestor_ReturnsTheShadow() {
        var (parent, child) = Tree();
        var shadow = BoxShadows.Parse("0 4 12 0 #40000000");
        parent.Resources["ShadowDrag"] = shadow;

        Assert.Equal(shadow, child.Shadow("ShadowDrag"));
    }

    /// <summary>The palette lives in theme dictionaries, so a lookup has to carry the variant the element
    /// renders in.</summary>
    [Fact]
    public void Brush_KeyInAnAncestorsThemeDictionary_ReturnsTheVariantsBrush() {
        var child = new Border();
        var scope = new ThemeVariantScope { RequestedThemeVariant = ThemeVariant.Light, Child = child };
        var light = new SolidColorBrush(Colors.Red);
        scope.Resources.ThemeDictionaries[ThemeVariant.Light] = new ResourceDictionary { ["TextStrong"] = light };

        Assert.Same(light, child.Brush("TextStrong", Colors.White));
    }

    [Fact]
    public void Brush_MissingKey_ReturnsTheFallbackColor() {
        var (_, child) = Tree();

        var brush = Assert.IsAssignableFrom<ISolidColorBrush>(child.Brush("TextStrong", Colors.White));
        Assert.Equal(Colors.White, brush.Color);
    }
}
