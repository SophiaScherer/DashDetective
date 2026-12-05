using DashDetective.Shared.Shortcuts;

namespace DashDetective.Shell;

/// <summary>Appends the keys bound to a shortcut to a tooltip, read live so a rebind shows without a restart.</summary>
internal static class KeyHint {
    /// <summary>"action (keys)", or just the action when nothing is bound to <paramref name="id"/>.</summary>
    public static string With(string action, ShortcutId id, ShortcutBindings bindings) {
        var keys = bindings.KeysFor(id);
        return keys.Length == 0 ? action : $"{action} ({keys})";
    }
}
