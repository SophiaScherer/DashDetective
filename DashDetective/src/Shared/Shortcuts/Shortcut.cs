using Avalonia.Input;
using System.Collections.Generic;

namespace DashDetective.Shared.Shortcuts;

/// <summary>One entry in the <see cref="ShortcutCatalog"/>: the gestures bound to an action, plus the
/// copy the Help modal shows for it.</summary>
/// <param name="Id">The action the gestures trigger.</param>
/// <param name="Gestures">Every gesture bound to the action (e.g. F5 and Ctrl+R both refresh).</param>
/// <param name="Keys">How the binding reads in Help and Settings, e.g. "F5 / Ctrl+R".</param>
/// <param name="Description">What the action does, in one short phrase.</param>
/// <param name="Scope">Global, or the tab that owns the shortcut.</param>
/// <param name="AllowInTextInput">Whether the shortcut still fires while a text box has focus. False
/// for bare keys, which must reach the text box instead of triggering an app action.</param>
/// <param name="Run">The run Help condenses this entry into, e.g. the nine tab jumps. Null for a lone entry,
/// and for every member of a run once any of them is rebound.</param>
/// <param name="CatchesFallThrough">Global entries only: whether a press the current tab bound but declined
/// is offered to this action next, rather than ending there. Opt-in, so a rebind onto a tab's gesture
/// stays shadowed by that tab as it always has; only Back sets it.</param>
public sealed record Shortcut(
    ShortcutId Id,
    IReadOnlyList<KeyGesture> Gestures,
    string Keys,
    string Description,
    ShortcutScope Scope,
    bool AllowInTextInput = true,
    ShortcutRun? Run = null,
    bool CatchesFallThrough = false);
