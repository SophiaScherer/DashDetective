using Avalonia.Input;
using DashDetective.Services.Accessibility;
using DashDetective.Services.Network;
using DashDetective.Services.Notifications;
using DashDetective.Services.Settings;
using DashDetective.Services.Startup;
using DashDetective.Services.SystemMetrics;
using DashDetective.Services.Theming;
using DashDetective.Shared;
using DashDetective.Shared.Shortcuts;
using DashDetective.Shell.Navigation;
using DashDetective.Tabs.Settings;
using DashDetective.Tests.Fakes;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace DashDetective.Tests.Tabs.Settings;

/// <summary>Covers <see cref="SettingsViewModel"/>'s startup toggle through the
/// <see cref="IStartupRegistration"/> seam — seeded from the real registration, construction itself
/// must never write, a user edit writes through exactly once — and the two scale controls, whose value
/// is pending until the gesture that set it ends.</summary>
public class SettingsViewModelTests {
    private static SettingsViewModel Create(IStartupRegistration startup) =>
        Create(startup, () => { });

    private static SettingsViewModel Create(IStartupRegistration startup, Action resetWidgetOrders,
                                            AppSettings? settings = null) {
        var samplers = new MetricSamplers(
            () => 0, () => new MemorySample(0, 0, 0, 0, 0), () => new NetworkSample(0, 0), () => "TestNIC");
        var metrics = new SystemMetricsService(samplers, () => new FakeUiTimer());
        var theme = new ThemeService();
        return new SettingsViewModel(
            theme, new AccessibilityService(theme), new NavigationViewModel(), metrics,
            settings ?? AppSettings.Defaults, startup,
            new ShortcutBindings(), _ => "", () => "", resetWidgetOrders);
    }

    [Fact]
    public void Ctor_SeedsLaunchAtStartupFromRegistration() {
        Assert.True(Create(new FakeStartupRegistration(enabled: true)).LaunchAtStartup);
        Assert.False(Create(new FakeStartupRegistration(enabled: false)).LaunchAtStartup);
    }

    /// <summary>The toggles are seeded by assigning the backing fields, precisely so the OnChanged hook
    /// doesn't fire a registry write while the page is being built. Pinned here so nobody "tidies" the
    /// field assignment into a property assignment.</summary>
    [Fact]
    public void Ctor_DoesNotWriteToRegistration() {
        var startup = new FakeStartupRegistration(enabled: true);

        Create(startup);

        Assert.Empty(startup.Writes);
    }

    [Fact]
    public void LaunchAtStartup_UserEdit_WritesThroughOnce() {
        var startup = new FakeStartupRegistration(enabled: false);
        var viewModel = Create(startup);

        viewModel.LaunchAtStartup = true;

        Assert.Equal(new[] { true }, startup.Writes);
    }

    /// <summary>A write the OS rejects leaves the registration unchanged; the toggle reads the real state back and writes nothing further.</summary>
    [Fact]
    public void LaunchAtStartup_WriteIgnored_RevertsToRealState() {
        var startup = new FakeStartupRegistration(enabled: false);
        var viewModel = Create(startup);
        var changed = 0;
        viewModel.Changed += () => changed++;

        viewModel.LaunchAtStartup = true;

        Assert.False(viewModel.LaunchAtStartup);
        Assert.Equal(new[] { true }, startup.Writes);
        Assert.Equal(1, changed);
    }

    /// <summary>The orders live on the shell, not here, so the button is a forwarder and the test is
    /// that it forwards. Resetting is idempotent, so nothing gates the command.</summary>
    [Fact]
    public void ResetWidgetPlacements_InvokesTheShellsResetAction() {
        var resets = 0;
        var viewModel = Create(new FakeStartupRegistration(enabled: false), () => resets++);

        viewModel.ResetWidgetPlacementsCommand.Execute(null);
        viewModel.ResetWidgetPlacementsCommand.Execute(null);

        Assert.Equal(2, resets);
    }

    /// <summary>The reset happens on pages the user is not looking at, so it has to say it happened.</summary>
    [Fact]
    public void ResetWidgetPlacements_Confirms() {
        var viewModel = Create(new FakeStartupRegistration(enabled: false), () => { });
        var notices = new List<string>();
        viewModel.Notify = notices.Add;

        viewModel.ResetWidgetPlacementsCommand.Execute(null);

        Assert.Equal([Notices.WidgetPlacementsReset], notices);
    }

