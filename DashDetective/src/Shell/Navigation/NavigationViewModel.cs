using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DashDetective.Services.Diagnostics;
using DashDetective.Services.Identity;
using DashDetective.Services.Threading;
using DashDetective.Shared;
using DashDetective.Shared.Shortcuts;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;

namespace DashDetective.Shell.Navigation;

/// <summary>
/// Backs the shell's navigation bar: owns the nav items and the single-selection state, and raises
/// <see cref="SelectionChanged"/> so the shell can host the selected page. Kept separate from
/// <c>MainWindowViewModel</c> so the bar's layout state (dock edge, collapse) lives as one cohesive
/// unit. Orientation and collapse drive the bar's layout entirely through computed properties, so no
/// value converters are needed. Both persist via <c>SettingsStore</c>, which observes them through
/// <c>MainWindowViewModel</c>; the purely visual flags (<see cref="IsDragging"/>) do not.
/// </summary>
public partial class NavigationViewModel : ViewModelBase {
    [ObservableProperty] private NavItem _selectedNav = null!;

    /// <summary>The user's collapse preference. Persisted. Layout reads <see cref="IsRailCollapsed"/>
    /// instead, so a narrow window can force the rail in without overwriting this.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRailCollapsed), nameof(RailWidth), nameof(ShowLabels),
        nameof(ShowBrandText), nameof(ShowFullFooter),
        nameof(ChevronPointing), nameof(ChevronIcon),
        nameof(ControlsDock), nameof(FooterAvatarDock))]
    private bool _isCollapsed;

    /// <summary>Collapsed because the window is too narrow to spare 236px for an expanded rail. Not
    /// persisted, and deliberately separate from <see cref="IsCollapsed"/> so widening the window
    /// restores whatever the user actually chose.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRailCollapsed), nameof(RailWidth), nameof(ShowLabels),
        nameof(ShowBrandText), nameof(ShowFullFooter),
        nameof(ChevronPointing), nameof(ChevronIcon),
        nameof(ControlsDock), nameof(FooterAvatarDock))]
    private bool _isAutoCollapsed;

    /// <summary>Whether the rail actually renders collapsed — the user's choice or the window forcing
    /// it. Everything that lays the bar out reads this rather than either flag alone.</summary>
    public bool IsRailCollapsed => IsCollapsed || IsAutoCollapsed;

    /// <summary>An expanded vertical rail's width at 100% text, and a collapsed one's.</summary>
    internal const double ExpandedRailWidth = 236;
    internal const double CollapsedRailWidth = 64;

    /// <summary>The narrowest the page may get beside an expanded rail before the rail folds to icons.
    /// With the rail, that puts the fold at 1008px, the width Fluent's NavigationView leaves its
    /// expanded mode at.</summary>
    internal const double MinPageWidth = 772;

    /// <summary>The fold point at 100% interface and text size. <see cref="AutoCollapseThreshold"/> is
    /// the one in force.</summary>
    internal const double AutoCollapseWidth = ExpandedRailWidth + MinPageWidth;

    /// <summary>The window width below which the bar folds to icons, in the window's own pixels — the
    /// one place the breakpoint is decided. A vertical rail folds when the page beside it would drop
    /// under <see cref="MinPageWidth"/>, counting the rail at its text-scaled width and the interface
    /// size, since the rail is drawn inside the scale host and the width is reported from outside it. A
    /// horizontal bar folds at the window width where its labeled items stop fitting, once it has been
    /// laid out expanded to measure them.</summary>
    internal double AutoCollapseThreshold =>
        IsHorizontal && _labeledShellWidth > 0
            ? _labeledShellWidth
            : _uiScale * (VerticalRailWidth(collapsed: false) + MinPageWidth);

    // The window width at which a horizontal bar's labels exactly fit, in the window's own pixels. 0 until
    // it has been laid out expanded, and again after a text-size or interface-size change.
    private double _labeledShellWidth;

    // Tracks the last side of the threshold so auto-collapse fires on a crossing rather than on every
    // resize — that way an explicit toggle sticks until the window crosses back.
    private bool _belowAutoCollapseWidth;

    // The last reported width, so a scale change can re-test the threshold without a resize.
    private double _shellWidth;

    // The text scale the bar is sized against. 1 until the accessibility state is applied.
    private double _textScale = 1;

    // The interface scale, on the same terms.
    private double _uiScale = 1;

    /// <summary>Reports the shell's width so the rail can fold itself away on a narrow window.</summary>
    public void SetShellWidth(double width) {
        if (!double.IsFinite(width) || width <= 0)
            return;

        _shellWidth = width;
        UpdateAutoCollapse();
    }

    /// <summary>The interface size the threshold is measured against. The width is reported in the
    /// window's own pixels, but the rail is drawn inside the scale host, so it takes that many more of
    /// them: at 200% an expanded rail costs twice what the threshold was chosen against.</summary>
    public void SetUiScale(double factor) {
        if (!double.IsFinite(factor) || factor <= 0 || factor == _uiScale)
            return;

        _uiScale = factor;
        _labeledShellWidth = 0;
        UpdateAutoCollapse();
    }

    /// <summary>Records how far an expanded horizontal bar's labeled items overrun (or undershoot) the
    /// strip they sit in, and from that the window width at which they exactly fit: the current width plus
    /// the overrun, scaled out of the scale host. Measured against the window's own width rather than the
    /// bar's, which the window's frame keeps a few pixels narrower, so the fold lands where the strip's
    /// scroll bar would appear. <paramref name="content"/> is the strip's desired width, not the scroller's
    /// extent, which is stretched to at least the viewport. Ignored while the labels are hidden or the bar
    /// is vertical, since neither lays the labels out along the window's width.</summary>
    internal void ReportLabelOverflow(double viewport, double content) {
        if (!IsHorizontal || IsRailCollapsed || _shellWidth <= 0)
            return;

        var needed = _shellWidth + (content - viewport) * _uiScale;
        if (!double.IsFinite(needed) || needed <= 0 || needed == _labeledShellWidth)
            return;

        _labeledShellWidth = needed;
        UpdateAutoCollapse();
    }

    private void UpdateAutoCollapse() {
        if (_shellWidth <= 0)
            return;

        var below = _shellWidth < AutoCollapseThreshold;
        if (below == _belowAutoCollapseWidth)
            return;

        _belowAutoCollapseWidth = below;
        IsAutoCollapsed = below;
    }

    /// <summary>Which window edge the bar docks to. Persisted.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHorizontal), nameof(Dock), nameof(BrandDock), nameof(FooterDock),
        nameof(ItemsOrientation), nameof(ItemsVAlign), nameof(RailWidth),
        nameof(HairlineThickness), nameof(ScrollV), nameof(ScrollH), nameof(ShowBrandText),
        nameof(ShowFullFooter), nameof(ChevronIcon),
        nameof(ControlsDock), nameof(FooterAvatarDock),
        nameof(ChevronPointing), nameof(ChevronWidth), nameof(ChevronHeight),
        nameof(ChevronHAlign), nameof(ChevronVAlign),
        nameof(ChevronCornerRadius), nameof(SectionsPlacement))]
    private NavOrientation _orientation = NavOrientation.Left;

    /// <summary>The navigation entries shown on the bar, in display order.</summary>
    public ObservableCollection<NavItem> NavItems { get; } = new();

    /// <summary>The four dock-position choices, shared by the on-bar flyout and the Settings control.</summary>
    public ObservableCollection<NavPositionOption> Positions { get; }

    /// <summary>Raised whenever the selected item changes (including the initial selection), so the
    /// shell can route the item's page into the content host.</summary>
    public event Action<NavItem>? SelectionChanged;

    /// <summary>Raised each time a dock position is chosen from the on-bar picker (even when it is the
    /// already-selected edge), so the view can dismiss the picker flyout. UI-only; carries no state.</summary>
    public event Action? PositionPicked;

    /// <summary>Raised when the on-bar Help button is pressed, so the shell can open the Help modal
    /// (the modal covers the whole window, so the shell owns it). UI-only; carries no state.</summary>
    public event Action? HelpRequested;

    /// <summary>The Help button's tooltip; the shell sets it from the live bindings.</summary>
    [ObservableProperty] private string _helpToolTip = "Help";

    /// <summary>Whether a drag-to-dock gesture is in progress, which dims the bar in place so it reads
    /// as being moved. UI-only and never persisted — the view sets it around the gesture.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowChevron))]
    private bool _isDragging;

    public NavigationViewModel()
        : this(new DispatcherTimerAdapter(), new DispatcherTimerAdapter(),
               IUserPictureProvider.ForCurrentPlatform()) { }

    /// <summary>Test seam: takes the puck's hide timer, the re-dock fade timer and the account-picture
    /// reader explicitly. A real <c>DispatcherTimer</c> only fires while an Avalonia dispatcher is
    /// pumping, so headless tests inject fakes and tick them by hand.</summary>
    internal NavigationViewModel(IUiTimer chevronHide, IUiTimer relocate, IUserPictureProvider picture) {
        Positions = new ObservableCollection<NavPositionOption> {
            new("Left", NavOrientation.Left, SelectPosition),
            new("Top", NavOrientation.Top, SelectPosition),
            new("Right", NavOrientation.Right, SelectPosition),
            new("Bottom", NavOrientation.Bottom, SelectPosition),
        };
        SyncPositions();

        _chevronHide = chevronHide;
        _chevronHide.Interval = ChevronHideDelay;
        _chevronHide.Tick += OnChevronHideElapsed;

        _relocate = relocate;
        _relocate.Interval = RelocateFade;
        _relocate.Tick += OnRelocateElapsed;

        var user = CurrentUserProvider.Load();
        UserName = user.DisplayName;
        UserInitials = user.Initials;
        UserRole = user.Role;
        UserPicture = Decode(picture.Read());
    }

    /// <summary>Decodes the account picture's bytes for the footer avatar. Soft-failing like the reader
    /// that produced them: a file that is not really an image, or a host with no imaging backend (the
    /// headless test runs), yields no picture and the initials badge stays.</summary>
    private static Bitmap? Decode(byte[]? bytes) {
        if (bytes is null)
            return null;

        try {
            using var stream = new MemoryStream(bytes);
            return new Bitmap(stream);
        } catch (Exception e) {
            Log.Warn("Could not decode the account picture", e);
            return null;
        }
    }

    // ----- Footer identity (the interactive Windows user; read once at construction) -----

    /// <summary>The logged-in user's login name shown in the footer card.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UserTooltip))]
    private string _userName = "";

    /// <summary>Up to two letters shown in the footer avatar badge, when there is no account picture.</summary>
    [ObservableProperty] private string _userInitials = "";

    /// <summary>The operating system's account picture for this user, or <c>null</c> when there is none
    /// (no picture set, a denied read, or a platform with no such store).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUserPicture))]
    private Bitmap? _userPicture;

    /// <summary>Whether to show the account picture instead of the initials badge.</summary>
    public bool HasUserPicture => UserPicture is not null;

    /// <summary>The account's privilege level ("Administrator" / "Standard User").</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UserTooltip))]
    private string _userRole = "";

    /// <summary>Name and role combined for the compact-avatar tooltip, e.g. "sophiasch — Administrator".</summary>
    public string UserTooltip => $"{UserName} — {UserRole}";

    // ----- Computed layout (no converters; consumed by NavigationView bindings/styles) -----

    /// <summary>Whether the bar runs horizontally (docked to the top or bottom edge).</summary>
    public bool IsHorizontal => Orientation is NavOrientation.Top or NavOrientation.Bottom;

    /// <summary>Which edge of the window the bar docks to.</summary>
    public Dock Dock => Orientation switch {
        NavOrientation.Left => Dock.Left,
        NavOrientation.Right => Dock.Right,
        NavOrientation.Top => Dock.Top,
        _ => Dock.Bottom,
    };

    /// <summary>The edge the brand/toggle dock to inside the bar (start of the running axis).</summary>
    public Dock BrandDock => IsHorizontal ? Dock.Left : Dock.Top;

    /// <summary>The edge the footer docks to inside the bar (end of the running axis).</summary>
    public Dock FooterDock => IsHorizontal ? Dock.Right : Dock.Bottom;

    /// <summary>The axis the nav items flow along: horizontal for a top/bottom bar, else vertical.</summary>
    public Orientation ItemsOrientation =>
        IsHorizontal ? Avalonia.Layout.Orientation.Horizontal : Avalonia.Layout.Orientation.Vertical;

    /// <summary>How the item list sits on the cross axis: centred in a short horizontal bar, top-
    /// aligned (just under the brand) in a tall vertical rail.</summary>
    public VerticalAlignment ItemsVAlign => IsHorizontal ? VerticalAlignment.Center : VerticalAlignment.Top;

    /// <summary>How thick the bar is when docked on the given axis, at the current collapsed state.
    /// Takes the axis as an argument rather than reading <see cref="IsHorizontal"/> so the drag preview
    /// can size a drop band for an edge the bar is not on yet.</summary>
    public double RailThickness(bool horizontal) =>
        horizontal ? HorizontalBarHeight : VerticalRailWidth(IsRailCollapsed);

    /// <summary>The footer avatar's diameter at 100% text.</summary>
    internal const double BaseAvatarSize = 32;

    /// <summary>The footer avatar's diameter. Grows with text above 100%, as the rail does, or wide
    /// initials at 150% were cropped by the circle.</summary>
    public double AvatarSize => Math.Max(1, _textScale) * BaseAvatarSize;

    /// <summary>Half of <see cref="AvatarSize"/>, so the avatar stays a circle as it grows.</summary>
    public CornerRadius AvatarCornerRadius => new(AvatarSize / 2);

    // Grows with text above 100% only: the icons do not shrink with smaller text.
    private double VerticalRailWidth(bool collapsed) =>
        Math.Max(1, _textScale) * (collapsed ? CollapsedRailWidth : ExpandedRailWidth);

    /// <summary>A horizontal bar's height before it has been laid out at the current text size and
    /// collapse state: the 36px item rows plus their 4px list margin and the hairline, at 100%. Only the
    /// drag preview reads it; the bar itself is as tall as its content.</summary>
    internal const double HorizontalBarEstimate = 45;

    // The last height a horizontal bar was laid out at. 0 until then, and again whenever something the
    // bar's height depends on changes while it is not horizontal to report the new one.
    private double _measuredBarHeight;

    private double HorizontalBarHeight => _measuredBarHeight > 0 ? _measuredBarHeight : HorizontalBarEstimate;

    /// <summary>Records the height a horizontal bar was laid out at, so the drop preview matches it. A
    /// fixed height scaled with the text left an empty band above and below the items, since only the
    /// labels grow.</summary>
    internal void ReportBarHeight(double height) {
        if (IsHorizontal && double.IsFinite(height) && height > 0)
            _measuredBarHeight = height;
    }

    /// <summary>Grows a vertical rail with the text scale. The rail is the one surface sized in pixels
    /// that has to hold scaled text — the brand and the item labels — so at 200% a fixed 236px clipped
    /// both. A horizontal bar needs no help: it sizes to its content.</summary>
    public void SetTextScale(double factor) {
        if (!double.IsFinite(factor) || factor <= 0 || factor == _textScale)
            return;

        _textScale = factor;
        ForgetBarHeight();
        _labeledShellWidth = 0;
        OnPropertyChanged(nameof(RailWidth));
        OnPropertyChanged(nameof(AvatarSize));
        OnPropertyChanged(nameof(AvatarCornerRadius));
        UpdateAutoCollapse();
    }

    /// <summary>The interface size, for sizing the drop preview: the rail is drawn inside the scale host
    /// and the preview in the window's overlay, which is outside it.</summary>
    internal double UiScale => _uiScale;

    // A horizontal bar reports its own height on every change, so only a vertical one holds a stale report.
    private void ForgetBarHeight() {
        if (!IsHorizontal)
            _measuredBarHeight = 0;
    }

    // Collapsing hides the labels, which at large text are taller than the icons beside them.
    partial void OnIsCollapsedChanged(bool value) => ForgetBarHeight();

    partial void OnIsAutoCollapsedChanged(bool value) => ForgetBarHeight();

    /// <summary>Rail width. <see cref="double.NaN"/> (auto) when horizontal so it stretches to the
    /// docked edge; a fixed rail (full or collapsed) when vertical. There is no height counterpart: a
    /// vertical rail stretches and a horizontal bar is as tall as its content.</summary>
    public double RailWidth => IsHorizontal ? double.NaN : RailThickness(horizontal: false);

    /// <summary>The bar's separator hairline, drawn only on the edge that faces the content area.</summary>
    public Thickness HairlineThickness => Orientation switch {
        NavOrientation.Left => new Thickness(0, 0, 1, 0),
        NavOrientation.Right => new Thickness(1, 0, 0, 0),
        NavOrientation.Top => new Thickness(0, 0, 0, 1),
        _ => new Thickness(0, 1, 0, 0),
    };

    /// <summary>Vertical scrollbar policy for the item list (only vertical bars scroll vertically).</summary>
    public ScrollBarVisibility ScrollV => IsHorizontal ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;

    /// <summary>Horizontal scrollbar policy for the item list (only horizontal bars scroll sideways).</summary>
    public ScrollBarVisibility ScrollH => IsHorizontal ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;

    /// <summary>Whether nav-item text labels are shown (hidden when collapsed to icons-only).</summary>
    public bool ShowLabels => !IsRailCollapsed;

    /// <summary>Whether the brand wordmark (beside the logo tile) is shown. Hidden when collapsed or
    /// when horizontal (the short bar shows the logo only).</summary>
    public bool ShowBrandText => !IsRailCollapsed && !IsHorizontal;

    /// <summary>Whether the footer shows the full user card (vs. a compact avatar). Full only on an
    /// expanded vertical bar.</summary>
    public bool ShowFullFooter => !IsRailCollapsed && !IsHorizontal;

    /// <summary>Where the footer's Help button sits relative to the avatar: beneath it on a collapsed
    /// vertical rail (64px is too narrow to fit both side by side), to its right otherwise.</summary>
    public Dock ControlsDock => IsRailCollapsed && !IsHorizontal ? Dock.Bottom : Dock.Right;

    /// <summary>Where the footer's avatar sits: the start of the same axis <see cref="ControlsDock"/>
    /// ends, so the two bracket the user's name when it is shown.</summary>
    public Dock FooterAvatarDock => IsRailCollapsed && !IsHorizontal ? Dock.Top : Dock.Left;

    // ----- Collapse/expand puck (the hover-revealed semi-circle domed into the bar's content edge) -----

    /// <summary>The semi-circle's radius: how far the puck reaches into the bar from its edge, and half
    /// the length of the flat side lying on it. Keeping it exactly half of <see cref="PuckLength"/> is
    /// what makes the corner radius describe a true half-disc rather than a rounded tab.</summary>
    private const double PuckRadius = 20;

    /// <summary>The flat side lying along the bar's edge — the semi-circle's diameter.</summary>
    private const double PuckLength = PuckRadius * 2;

    /// <summary>How long the puck lingers after the pointer leaves the bar, so a moment's wobble on the
    /// way to it does not snatch it away mid-reach.</summary>
    private static readonly TimeSpan ChevronHideDelay = TimeSpan.FromMilliseconds(600);

    private readonly IUiTimer _chevronHide;

    /// <summary>Whether the pointer currently counts as over the bar. Hover sets it at once; leaving clears
    /// it only after <see cref="ChevronHideDelay"/>. UI-only, never persisted.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowChevron))]
    private bool _isChevronVisible;

    /// <summary>Whether the puck draws. A drag masks it without disturbing the hover state, so a gesture that
    /// ends with the pointer still on the bar brings it straight back. The view binds this, not the flag:
    /// a style setter cannot override a local binding, so the drag rule has to live here.</summary>
    public bool ShowChevron => IsChevronVisible && !IsDragging;

    /// <summary>The pointer entered the bar: show the puck and cancel any pending hide.</summary>
    internal void PointerEnteredBar() {
        _chevronHide.Stop();
        IsChevronVisible = true;
    }

    /// <summary>The pointer left the bar: hide the puck once the grace period elapses. Restarting the timer
    /// from scratch is what lets a re-entry cancel the pending hide.</summary>
    internal void PointerExitedBar() {
        _chevronHide.Stop();
        _chevronHide.Start();
    }

    private void OnChevronHideElapsed(object? sender, EventArgs e) {
        _chevronHide.Stop();
        IsChevronVisible = false;
    }

    /// <summary>Which way the puck's chevron points: toward the docked edge when the bar is expanded (it
    /// will collapse), away from it when collapsed (it will expand).</summary>
    public ChevronDirection ChevronPointing => Orientation switch {
        NavOrientation.Left => IsRailCollapsed ? ChevronDirection.Right : ChevronDirection.Left,
        NavOrientation.Right => IsRailCollapsed ? ChevronDirection.Left : ChevronDirection.Right,
        NavOrientation.Top => IsRailCollapsed ? ChevronDirection.Down : ChevronDirection.Up,
        _ => IsRailCollapsed ? ChevronDirection.Up : ChevronDirection.Down,
    };

    /// <summary>The caret glyph shown on the puck. Filled, so the view sets Fill rather than Stroke.</summary>
    public Geometry ChevronIcon => Icons.Caret(ChevronPointing);

    /// <summary>Puck width: the stand-off axis on a vertical rail, the flat side on a horizontal bar.</summary>
    public double ChevronWidth => IsHorizontal ? PuckLength : PuckRadius;

    /// <summary>Puck height: the flat side on a vertical rail, the stand-off axis on a horizontal bar.</summary>
    public double ChevronHeight => IsHorizontal ? PuckRadius : PuckLength;

    /// <summary>Pins the puck to the bar's content-facing edge, centred on the other axis.</summary>
    public HorizontalAlignment ChevronHAlign => Orientation switch {
        NavOrientation.Left => HorizontalAlignment.Right,
        NavOrientation.Right => HorizontalAlignment.Left,
        _ => HorizontalAlignment.Center,
    };

    /// <summary>Pins the puck to the bar's content-facing edge, centred on the other axis.</summary>
    public VerticalAlignment ChevronVAlign => Orientation switch {
        NavOrientation.Top => VerticalAlignment.Bottom,
        NavOrientation.Bottom => VerticalAlignment.Top,
        _ => VerticalAlignment.Center,
    };

    /// <summary>Rounds the two corners facing into the bar by the full radius. On a box one radius deep
    /// and two long that is exactly a half-disc — domed inward, flat side flush on the content edge.</summary>
    public CornerRadius ChevronCornerRadius => Orientation switch {
        NavOrientation.Left => new CornerRadius(PuckRadius, 0, 0, PuckRadius),
        NavOrientation.Right => new CornerRadius(0, PuckRadius, PuckRadius, 0),
        NavOrientation.Top => new CornerRadius(PuckRadius, PuckRadius, 0, 0),
        _ => new CornerRadius(0, 0, PuckRadius, PuckRadius),
    };

    /// <summary>Toggles the collapsed (icons-only) state of the bar.</summary>
    [RelayCommand]
    private void ToggleCollapse() {
        // An explicit toggle overrides a width-driven collapse until the window next crosses the
        // threshold, so the control never looks like it did nothing.
        var collapsed = IsRailCollapsed;
        IsAutoCollapsed = false;
        IsCollapsed = !collapsed;
    }

    /// <summary>Expands the bar (used by the Settings control).</summary>
    [RelayCommand]
    private void Expand() {
        IsAutoCollapsed = false;
        IsCollapsed = false;
    }

    /// <summary>Collapses the bar to icons-only (used by the Settings control).</summary>
    [RelayCommand]
    private void Collapse() => IsCollapsed = true;

    /// <summary>Docks the bar to the given window edge.</summary>
    [RelayCommand]
    private void SetOrientation(NavOrientation orientation) => BeginRelocate(orientation);

    // ----- Re-dock fade -----

    /// <summary>How long the bar fades out before it changes edge, and back in after. A DockPanel offers no
    /// path between edges, so a move can only be tweened as a fade, not a slide.</summary>
    private static readonly TimeSpan RelocateFade = TimeSpan.FromMilliseconds(120);

    /// <summary>One beat between the edge changing and the fade back in, so the relayout lands while the
    /// size transitions are still suspended. Without it the .relocating class would drop in the same pass
    /// that changes the edge, and nothing orders the two — reinstate the size transition first and Width
    /// tweens from NaN.</summary>
    private static readonly TimeSpan RelocateSettle = TimeSpan.FromMilliseconds(30);

    private readonly IUiTimer _relocate;
    private NavOrientation _pendingEdge = NavOrientation.Left;
    private bool _edgeApplied;

    /// <summary>Whether the bar is mid-move between edges, which fades it out and suspends its size
    /// transitions. UI-only, never persisted.</summary>
    [ObservableProperty] private bool _isRelocating;

    /// <summary>Starts a docked-edge change. The edge itself is applied when the fade-out finishes, so the
    /// relayout happens while the bar is invisible and only its arrival is seen. Every re-dock path — the
    /// command, the picker and the drag — goes through here, so none of them can skip the fade.</summary>
    private void BeginRelocate(NavOrientation edge) {
        // While a move is already in flight it is the pending target, not the current edge, that a new
        // pick replaces — otherwise re-picking the edge being left would be read as a no-op.
        if (edge == (IsRelocating ? _pendingEdge : Orientation))
            return;

        _pendingEdge = edge;
        _edgeApplied = false;
        IsRelocating = true;
        _relocate.Stop();
        _relocate.Interval = RelocateFade;
        _relocate.Start();
    }

    // Two beats, not one: move while still faded out, then let the layout settle before fading back in.
    private void OnRelocateElapsed(object? sender, EventArgs e) {
        _relocate.Stop();

        if (!_edgeApplied) {
            Orientation = _pendingEdge;
            _edgeApplied = true;
            _relocate.Interval = RelocateSettle;
            _relocate.Start();
            return;
        }

        IsRelocating = false;
    }

    /// <summary>Asks the shell to open the Help modal.</summary>
    [RelayCommand]
    private void ShowHelp() => HelpRequested?.Invoke();

    private void SelectPosition(NavPositionOption option) {
        BeginRelocate(option.Value);
        PositionPicked?.Invoke();
    }

    /// <summary>Docks the bar to an edge chosen by a drag gesture. Same effect as the picker, so the
    /// Settings control and on-bar flyout stay in sync via <see cref="OnOrientationChanged"/>.</summary>
    public void DockTo(NavOrientation orientation) => BeginRelocate(orientation);

    private void SyncPositions() {
        foreach (var position in Positions)
            position.IsSelected = position.Value == Orientation;
    }

    // The computed layout properties are fanned out via [NotifyPropertyChangedFor] on the source fields;
    // this hook carries the side effects: the position picker's selection, and re-testing the fold point.
    partial void OnOrientationChanged(NavOrientation value) {
        SyncPositions();

        // A horizontal bar and a vertical rail fold at different widths.
        UpdateAutoCollapse();
    }

    /// <summary>Populates the bar and selects the first item. Items must be created with
    /// <see cref="Activate"/> as their select callback so presses route back here.</summary>
    public void Initialize(IEnumerable<NavItem> items) {
        foreach (var item in items)
            NavItems.Add(item);

        SelectedNav = NavItems[0];
        SelectedNav.IsSelected = true;
        SelectionChanged?.Invoke(SelectedNav);
    }

    /// <summary>A press on the current page's item opens its section list; unlike <see cref="Navigate"/>, which shortcuts and search call.</summary>
    public void Activate(NavItem item) {
        if (item == SelectedNav) {
            if (IsSectionsOpen) {
                IsSectionsOpen = false;
                return;
            }

            // Re-read first: a page can gain or lose sections without a page change (a form opening).
            SectionsRefreshRequested?.Invoke();
            if (HasSections)
                IsSectionsOpen = true;
            return;
        }

        Navigate(item);
    }

    /// <summary>Selects a nav item (single-select) and notifies the shell to host its page.
    /// No-ops when the item is already selected.</summary>
    public void Navigate(NavItem item) {
        if (item == SelectedNav)
            return;

        // The list described the page being left; the shell reports the new page's once it is laid out.
        SetSections([]);

        SelectedNav.IsSelected = false;
        SelectedNav = item;
        item.IsSelected = true;
        SelectionChanged?.Invoke(item);
    }

    // ----- Page sections (the current page's titled widgets and marked cards, listed from its nav item) -----

    /// <summary>The current page's sections, in reading order. Rebuilt by <see cref="SetSections"/>.</summary>
    public ObservableCollection<PageSectionOption> Sections { get; } = new();

    /// <summary>Whether the page has enough sections to offer the list; drives the caret and whether a second press opens it.</summary>
    public bool HasSections => PageSections.ShouldShow(Sections.Count);

    /// <summary>Bound two-way to the popup, so an outside-press close comes back here instead of leaving the flag stale.</summary>
    [ObservableProperty] private bool _isSectionsOpen;

    /// <summary>Raised as the list opens, so the shell re-reads the page and the list reflects reorders and new widgets.</summary>
    public event Action? SectionsRefreshRequested;

    /// <summary>Raised when a section is chosen. Carries the section, never a control.</summary>
    public event Action<PageSection>? SectionPicked;

    /// <summary>Beside a vertical rail, away from the docked edge; into the page from a horizontal bar.</summary>
    public PlacementMode SectionsPlacement => Orientation switch {
        NavOrientation.Left => PlacementMode.RightEdgeAlignedTop,
        NavOrientation.Right => PlacementMode.LeftEdgeAlignedTop,
        NavOrientation.Top => PlacementMode.BottomEdgeAlignedLeft,
        _ => PlacementMode.TopEdgeAlignedLeft,
    };

    /// <summary>Replaces the list with what the shell measured; too few sections closes it rather than leaving an empty popup.</summary>
    internal void SetSections(IReadOnlyList<SectionCandidate> candidates) {
        Sections.Clear();
        foreach (var section in PageSections.Discover(candidates))
            Sections.Add(new PageSectionOption(section, PickSection));

        OnPropertyChanged(nameof(HasSections));
        if (!HasSections)
            IsSectionsOpen = false;
    }

    partial void OnIsSectionsOpenChanged(bool value) {
        if (value)
            SectionsRefreshRequested?.Invoke();
    }

    private void PickSection(PageSection section) {
        IsSectionsOpen = false;
        SectionPicked?.Invoke(section);
    }

    /// <summary>Esc closes an open section list and is consumed; any other shortcut closes it but still runs.</summary>
    internal bool HandleSectionsShortcut(ShortcutId id) {
        if (!IsSectionsOpen)
            return false;

        if (id is ShortcutId.Activate or ShortcutId.SelectNextResult or ShortcutId.SelectPreviousResult)
            return false;

        IsSectionsOpen = false;
        return id == ShortcutId.Escape;
    }
}
