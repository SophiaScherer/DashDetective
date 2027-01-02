using Avalonia.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DashDetective.Services.Accessibility;
using DashDetective.Services.Diagnostics;
using DashDetective.Services.Notifications;
using DashDetective.Services.Settings;
using DashDetective.Services.Startup;
using DashDetective.Services.SystemMetrics;
using DashDetective.Services.Theming;
using DashDetective.Shared;
using DashDetective.Shared.Shortcuts;
using DashDetective.Shell.Navigation;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DashDetective.Tabs.Settings;

/// <summary>
/// Backs the whole Settings page. Owns the Appearance option lists (applied through the shared
/// <see cref="ThemeService"/> — the single theming seam), the Monitoring controls (refresh interval,
/// resource-alert / tray / startup toggles) and the Export &amp; Data actions. It exposes the shared
/// <see cref="NavigationViewModel"/> so the Navigation controls drive the same bar as the on-bar
/// controls. It raises <see cref="Changed"/> after any persisted control changes; the composition root
/// observes that (and the Nav / File-Explorer state) to write settings to disk.
/// </summary>
public partial class SettingsViewModel : ViewModelBase {
    private readonly ThemeService _theme;
    private readonly AccessibilityService _accessibility;
    private readonly SystemMetricsService _metrics;
    private readonly IStartupRegistration _startup;
    private readonly Func<DiagnosticsFormat, string> _buildReport;
    private readonly Func<string> _buildMetricsCsv;
    private readonly Action _resetWidgetOrders;

    // Guards the constructor's initial application of persisted values from raising Changed or writing
    // to the registry (we only react to real user edits after construction).
    private bool _initializing;

    public ObservableCollection<ThemeOption> ThemeOptions { get; }
    public ObservableCollection<GraphColorsOption> GraphColorsOptions { get; }

    /// <summary>The accent picker modal the Accent color row opens. The shell hosts its overlay.</summary>
    public AccentPickerViewModel Accent { get; }
    public ObservableCollection<ClockFormatOption> ClockFormatOptions { get; }
    public ObservableCollection<ColorVisionOption> ColorVisionOptions { get; }
    public ObservableCollection<IntervalOption> IntervalOptions { get; }

    // ----- Alerts: one threshold per watched resource, plus how long a breach must last. The on/off
    // switches are the bells on Performance and Storage, so this card holds only the numbers. -----

    public AlertThresholdRow CpuAlert { get; }
    public AlertThresholdRow MemoryAlert { get; }
    public AlertThresholdRow GpuAlert { get; }
    public AlertThresholdRow DiskActiveAlert { get; }
    public AlertThresholdRow LowDiskFreeAlert { get; }
    public AlertThresholdRow AlertSustain { get; }

    /// <summary>The shell's navigation bar view-model — the single shared instance, so the Settings
    /// Navigation controls and the on-bar controls stay in sync.</summary>
    public NavigationViewModel Nav { get; }

    /// <summary>The live keyboard bindings — the same instance the shell resolves key presses through, so
    /// this page edits what is actually in force rather than a copy of it.</summary>
    public ShortcutBindings Shortcuts { get; }

    /// <summary>Which cards on this page are folded shut. Handed to each WidgetPanel that may fold,
    /// and read by <see cref="Reveal"/> so a search jump can reopen the card it lands in.</summary>
    public WidgetCollapse Collapse { get; } = new();

    /// <summary>The Keyboard card's rows under Help's scope headings, one per shortcut: a row that stood
    /// for a run would rebind only its first member.</summary>
    public ObservableCollection<ShortcutRowGroup> ShortcutGroups { get; } = [];

    /// <summary>Whether anything has been rebound, which offers "Restore defaults".</summary>
    public bool HasCustomShortcuts => Shortcuts.HasOverrides;

    /// <summary>Whether a capture box is waiting for a key press. <b>The shell reads this and stands
    /// down while it is set</b>: its listener tunnels from the window, so it sees the key first and would
    /// otherwise run the shortcut being rebound instead of letting it be captured.</summary>
    public bool IsCapturingShortcut { get; private set; }

    /// <summary>Raised after any persisted setting changes (theme, graph colors, interval, or a toggle), so the
    /// composition root can capture and save the current state.</summary>
    public event Action? Changed;