    /// <summary>Applying an accent persists it and confirms, since it changes the whole app.</summary>
    [Fact]
    public void AccentApply_RaisesChangedAndConfirms() {
        var viewModel = Create(new FakeStartupRegistration(enabled: false));
        var notices = new List<string>();
        var changes = 0;
        viewModel.Notify = notices.Add;
        viewModel.Changed += () => changes++;

        viewModel.Accent.HexText = "#1a3a8a";
        viewModel.Accent.ApplyCommand.Execute(null);

        Assert.Equal(1, changes);
        Assert.Equal([Notices.AccentApplied], notices);
    }

    /// <summary>A draft is not a setting yet, so it must not be saved.</summary>
    [Fact]
    public void AccentDraft_DoesNotRaiseChanged() {
        var viewModel = Create(new FakeStartupRegistration(enabled: false));
        var changes = 0;
        viewModel.Changed += () => changes++;

        viewModel.Accent.HexText = "#1a3a8a";

        Assert.Equal(0, changes);
    }

    [Fact]
    public void ShortcutGroups_ListEveryShortcutId() {
        var viewModel = Create(new FakeStartupRegistration(enabled: false));

        var ids = viewModel.ShortcutGroups.SelectMany(g => g.Rows).Select(r => r.Id).Distinct();

        Assert.Equal(Enum.GetValues<ShortcutId>().Order(), ids.Order());
    }

    [Theory]
    [InlineData(ShortcutId.NavigateTab5)]
    [InlineData(ShortcutId.SelectPreviousResult)]
    public void Rebind_RunMember_ChangesItsOwnRowOnly(ShortcutId id) {
        var viewModel = Create(new FakeStartupRegistration(enabled: false));
        var rows = viewModel.ShortcutGroups.SelectMany(g => g.Rows).ToList();
        var others = rows.Where(r => r.Id != id).Select(r => r.Keys).ToList();
        var row = rows.Single(r => r.Id == id);

        viewModel.Rebind(row, new KeyGesture(Key.G, KeyModifiers.Control));

        // The same row objects, because the capture box sits on them.
        Assert.Equal(rows, viewModel.ShortcutGroups.SelectMany(g => g.Rows));
        Assert.Equal("Ctrl+G", row.Keys);
        Assert.True(row.IsCustom);
        Assert.Equal(others, rows.Where(r => r.Id != id).Select(r => r.Keys));
    }

    [Fact]
    public void Rebind_ClashWithATabJump_NamesThatTab() {
        var viewModel = Create(new FakeStartupRegistration(enabled: false));
        var row = viewModel.ShortcutGroups.SelectMany(g => g.Rows).Single(r => r.Id == ShortcutId.Export);

        viewModel.Rebind(row, new KeyGesture(Key.D3, KeyModifiers.Control));

        Assert.Equal("Ctrl+3 is already \"Jump to tab 3 (Processes)\".", row.Note);
    }

    /// <summary>Nothing was rebound, so the command returns early and there is nothing to confirm. A
    /// banner here would claim an undo that never happened.</summary>
    [Fact]
    public void ResetAllShortcuts_NothingRebound_StaysSilent() {
        var viewModel = Create(new FakeStartupRegistration(enabled: false));
        var notices = new List<string>();
        viewModel.Notify = notices.Add;

        viewModel.ResetAllShortcutsCommand.Execute(null);

        Assert.Empty(notices);
    }

    [Fact]
    public void ResetAllShortcuts_AfterARebind_Confirms() {
        var viewModel = Create(new FakeStartupRegistration(enabled: false));
        Assert.True(viewModel.Shortcuts.TryRebind(ShortcutId.Refresh, new KeyGesture(Key.F8), out _));
        var notices = new List<string>();
        viewModel.Notify = notices.Add;

        viewModel.ResetAllShortcutsCommand.Execute(null);

        Assert.Equal([Notices.ShortcutsRestored], notices);
    }

    /// <summary>A folded card's body is never measured, so its rows are not in the visual tree for the
    /// view to scroll to. The jump has to open the card before it asks.</summary>
    [Fact]
    public void Reveal_ExpandsTheCardTheSettingSitsOn() {
        var viewModel = Create(new FakeStartupRegistration(enabled: false));
        viewModel.Collapse.Set("settings.alerts", collapsed: true);
        var revealed = new List<SettingId>();
        viewModel.RevealRequested += revealed.Add;

        viewModel.Reveal(SettingId.AlertCpu);

        Assert.False(viewModel.Collapse.IsCollapsed("settings.alerts"));
        Assert.Equal([SettingId.AlertCpu], revealed);
    }

    [Fact]
    public void Reveal_LeavesEveryOtherCardFolded() {
        var viewModel = Create(new FakeStartupRegistration(enabled: false));
        viewModel.Collapse.Set("settings.keyboard", collapsed: true);

        viewModel.Reveal(SettingId.Theme);

        Assert.True(viewModel.Collapse.IsCollapsed("settings.keyboard"));
    }

