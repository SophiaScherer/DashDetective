using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using System;

namespace DashDetective.Tabs.Toolkit;

/// <summary>
/// One command row: what it is (command text, description, category, kind), what running it does
/// (<see cref="Action"/>), plus the presentation its kind implies. Immutable — nothing about a command
/// changes at runtime, and the search-reveal flash is owned by the view (see
/// <c>ToolkitView.OnRevealRequested</c>), as it is on the Settings page.
///
/// The visual getters resolve through <see cref="ToolkitIcons"/> **on read**, so an entry can be
/// built and filtered in a headless test without loading any geometry.
/// </summary>
public sealed partial class ToolkitEntry : ObservableObject {
    public ToolkitEntry(
        string command, string description, ToolkitCategory category, ToolkitEntryKind kind,
        ToolkitAction action, ToolkitParameter? parameter = null, ToolkitCommand? source = null) {
        Command = command;
        Description = description;
        Category = category;
        Kind = kind;
        Action = action;
        Parameter = parameter;
        Source = source;
    }

    /// <summary>The command itself — the row's primary label, and its identity for search reveal.</summary>
    public string Command { get; }

    /// <summary>One line on what the command does.</summary>
    public string Description { get; }

    public ToolkitCategory Category { get; }
    public ToolkitEntryKind Kind { get; }

    /// <summary>What running this row does. Authored in a platform's <see cref="IToolkitCatalog"/> and
    /// carried out by <see cref="ToolkitRunner"/> — the row itself never touches a process.</summary>
    public ToolkitAction Action { get; }

    /// <summary>The row's editable slot, or null for the rows that take no input (nearly all of them).
    /// The text box binds to it, so it is mutable where the rest of the entry is not.</summary>
    public ToolkitParameter? Parameter { get; }

    /// <summary>What the user typed to author this row, or null for a catalog row. Carried rather than
    /// reconstructed so the edit form can be re-filled with their own words — see
    /// <see cref="ToolkitCommandFactory"/>.</summary>
    public ToolkitCommand? Source { get; }

    /// <summary>Whether the user authored this row. Drives its edit and delete affordances, and the
    /// filter's placement rule.</summary>
    public bool IsCustom => Source is not null;

    /// <summary>The category a custom row asked to *also* appear under, or null. A catalog row has none
    /// — its one <see cref="Category"/> is the whole story.</summary>
    public ToolkitCategory? SecondaryCategory => Source?.Category;

    /// <summary>Whether the user has pinned this command to the top of the list. Observable so the star
    /// redraws on the row that was clicked, without the whole list having to be rebuilt to show it.
    /// Persisted by command text — see <see cref="ToolkitPins"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PinName), nameof(PinTooltip))]
    private bool _isPinned;

    /// <summary>The pin button's screen-reader name: the action it would take now, naming the command.</summary>
    public string PinName => (IsPinned ? "Unpin " : "Pin ") + Command + (IsPinned ? " from the top of the list" : " to the top of the list");

    /// <summary>The pin button's tooltip, which flips with <see cref="IsPinned"/>.</summary>
    public string PinTooltip => IsPinned ? "Unpin from the top of the list" : "Pin to the top of the list";

    /// <summary>Whether running this raises a UAC prompt, so the row can warn before it is clicked
    /// rather than surprising the user with a consent dialog.</summary>
    public bool RequiresElevation => Action.RequiresElevation;

    /// <summary>Whether this row opens a location rather than running something — the rows that get the
    /// external file-manager icon beside the in-app default.</summary>
    public bool IsPathEntry => Action.Kind == ToolkitActionKind.OpenPath;

    /// <summary>Whether the app's own File Explorer could open this row. False for a <c>shell:</c>
    /// location, which resolves through the shell namespace and has no path to navigate to — those rows
    /// open in the shell by default.</summary>
    public bool CanOpenInApp => IsPathEntry && ToolkitPaths.IsFileSystemPath(Action.Target);

    /// <summary>The row's target with environment variables expanded: what the in-app File Explorer is
    /// asked to reveal. Resolved on read, so it follows the session like the runner's does.</summary>
    public string ResolvedPath => ToolkitPaths.Resolve(Action.Target);

    /// <summary>What activating the row does, said before it is done. Leads the row's tooltip, so the
    /// default is discoverable without trying it.</summary>
    public string DefaultActionText => DefaultActionFor(Action.Kind, CanOpenInApp, OperatingSystem.IsWindows());

    /// <summary>How a row is activated, said where the action is: a click only selects.</summary>
    public const string ActivationGesture = "Double-click or press Enter";

    /// <summary>The row body's tooltip: how to activate it and what that does, then what the command is
    /// for.</summary>
    public string ActivationTip => ActivationGesture + ": " + DefaultActionText + "\n" + Description;

    /// <summary>The row body's screen-reader name. Leads with the command, which the tooltip does not
    /// carry, so each row announces which command it would act on.</summary>
    public string AccessibleName => Command + ": " + DefaultActionText;

    /// <summary>Whether activating the row starts a program, which earns it an explicit play button. A
    /// folder or a link only navigates, so a double click or Enter is enough there.</summary>
    public bool HasRunButton => Action.Kind is ToolkitActionKind.Launch or ToolkitActionKind.Capture
                                    or ToolkitActionKind.Elevated;

    /// <summary>The play button's screen-reader name: the action first, since that is what it does.</summary>
    public string RunButtonName => DefaultActionText + ": " + Command;

    /// <summary>Whether this is the page's selected row. Owned by <see cref="ToolkitViewModel.SelectedEntry"/>;
    /// observable so the highlight follows without rebuilding the list.</summary>
    [ObservableProperty] private bool _isSelected;

    /// <summary>Test seam: the wording per action kind, with the platform passed in so the file-manager
    /// name is checkable from either host.</summary>
    internal static string DefaultActionFor(ToolkitActionKind kind, bool canOpenInApp, bool windows) => kind switch {
        ToolkitActionKind.OpenPath when canOpenInApp => "Open in DashDetective's File Explorer",
        ToolkitActionKind.OpenPath => windows ? "Open in Windows Explorer" : "Open in your file manager",
        ToolkitActionKind.OpenUrl => "Open in your browser",
        ToolkitActionKind.Launch => "Launch in its own window",
        ToolkitActionKind.Capture => "Run — output goes to the Execution Log",
        ToolkitActionKind.Elevated => "Run as administrator",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public string BadgeLabel => ToolkitCatalog.LabelFor(Kind);
    public Geometry Icon => ToolkitIcons.GlyphFor(Kind);
    public IBrush BadgeForeground => ToolkitIcons.ForegroundFor(Kind);

    /// <summary>The kind label's colour. Split from <see cref="BadgeForeground"/> because one is a glyph
    /// and the other a word, and they answer to different contrast bars.</summary>
    public IBrush BadgeLabelForeground => ToolkitIcons.LabelForegroundFor(Kind);
    public IBrush BadgeBackground => ToolkitIcons.BackgroundFor(Kind);
}