    /// <summary>Where this page's confirmations go. Set by the shell, which owns the banner and is the
    /// only thing that can draw one; left null in a test, where there is nothing to draw on.</summary>
    internal Action<string>? Notify { get; set; }

    /// <summary>The name and description of every setting, which the page's labels bind to. Exposed here
    /// so the copy on screen and the copy universal search matches against are the same strings.</summary>
    public SettingCatalog Catalog => SettingCatalog.Instance;

    /// <summary>Raised when a search result asks for a setting to be shown. UI-only — the view owns
    /// scrolling the row into view and flashing it, the same seam the File Explorer uses for scrolling
    /// and the Processes tab for focus.</summary>
    public event Action<SettingId>? RevealRequested;

    /// <summary>Scrolls a setting into view and flashes it, so a jump from search lands on the row the
    /// user asked for rather than at the top of a page of toggles. Opens the card first: a folded one's
    /// body is never measured, so its rows are not in the visual tree for the view to find at all.</summary>
    public void Reveal(SettingId id) {
        Collapse.Expand(SettingCards.WidgetIdFor(Catalog.Get(id).Section));
        RevealRequested?.Invoke(id);
    }

    /// <summary>Show seconds on the toolbar clock, in either clock format.</summary>
    [ObservableProperty] private bool _clockShowSeconds;

    /// <summary>Start DashDetective with Windows (per-user HKCU Run entry).</summary>
    [ObservableProperty] private bool _launchAtStartup;

    /// <summary>Keep running in the tray when the window is closed instead of exiting.</summary>
    [ObservableProperty] private bool _showInTray;

    /// <summary>The master switch for the resource-alert banner. The per-metric thresholds on the Alerts
    /// card are only watched while this is on.</summary>
    [ObservableProperty] private bool _resourceAlerts;

    /// <summary>Read NVIDIA GPU utilization on Linux by running <c>nvidia-smi</c>. Off by default — the
    /// only reading in the app that costs a process launch.</summary>
    [ObservableProperty] private bool _nvidiaGpuMetrics;

    /// <summary>The interface size the slider and the % field show. It is the PENDING value while the
    /// slider is dragged; <see cref="ApplyScales"/> is what puts it into force.</summary>
    [ObservableProperty] private int _uiScalePercent = ScaleRange.DefaultPercent;

    /// <summary>The text size, on the same terms.</summary>
    [ObservableProperty] private int _textScalePercent = ScaleRange.DefaultPercent;

    /// <summary>The span both scale controls cover, so a slider's ends, its step and the field's clamp
    /// all come from the one place that defines the range.</summary>
    public int ScaleMinimum => ScaleRange.MinPercent;

    public int ScaleMaximum => ScaleRange.MaxPercent;

    public int ScaleStep => ScaleRange.StepPercent;

    /// <summary>Flatten the surfaces and drop the text ramp's opacity steps. Off by default.</summary>
    [ObservableProperty] private bool _highContrast;

    /// <summary>Dash a chart's second series. Off by default.</summary>
    [ObservableProperty] private bool _distinguishWithoutColor;

    /// <summary>Let a screen reader announce the banners. On by default.</summary>
    [ObservableProperty] private bool _announceUpdates;

    /// <summary>Suppress animated transitions. Off by default.</summary>
    [ObservableProperty] private bool _reduceMotion;

    /// <summary>Let the keyboard move widgets and cards. On by default.</summary>
    [ObservableProperty] private bool _keyboardReordering;

    /// <summary>The footer product string, e.g. "DashDetective v0.1.0 · © 2026" — the name and version
    /// come from <see cref="AppInfo"/> (the real assembly metadata), not a hard-coded literal.</summary>
    public string VersionText => $"{AppInfo.Name} v{AppInfo.Version} · © 2026";