    [Fact]
    public void Ctor_SeedsCollapseFromSettings() {
        var settings = AppSettings.Defaults with { CollapsedWidgets = "settings.keyboard" };

        var viewModel = Create(new FakeStartupRegistration(enabled: false), () => { }, settings);

        Assert.True(viewModel.Collapse.IsCollapsed("settings.keyboard"));
    }

    /// <summary>Seeding is a restore, not an edit — the shell must not save back what it just read.</summary>
    [Fact]
    public void Ctor_SeedingCollapse_RaisesNoChange() {
        var settings = AppSettings.Defaults with { CollapsedWidgets = "settings.keyboard" };
        var changes = 0;

        var viewModel = Create(new FakeStartupRegistration(enabled: false), () => { }, settings);
        viewModel.Changed += () => changes++;

        Assert.Equal(0, changes);
    }

    [Fact]
    public void Collapse_RaisesChangedSoTheShellPersists() {
        var viewModel = Create(new FakeStartupRegistration(enabled: false));
        var changes = 0;
        viewModel.Changed += () => changes++;

        viewModel.Collapse.Set("settings.alerts", collapsed: true);

        Assert.Equal(1, changes);
    }

    /// <summary>The tray toggle is shown disabled rather than removed where there is no tray to hide
    /// into, so the row still explains itself and still turns up in search.</summary>
    [Fact]
    public void CanUseTray_FollowsWhetherTheDesktopHasATray() =>
        Assert.Equal(TrayIntegration.HidesOnClose,
                     Create(new FakeStartupRegistration(enabled: false)).CanUseTray);

    /// <summary>Likewise the NVIDIA toggle, which is inert where the figure needs no helper tool: the
    /// sampler discards the write there, so an operable row would be a control that does nothing.</summary>
    [Fact]
    public void CanUseNvidiaMetrics_FollowsWhetherTheFigureNeedsAHelperTool() =>
        Assert.Equal(GpuMetricsSupport.NeedsHelperTool,
                     Create(new FakeStartupRegistration(enabled: false)).CanUseNvidiaMetrics);

    /// <summary>The shell applies the persisted settings to the service before it builds this page, so
    /// the helper does the same: the controls are seeded off the service, never off the raw file.</summary>
    private static (SettingsViewModel ViewModel, AccessibilityService Accessibility)
        CreateWithAccessibility(AppSettings? settings = null) {
        var samplers = new MetricSamplers(
            () => 0, () => new MemorySample(0, 0, 0, 0, 0), () => new NetworkSample(0, 0), () => "TestNIC");
        var metrics = new SystemMetricsService(samplers, () => new FakeUiTimer());
        var theme = new ThemeService();
        var accessibility = new AccessibilityService(theme);
        var resolved = settings ?? AppSettings.Defaults;

        accessibility.Apply(resolved);

        var viewModel = new SettingsViewModel(
            theme, accessibility, new NavigationViewModel(), metrics, resolved,
            new FakeStartupRegistration(enabled: false), new ShortcutBindings(), _ => "", () => "",
            () => { });

        return (viewModel, accessibility);
    }

    /// <summary>The controls hold a pending value: Settings sits inside the window's ScaleHost, so
    /// applying on every tick would rescale the slider out from under the pointer.</summary>
    [Fact]
    public void UiScalePercent_OnItsOwn_DoesNotReachTheService() {
        var (viewModel, accessibility) = CreateWithAccessibility();

        viewModel.UiScalePercent = 150;

        Assert.Equal(ScaleRange.DefaultPercent, accessibility.ScalePercent);
    }

    [Fact]
    public void ApplyScales_AfterADrag_ReachesTheServiceAndReportsOneChange() {
        var (viewModel, accessibility) = CreateWithAccessibility();
        var changes = 0;
        viewModel.Changed += () => changes++;

        viewModel.UiScalePercent = 150;
        viewModel.ApplyScales();

        Assert.Equal(150, accessibility.ScalePercent);
        Assert.Equal(1, changes);
    }

    /// <summary>A drag that ends where it started must not write the settings file.</summary>
    [Fact]
    public void ApplyScales_WithNothingMoved_ReportsNoChange() {
        var (viewModel, _) = CreateWithAccessibility();
        var changes = 0;
        viewModel.Changed += () => changes++;

        viewModel.ApplyScales();

        Assert.Equal(0, changes);
    }

