using Avalonia.Input;
using DashDetective.Shared.Shortcuts;
using DashDetective.Shell;
using Xunit;

namespace DashDetective.Tests.Shell;

/// <summary>
/// Covers <see cref="KeyHint"/>: a tooltip names the keys bound to its shortcut right now, so a rebind
/// shows without a restart, and reads as plain text when nothing is bound.
/// </summary>
public class KeyHintTests {
    [Theory]
    [InlineData(ShortcutId.ToggleLive, "Pause (Ctrl+P)")]
    [InlineData(ShortcutId.Export, "Pause (Ctrl+E)")]
    [InlineData(ShortcutId.ShowHelp, "Pause (F1 / Ctrl+/)")]
    [InlineData(ShortcutId.FocusSearch, "Pause (Ctrl+F)")]
    public void With_Defaults_NamesTheDefaultKeys(ShortcutId id, string expected) =>
        Assert.Equal(expected, KeyHint.With("Pause", id, new ShortcutBindings()));

    [Fact]
    public void With_AfterARebind_NamesTheNewKey() {
        var bindings = new ShortcutBindings();
        var gesture = new KeyGesture(Key.K, KeyModifiers.Control);
        bindings.TryRebind(ShortcutId.FocusSearch, gesture, out _);

        Assert.Equal($"Search ({GestureFormatter.Describe(gesture)})", KeyHint.With("Search", ShortcutId.FocusSearch, bindings));
    }
}