    /// <summary>Internal because <see cref="IStartupRegistration"/> is: the class stays public for the
    /// <c>ViewLocator</c> and binding, but the shell is its only caller (and the tests, via
    /// <c>InternalsVisibleTo</c>).</summary>
    internal SettingsViewModel(ThemeService theme, AccessibilityService accessibility,
                               NavigationViewModel nav, SystemMetricsService metrics,
                               AppSettings settings, IStartupRegistration startup,
                               ShortcutBindings shortcuts,
                               Func<DiagnosticsFormat, string> buildReport,
                               Func<string> buildMetricsCsv,
                               Action resetWidgetOrders) {
        _theme = theme;
        _accessibility = accessibility;
        _metrics = metrics;
        _startup = startup;
        Nav = nav;
        Shortcuts = shortcuts;
        _buildReport = buildReport;
        _buildMetricsCsv = buildMetricsCsv;
        _resetWidgetOrders = resetWidgetOrders;
        _initializing = true;

        // Load before subscribing: a restore is not an edit, and the page is still being built.
        Collapse.Load(settings.CollapsedWidgets);
        Collapse.Changed += _ => RaiseChanged();

        ThemeOptions = new ObservableCollection<ThemeOption> {
            new("Dark", AppTheme.Dark, SelectTheme),
            new("Light", AppTheme.Light, SelectTheme),
            new("System", AppTheme.System, SelectTheme),
        };

        // The Default (multi-colour) option comes first, then the single hues.
        GraphColorsOptions = new ObservableCollection<GraphColorsOption> {
            new(null, SelectGraphColors),
        };
        foreach (var colors in GraphColors.All)
            GraphColorsOptions.Add(new GraphColorsOption(colors, SelectGraphColors));

        Accent = new AccentPickerViewModel(theme, OnAccentApplied);

        ClockFormatOptions = new ObservableCollection<ClockFormatOption> {
            new("24-hour", ClockFormat.TwentyFourHour, SelectClockFormat),
            new("12-hour", ClockFormat.TwelveHour, SelectClockFormat),
        };


        // Named for the deficiency rather than for the colors it swaps, because that is what someone
        // looking for this already knows the name of.
        ColorVisionOptions = new ObservableCollection<ColorVisionOption> {
            new("Off", ColorVisionMode.None, SelectColorVision),
            new("Deuter.", ColorVisionMode.Deuteranopia, SelectColorVision),
            new("Protan.", ColorVisionMode.Protanopia, SelectColorVision),
            new("Tritan.", ColorVisionMode.Tritanopia, SelectColorVision),
        };

        IntervalOptions = new ObservableCollection<IntervalOption> {
            new("0.5s", 0.5, SelectInterval),
            new("1s", 1, SelectInterval),
            new("2s", 2, SelectInterval),
            new("5s", 5, SelectInterval),
        };

        // Reflect the theme service's current selections (the shell already applied them from settings).
        foreach (var option in ThemeOptions)
            option.IsSelected = option.Value == _theme.CurrentTheme;
        foreach (var option in GraphColorsOptions)
            option.IsSelected = Equals(option.Colors, _theme.CurrentGraphColors);

        // Select and apply the persisted refresh interval (falling back to 1 s if it's an unknown value).
        var interval = MatchInterval(settings.RefreshIntervalSeconds);
        SelectInterval(interval);

        // The shell has already applied the clock format from the same settings, so this only reflects it.
        foreach (var option in ClockFormatOptions)
            option.IsSelected = option.Value == settings.ClockFormat;

        // Likewise the accessibility options: read them back off the service, which has already clamped a
        // hand-edited scale onto the ladder, rather than off the raw settings.
        ReflectAccessibility();
        _accessibility.Changed += ReflectAccessibility;

        // A usage threshold under 1% would fire constantly and 100 is a real (if rare) ceiling, so the
        // field accepts the whole meaningful span rather than a shortlist. Free space is inverted — it
        // warns when the number drops BELOW — and stops at 99, since "warn while the disk is 100% free"
        // is a warning that never stops.
        CpuAlert = Threshold(settings.AlertCpuPercent, 100);
        MemoryAlert = Threshold(settings.AlertMemoryPercent, 100);
        GpuAlert = Threshold(settings.AlertGpuPercent, 100);
        DiskActiveAlert = Threshold(settings.AlertDiskActivePercent, 100);
        LowDiskFreeAlert = Threshold(settings.AlertLowDiskFreePercent, 99);

        // The wait, in seconds. Capped at an hour, past which nothing would ever be reported.
        AlertSustain = new AlertThresholdRow(
            settings.AlertSustainSeconds, minimum: 1, maximum: 3600, "s", RaiseChanged);

        // Seed the toggles by assigning the backing fields directly, so the OnChanged hooks don't fire
        // (no spurious registry write / persistence) during construction. Startup reflects the real
        // registry state, which is the ground truth if it was changed outside the app.
        _launchAtStartup = _startup.IsEnabled();
        _showInTray = settings.ShowInTray;
        _clockShowSeconds = settings.ClockShowSeconds;
        _resourceAlerts = settings.ResourceAlerts;
        _nvidiaGpuMetrics = settings.NvidiaGpuMetrics;

        // The shell has already loaded any persisted overrides, so this only reflects them. Rebuilt on
        // Changed so a reset — or a rebind from anywhere else — reaches the rows.
        RebuildShortcutRows();
        Shortcuts.Changed += RebuildShortcutRows;

        _initializing = false;
    }

