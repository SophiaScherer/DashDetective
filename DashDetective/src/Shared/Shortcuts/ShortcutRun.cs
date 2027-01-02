namespace DashDetective.Shared.Shortcuts;

/// <summary>The one row Help and search show for several shortcuts while all of them are on their
/// defaults.</summary>
/// <param name="Keys">How the whole run reads, e.g. "↓ / ↑".</param>
/// <param name="Description">What the run does, in one short phrase.</param>
public sealed record ShortcutRun(string Keys, string Description);
