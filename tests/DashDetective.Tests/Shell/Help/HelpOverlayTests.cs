using Avalonia.Controls;
using Avalonia.Input;
using DashDetective.Shell.Help;
using DashDetective.Tests.Services.Theming;
using System;
using System.IO;
using Xunit;

namespace DashDetective.Tests.Shell.Help;

/// <summary>Covers <see cref="HelpOverlay.IsInsideCard"/> (which presses on the scrim close Help: a press on
/// the card, including an empty spot that reports the card itself, must leave it open) and
/// <see cref="HelpOverlay.RestoreMethod"/> (how focus is handed back on close). Constructing the controls
/// needs no render pass. Also pins the shortcut table's key column, which must fit its widest chip at any
/// text size.</summary>
public class HelpOverlayTests {
    /// <summary>A fixed key column clipped "Backspace / Alt+Up" into the description from about 120 % text. An
    /// Auto column in one shared-size group fits the widest chip and keeps every group aligned.</summary>
    [Fact]
    public void ShortcutTable_KeyColumnSizesToItsWidestChipAcrossGroups() {
        var markup = File.ReadAllText(Path.Combine(PaletteFile.SourceRoot(), "src/Shell/Help/HelpOverlay.axaml"));

        Assert.DoesNotContain(@"ColumnDefinitions=""150,*""", markup);
        Assert.Contains(@"<ColumnDefinition Width=""Auto"" SharedSizeGroup=""HelpKeys""/>", markup);
        var scope = markup.IndexOf(@"Grid.IsSharedSizeScope=""True""", StringComparison.Ordinal);
        var group = markup.IndexOf(@"SharedSizeGroup=""HelpKeys""", StringComparison.Ordinal);
        Assert.InRange(scope, 0, group);
    }

    [Fact]
    public void IsInsideCard_TheCardItself_IsInside() {
        var (_, card, _) = Build();
        Assert.True(HelpOverlay.IsInsideCard(card, card));
    }

    [Fact]
    public void IsInsideCard_ContentInTheCard_IsInside() {
        var (_, card, content) = Build();
        Assert.True(HelpOverlay.IsInsideCard(card, content));
    }

    [Fact]
    public void IsInsideCard_TheScrim_IsOutside() {
        var (scrim, card, _) = Build();
        Assert.False(HelpOverlay.IsInsideCard(card, scrim));
    }

    [Fact]
    public void IsInsideCard_UnrelatedControl_IsOutside() {
        var (_, card, _) = Build();
        Assert.False(HelpOverlay.IsInsideCard(card, new Button()));
    }

    [Fact]
    public void IsInsideCard_NoVisualSource_IsOutside() {
        var (_, card, _) = Build();
        Assert.False(HelpOverlay.IsInsideCard(card, null));
        Assert.False(HelpOverlay.IsInsideCard(card, new object()));
    }

    /// <summary>The overlay's shape: a scrim holding the card, with content nested a level down.</summary>
    private static (Border Scrim, Border Card, TextBlock Content) Build() {
        var content = new TextBlock();
        var card = new Border { Child = new StackPanel { Children = { content } } };
        var scrim = new Border { Child = card };
        return (scrim, card, content);
    }

    [Fact]
    public void RestoreMethod_RingedButton_KeepsItsRing() =>
        Assert.Equal(NavigationMethod.Tab, HelpOverlay.RestoreMethod(new Button(), ring: true));

    [Fact]
    public void RestoreMethod_NoRing_StaysUnringed() =>
        Assert.Equal(NavigationMethod.Pointer, HelpOverlay.RestoreMethod(new Button(), ring: false));

    /// <summary>The bug this pins: a text box focused the keyboard way selects all its text, so pressing F1
    /// mid-typing and closing Help left the next key to wipe the half-typed filter.</summary>
    [Fact]
    public void RestoreMethod_RingedTextBox_IsNotSelectedAll() =>
        Assert.Equal(NavigationMethod.Pointer, HelpOverlay.RestoreMethod(new TextBox(), ring: true));
}