    // ----- Keyboard -----

    /// <summary>Rebuilds the rows from the live bindings, reusing the existing row objects where the
    /// grouping has not changed so a rebind does not blink the whole card away and back.</summary>
    private void RebuildShortcutRows() {
        var groups = Shortcuts.Groups;

        if (ShortcutGroups.Count == groups.Count) {
            for (var i = 0; i < groups.Count; i++)
                UpdateRows(ShortcutGroups[i].Rows, groups[i].Shortcuts);
        } else {
            ShortcutGroups.Clear();
            foreach (var group in groups) {
                var rows = new List<ShortcutRow>(group.Shortcuts.Count);
                foreach (var shortcut in group.Shortcuts)
                    rows.Add(new ShortcutRow(shortcut.Id, shortcut.Description));
                ShortcutGroups.Add(new ShortcutRowGroup(group.Title, rows));
                UpdateRows(rows, group.Shortcuts);
            }
        }

        OnPropertyChanged(nameof(HasCustomShortcuts));
    }

    private void UpdateRows(IReadOnlyList<ShortcutRow> rows, IReadOnlyList<Shortcut> shortcuts) {
        for (var i = 0; i < rows.Count && i < shortcuts.Count; i++) {
            rows[i].Keys = shortcuts[i].Keys;
            rows[i].IsCustom = Shortcuts.IsCustom(shortcuts[i].Id);
        }
    }

    /// <summary>Tracks whether a capture box is armed, for the shell to read.</summary>
    public void SetCapturing(bool capturing) => IsCapturingShortcut = capturing;

    /// <summary>
    /// Applies a captured gesture. A clash inside the same scope is refused and explained on the row —
    /// cross-scope duplicates stay legal, because they already are: Alt+↑ sorts on Processes and climbs a
    /// folder on File Explorer, and only one tab is ever current.
    /// </summary>
    public void Rebind(ShortcutRow row, KeyGesture gesture) {
        ClearNotes();

        if (Shortcuts.TryRebind(row.Id, gesture, out var conflict)) {
            Changed?.Invoke();
            return;
        }

        row.Note = $"{GestureFormatter.Describe(gesture)} is already {DescribeAction(conflict)}.";
    }

    /// <summary>Puts one shortcut back on its shipped binding.</summary>
    public void ResetShortcut(ShortcutRow row) {
        ClearNotes();
        if (!row.IsCustom)
            return;

        Shortcuts.ResetToDefault(row.Id);
        Changed?.Invoke();
        Notify?.Invoke(Notices.ShortcutRestored(row.Description));
    }

    /// <summary>Puts every shortcut back on its shipped binding. Confirms past the early return, so a
    /// press with nothing to undo stays silent rather than claiming it did something.</summary>
    [RelayCommand]
    private void ResetAllShortcuts() {
        ClearNotes();
        if (!Shortcuts.HasOverrides)
            return;

        Shortcuts.ResetAll();
        Changed?.Invoke();
        Notify?.Invoke(Notices.ShortcutsRestored);
    }

    /// <summary>Puts every accessibility option back the way it ships. Raises Changed itself, since the scales and color vision reflect back without one.</summary>
    [RelayCommand]
    private void ResetAccessibility() {
        _accessibility.RestoreDefaults();
        Changed?.Invoke();
        Notify?.Invoke(Notices.AccessibilityRestored);
    }

    /// <summary>Puts every page's widgets and cards back in their declared order. The shell owns the
    /// orders, so it also persists the result — raising Changed here would only re-apply the alert
    /// settings for nothing. It also happens off screen, which is why it confirms.</summary>
    [RelayCommand]
    private void ResetWidgetPlacements() {
        _resetWidgetOrders();
        Notify?.Invoke(Notices.WidgetPlacementsReset);
    }

