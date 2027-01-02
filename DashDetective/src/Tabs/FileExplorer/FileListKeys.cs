using Avalonia.Input;
using System;

namespace DashDetective.Tabs.FileExplorer;

/// <summary>Where a movement key puts the file list's selection.</summary>
internal static class FileListKeys {
    /// <summary>The row to select, or null when the key is not a movement key or the list is empty.
    /// With nothing selected (<paramref name="current"/> below 0) Home and End still go to the ends, and the
    /// other keys select <paramref name="start"/>, the focused row or the first.</summary>
    public static int? Target(Key key, int current, int count, int page, int start = 0) {
        if (count <= 0 || key is not (Key.Up or Key.Down or Key.Home or Key.End or Key.PageUp or Key.PageDown))
            return null;

        if (key == Key.End)
            return count - 1;
        if (key == Key.Home)
            return 0;
        if (current < 0)
            return Math.Clamp(start, 0, count - 1);

        // A page keeps one row of the last screen in view.
        var step = key is Key.Up or Key.Down ? 1 : Math.Max(page - 1, 1);
        return Math.Clamp(current + (key is Key.Up or Key.PageUp ? -step : step), 0, count - 1);
    }
}