    /// <summary>A typed number past the end of the range comes back inside it, in the service and in
    /// the controls that read the service back.</summary>
    [Fact]
    public void ApplyScales_APercentPastTheRange_IsClampedInBothPlaces() {
        var (viewModel, accessibility) = CreateWithAccessibility();

        viewModel.TextScalePercent = 500;
        viewModel.ApplyScales();

        Assert.Equal(ScaleRange.MaxPercent, accessibility.TextScalePercent);
        Assert.Equal(ScaleRange.MaxPercent, viewModel.TextScalePercent);
    }

    /// <summary>An off-step number settles onto a step, or the slider could not show what is in force.</summary>
    [Fact]
    public void ApplyScales_AnOffStepPercent_SettlesOntoAStep() {
        var (viewModel, accessibility) = CreateWithAccessibility();

        viewModel.UiScalePercent = 133;
        viewModel.ApplyScales();

        Assert.Equal(ScaleRange.Normalize(133), accessibility.ScalePercent);
        Assert.Equal(accessibility.ScalePercent, viewModel.UiScalePercent);
    }

    /// <summary>Both rows can hold a pending value at once, and applying one must not reflect the
    /// other row's old value back over it before it has been pushed.</summary>
    [Fact]
    public void ApplyScales_WithBothRowsPending_AppliesBoth() {
        var (viewModel, accessibility) = CreateWithAccessibility();

        viewModel.UiScalePercent = 150;
        viewModel.TextScalePercent = 130;
        viewModel.ApplyScales();

        Assert.Equal(150, accessibility.ScalePercent);
        Assert.Equal(130, accessibility.TextScalePercent);
    }

    /// <summary>The controls follow the service rather than the gesture, so a change made anywhere
    /// else — Restore defaults — moves them the same way.</summary>
    [Fact]
    public void RestoreDefaults_PutsBothControlsBackOnTheDefault() {
        var (viewModel, accessibility) = CreateWithAccessibility();
        viewModel.UiScalePercent = 200;
        viewModel.TextScalePercent = 200;
        viewModel.ApplyScales();
        Assert.Equal(200, accessibility.TextScalePercent);

        accessibility.RestoreDefaults();

        Assert.Equal(ScaleRange.DefaultPercent, viewModel.UiScalePercent);
        Assert.Equal(ScaleRange.DefaultPercent, viewModel.TextScalePercent);
    }

    /// <summary>The scales are reflected without a toggle's change hook, so a reset of only them must still raise Changed.</summary>
    [Fact]
    public void ResetAccessibility_AfterOnlyTheTextScaleMoved_ReportsAChange() {
        var (viewModel, accessibility) = CreateWithAccessibility();
        viewModel.TextScalePercent = 150;
        viewModel.ApplyScales();
        var changes = 0;
        viewModel.Changed += () => changes++;

        viewModel.ResetAccessibilityCommand.Execute(null);

        Assert.Equal(ScaleRange.DefaultPercent, accessibility.TextScalePercent);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void ResetAccessibility_AfterOnlyTheInterfaceScaleMoved_ReportsAChange() {
        var (viewModel, accessibility) = CreateWithAccessibility();
        viewModel.UiScalePercent = 150;
        viewModel.ApplyScales();
        var changes = 0;
        viewModel.Changed += () => changes++;

        viewModel.ResetAccessibilityCommand.Execute(null);

        Assert.Equal(ScaleRange.DefaultPercent, accessibility.ScalePercent);
        Assert.Equal(1, changes);
    }

    /// <summary>The color-vision segments are reflected through IsSelected, which raises nothing either.</summary>
    [Fact]
    public void ResetAccessibility_AfterOnlyTheColorVisionModeMoved_ReportsAChange() {
        var (viewModel, accessibility) = CreateWithAccessibility();
        viewModel.ColorVisionOptions[1].SelectCommand.Execute(null);
        Assert.Equal(ColorVisionMode.Deuteranopia, accessibility.ColorVision);
        var changes = 0;
        viewModel.Changed += () => changes++;

        viewModel.ResetAccessibilityCommand.Execute(null);

        Assert.Equal(ColorVisionMode.None, accessibility.ColorVision);
        Assert.Equal(1, changes);
    }

    /// <summary>A hand-edited settings file is normalized before the controls ever see it.</summary>
    [Fact]
    public void Ctor_SeedsTheControlsFromTheNormalizedValue() {
        var (viewModel, _) = CreateWithAccessibility(AppSettings.Defaults with { UiScalePercent = 133 });

        Assert.Equal(ScaleRange.Normalize(133), viewModel.UiScalePercent);
    }

    private sealed class FakeStartupRegistration(bool enabled) : IStartupRegistration {
        public List<bool> Writes { get; } = [];
        public bool IsEnabled() => enabled;
        public void SetEnabled(bool value) => Writes.Add(value);
    }
}