    /// <summary>What the conflicting shortcut does, so the refusal names an action rather than an id.</summary>
    private string DescribeAction(ShortcutId id) {
        foreach (var shortcut in Shortcuts.All)
            if (shortcut.Id == id)
                return $"\"{shortcut.Description}\"";

        return "in use";
    }

    /// <summary>Only the newest attempt is explained; leaving older notes up would read as several
    /// things being wrong at once.</summary>
    private void ClearNotes() {
        foreach (var group in ShortcutGroups)
            foreach (var row in group.Rows)
                row.Note = "";
    }

    /// <summary>Whether the "Show in system tray" setting can be operated. Bound to the whole row, not
    /// just the toggle, because a disabled toggle on its own is indistinguishable from an off one.</summary>
    public bool CanUseTray => TrayIntegration.HidesOnClose;

    /// <summary>Whether the "NVIDIA GPU utilization" setting can be operated. Bound to the whole row,
    /// like <see cref="CanUseTray"/>: where the figure needs no helper tool there is nothing to opt into,
    /// and the sampler discards the write anyway.</summary>
    public bool CanUseNvidiaMetrics => GpuMetricsSupport.NeedsHelperTool;

    /// <summary>The currently selected clock format (for capturing into settings). The shell reads this
    /// and pushes it to the toolbar clock and the Toolkit log.</summary>
    public ClockFormat ClockFormat {
        get {
            foreach (var option in ClockFormatOptions)
                if (option.IsSelected)
                    return option.Value;
            return ClockFormat.TwentyFourHour;
        }
    }

    /// <summary>The currently selected refresh interval in seconds (for capturing into settings).</summary>
    public double SelectedIntervalSeconds {
        get {
            foreach (var option in IntervalOptions)
                if (option.IsSelected)
                    return option.Seconds;
            return 1;
        }
    }

    /// <summary>Builds the system report in one format (for Copy diagnostics / Export report).</summary>
    public string BuildReport(DiagnosticsFormat format) => _buildReport(format);

    /// <summary>Builds the rolling-history metrics CSV (for Export CSV).</summary>
    public string BuildMetricsCsv() => _buildMetricsCsv();

    private IntervalOption MatchInterval(double seconds) {
        foreach (var option in IntervalOptions)
            if (option.Seconds == seconds)
                return option;
        return IntervalOptions[1]; // default: 1 s
    }

    /// <summary>Flips between light and dark without a trip to this page (Ctrl+Shift+T). Routed through
    /// <see cref="SelectTheme"/> so the segmented control's selection, the <c>Changed</c> event and
    /// persistence all stay in step. Under "System" it flips to whichever explicit theme is the
    /// opposite of what is currently rendering, so the first press always visibly changes something.</summary>
    [RelayCommand]
    private void ToggleTheme() {
        var target = _theme.IsDarkVariantActive ? AppTheme.Light : AppTheme.Dark;
        foreach (var option in ThemeOptions)
            if (option.Value == target) {
                SelectTheme(option);
                return;
            }
    }

    private void SelectTheme(ThemeOption option) {
        foreach (var other in ThemeOptions)
            other.IsSelected = other == option;
        _theme.ApplyTheme(option.Value);
        Changed?.Invoke();
    }

    /// <summary>An accent change happens off this row too — the nav bar, every button — so it confirms.</summary>
    private void OnAccentApplied() {
        Changed?.Invoke();
        Notify?.Invoke(Notices.AccentApplied);
    }

    private void SelectGraphColors(GraphColorsOption option) {
        foreach (var other in GraphColorsOptions)
            other.IsSelected = other == option;

        _theme.ApplyGraphColors(option.Colors);
        Changed?.Invoke();
    }

    /// <summary>Builds one percentage row. Every one shares a floor of 1: zero is how the watcher encodes
    /// "not watched", and the resource's bell says that instead.</summary>
    private AlertThresholdRow Threshold(int percent, int maximum) =>
        new(percent, minimum: 1, maximum, "%", RaiseChanged);

