using DashDetective.Shared;
using DashDetective.Shared.Shortcuts;

namespace DashDetective.Shell;

/// <summary>
/// What the toolbar's Refresh button says it will do on the current page.
///
/// Refresh stays enabled everywhere. Disabling it on the pages that ignore it would leave a dead
/// control in the toolbar, and gating it on live sampling would strip Hardware and File Explorer of
/// their only refresh — neither re-enumerates on its own, live or not. The wording carries the
/// difference instead, so the button never lies about what a click will do.
///
/// Pure and free of control types, like <c>GpuNoReadingNote</c>, so it is testable without a render
/// backend or a constructed shell.
/// </summary>
internal static class RefreshHint {
    /// <summary>The tooltip for <paramref name="page"/>, naming every key bound to Refresh.
    /// <paramref name="live"/> matters only to a page that samples on its own: while that is running,
    /// Refresh is redundant rather than inert.</summary>
    public static string For(object? page, bool live, ShortcutBindings bindings) => KeyHint.With(page switch {
        not IRefreshablePage => "Nothing to refresh on this page",
        ILiveSamplingPage when live => "Refresh now — this page is already updating live",
        _ => "Refresh",
    }, ShortcutId.Refresh, bindings);
}