    /// <summary>The alert rows' change callback. Guarded like the other seeded controls, though the rows
    /// only report real edits anyway.</summary>
    private void RaiseChanged() {
        if (!_initializing)
            Changed?.Invoke();
    }

    /// <summary>Puts the pending scales into force. Called when a drag ends, a keyboard step lands or a
    /// typed number is committed — never per tick, since this page sits inside the window's ScaleHost
    /// and applying mid-drag would rescale the slider out from under the pointer. The service normalizes,
    /// and reflecting that back is what settles an off-step number onto a step in both controls.</summary>
    internal void ApplyScales() {
        // Both pending values are read FIRST: applying one raises the service's Changed, and the
        // reflect that follows would put the other row's old value back before it was ever pushed.
        var scale = UiScalePercent;
        var text = TextScalePercent;
        var before = (_accessibility.ScalePercent, _accessibility.TextScalePercent);

        _accessibility.SetScalePercent(scale);
        _accessibility.SetTextScalePercent(text);

        if (!_initializing && before != (_accessibility.ScalePercent, _accessibility.TextScalePercent))
            Changed?.Invoke();
    }

    /// <summary>Points the card's controls at whatever the service currently holds. Driven by the
    /// service's event rather than by the click, so an edit and a "Restore defaults" move them the same
    /// way and cannot disagree. Writing the toggle back through its own property is safe rather than
    /// circular: the service re-applies an unchanged value silently, so the round trip stops there.</summary>
    private void ReflectAccessibility() {
        UiScalePercent = _accessibility.ScalePercent;
        TextScalePercent = _accessibility.TextScalePercent;
        HighContrast = _accessibility.HighContrast;
        DistinguishWithoutColor = _accessibility.DistinguishWithoutColor;
        AnnounceUpdates = _accessibility.AnnounceUpdates;
        ReduceMotion = _accessibility.ReduceMotion;
        KeyboardReordering = _accessibility.KeyboardReordering;

        foreach (var option in ColorVisionOptions)
            option.IsSelected = option.Value == _accessibility.ColorVision;

        Accent.RefreshVariants();
    }

    private void SelectColorVision(ColorVisionOption option) {
        _accessibility.SetColorVision(option.Value);
        if (!_initializing)
            Changed?.Invoke();
    }

    partial void OnKeyboardReorderingChanged(bool value) {
        _accessibility.SetKeyboardReordering(value);
        if (!_initializing)
            Changed?.Invoke();
    }

    partial void OnReduceMotionChanged(bool value) {
        _accessibility.SetReduceMotion(value);
        if (!_initializing)
            Changed?.Invoke();
    }

    partial void OnAnnounceUpdatesChanged(bool value) {
        _accessibility.SetAnnounceUpdates(value);
        if (!_initializing)
            Changed?.Invoke();
    }

    partial void OnDistinguishWithoutColorChanged(bool value) {
        _accessibility.SetDistinguishWithoutColor(value);
        if (!_initializing)
            Changed?.Invoke();
    }

    partial void OnHighContrastChanged(bool value) {
        _accessibility.SetHighContrast(value);
        if (!_initializing)
            Changed?.Invoke();
    }

    private void SelectClockFormat(ClockFormatOption option) {
        foreach (var other in ClockFormatOptions)
            other.IsSelected = other == option;
        Changed?.Invoke();
    }

    private void SelectInterval(IntervalOption option) {
        foreach (var other in IntervalOptions)
            other.IsSelected = other == option;
        _metrics.SetInterval(TimeSpan.FromSeconds(option.Seconds));
        if (!_initializing)
            Changed?.Invoke();
    }

    partial void OnLaunchAtStartupChanged(bool value) {
        _startup.SetEnabled(value);
        // A failed write must not leave the toggle (or the saved setting) claiming otherwise.
        var actual = _startup.IsEnabled();
        if (actual != value) {
            _launchAtStartup = actual;
            OnPropertyChanged(nameof(LaunchAtStartup));
        }
        Changed?.Invoke();
    }

    partial void OnShowInTrayChanged(bool value) => Changed?.Invoke();

    partial void OnClockShowSecondsChanged(bool value) => Changed?.Invoke();

    partial void OnResourceAlertsChanged(bool value) => Changed?.Invoke();

    partial void OnNvidiaGpuMetricsChanged(bool value) => Changed?.Invoke();
}
