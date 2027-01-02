# DashDetective — Source Map

A file-by-file map of `DashDetective/src/`: what each file is for and, where it matters, the trap it
exists to avoid. Most of the value here is the second kind — a note saying *why* something is done the
way it is, so a later change does not undo a fix.

Read this when you need to find or change a specific file. For the shape of the system — the layers,
the seams and how they fit — read [ARCHITECTURE.md](ARCHITECTURE.md) first; it is much shorter. The
rules that decide whether a change is *right* are in [AGENTS.md](../AGENTS.md).

Namespaces follow folders. Anything a second tab needs moves to `Shared`/`Services`; everything else
stays in its tab folder.

## Contents

- [Bootstrap](#bootstrap)
- [`src/Shared`](#srcshared)
- [`src/Shared/Charts`](#srcsharedcharts)
- [`src/Shared/Styles`](#srcsharedstyles)
- [`src/Shared/Layout`](#srcsharedlayout)
- [`src/Shared/Controls`](#srcsharedcontrols)
- [`src/Shared/Shortcuts`](#srcsharedshortcuts)
- [`src/Services/Settings`](#srcservicessettings)
- [`src/Services/Startup`](#srcservicesstartup)
- [`src/Services/Identity`](#srcservicesidentity)
- [`src/Services/Diagnostics`](#srcservicesdiagnostics)
- [`src/Services/Theming`](#srcservicestheming)
- [`src/Services/Accessibility`](#srcservicesaccessibility)
- [`src/Services/Notifications`](#srcservicesnotifications)
- [`src/Services/Links`](#srcserviceslinks)
- [`src/Services/Input`](#srcservicesinput)
- [`src/Services/Platform`](#srcservicesplatform)
- [`src/Services/SystemMetrics`](#srcservicessystemmetrics)
- [`src/Services/Network`](#srcservicesnetwork)
- [`src/Shell`](#srcshell)
- [`src/Shell/TrayNotice`](#srcshelltraynotice)
- [`src/Shell/Navigation`](#srcshellnavigation)
- [`src/Tabs/Dashboard`](#srctabsdashboard)
- [`src/Tabs/Toolkit`](#srctabstoolkit)
- [`src/Tabs/Settings`](#srctabssettings)
- [`src/Tabs/FileExplorer`](#srctabsfileexplorer)
- [`src/Tabs/Network`](#srctabsnetwork)
- [`src/Tabs/Hardware`](#srctabshardware)
- [`src/Tabs/Performance`](#srctabsperformance)
- [`src/Tabs/Storage`](#srctabsstorage)
- [`src/Tabs/Processes`](#srctabsprocesses)


## Bootstrap

```
/DashDetective
  Program.cs, App.axaml(.cs), app.manifest, Assets/   (bootstrap — project root)
  /src
```

`Assets/dashdetective.ico` is the app, window, tray and executable icon; the csproj's `ApplicationIcon`
stamps it into the exe. Its source, the mark and the wordmark as SVG, is `docs/brand/` — kept out of
`Assets/`, which is embedded whole.

## `src/Shared`

```
    /Shared                     (cross-cutting, feature-agnostic)
      ViewModelBase.cs
      ISelfScrollingPage.cs   (marker: a page that fills the viewport and scrolls its own panes, so
                               the shell must NOT wrap it in a scroll region — see File Explorer)
      IRefreshablePage.cs     (marker: a page the toolbar Refresh routes to; Refresh() re-reads its
                               data — Dashboard re-samples, File Explorer reloads the current folder)
      ILiveSamplingPage.cs    (marker: a page with live sampling the toolbar Live pill pauses/resumes;
                               MainWindowViewModel.ToggleLive routes SetLive() over every nav page)
      IActivatablePage.cs     (marker: a page that should only work while it is on screen.
                               MainWindowViewModel.UpdatePageActivity routes SetActive() over every nav
                               page — the current one when the window is visible, nothing otherwise, so
                               hiding to the tray idles the app rather than merely hiding it. The five
                               sampling pages implement it; Hardware/Toolkit/Settings/File Explorer own
                               no timer and do not)
      IReorderablePage.cs     (marker: a page whose widget order the user drags and the shell
                               persists. The page only holds the orders; the shell reads and writes
                               them. PLURAL on purpose — Performance reorders its rail and its stat
                               tiles separately, and the tiles keep one order per device kind)
      SavedOrder.cs           (one of those orders: the key it saves under, the ids, and a change
                               signal. Bound two-way to the panel that lays the strip out. An EMPTY
                               order is how the shell resets a page — see ReorderablePanel)
      WidgetCollapse.cs       (which of a page's widgets are folded shut, plus the id that moved. Held
                               off the panel, the same split SavedOrder makes, so the state survives a
                               restart and the page can reopen a card a search needs on screen. Load is
                               a RESTORE and deliberately raises nothing; Encode is order-stable, since
                               a set's iteration order would churn the debounced save)
      SamplingGate.cs         (composes ILiveSamplingPage's answer with IActivatablePage's into the one
                               a page's timers care about, so the five do not each hand-roll the pair.
                               STARTS live BUT NOT ACTIVE — this is what makes a tab that is never
                               opened cost nothing, and why page constructors must build their timers
                               STOPPED. Fires its callback only on a TRANSITION, so a re-selected tab or
                               a pill toggled off-screen cannot churn the timers)
      HardwareNameFormatter.cs (static: trims vendor/marketing decoration from CPU/GPU names for the
                                compact captions; shared by Dashboard + Performance. Distinct from
                                HardwareCatalog.Normalize — display trim, not a lookup key)
      CollectionReconciler.cs  (generic keyed diff of an ordered snapshot into an ObservableCollection —
                                drop/update/move/insert in place, no flicker; shared by the Network
                                connections table + the Processes list)
      EnumListCodec.cs         (a list of enum values as one persistable string, stored BY NAME so a
                                release that inserts a member cannot re-point a saved record. Reached by
                                the Processes column order and its collapsed sections)
      TrayIntegration.cs       (whether closing may hide to a tray icon rather than exit. WINDOWS ONLY:
                                stock GNOME runs no StatusNotifierItem host, and the setting is ON BY
                                DEFAULT, so honouring it there hides the window behind an icon that never
                                appears. Nothing can be asked at startup, and guessing wrong strands the
                                app — read by MainWindowViewModel.ShowInTray and the Settings toggle.
                                The FIRST hide additionally shows the tray notice — see /Shell/TrayNotice)
      AppInfo.cs               (product name + the entry assembly's informational version, so the
                                Settings footer reports the build it came from rather than a literal)
      Placeholders.cs          (the strings a surface shows with no real value: NoReading ("—"),
                                Unknown and the named Unknown* set. DISPLAY wording, NOT sentinels —
                                a reader still reports null/0 honestly and the consumer picks the
                                wording, because it differs (Processes wants "Unknown", Network
                                "PID 1234"))
      TextScaleWatch.cs        (a view's way to learn the text scale: watches the TextSizeCaption resource
                                and reports Caption / 12. For pixel minimums and layouts that must follow
                                the text; a view model cannot read a resource itself)
      OverlapGuard.cs          (refuses a second poll while one is in flight; three pages had
                                hand-rolled the same bool-and-finally. LAST-WRITE-LOSES on purpose,
                                which is right for a timer and wrong for user-driven work — File
                                Explorer's generation counter and Toolkit's AllowConcurrentExecutions
                                are different answers, not copies. UI-thread-affine, so not
                                thread-safe; NvidiaSmiReader locks instead because it is not)
      PathComparison.cs        (how to tell whether two strings name the same path — Windows folds
                                case, Linux does not. IDENTITY ONLY: sorting and filtering stay
                                OrdinalIgnoreCase everywhere, since those are presentation)
      SystemDrive.cs           (where the OS is installed, resolved once. TWO SHAPES because the
                                platforms name it differently: Letter for keying a volume record,
                                Root for anything that opens or measures it)
      DataRateFormatter.cs     (network rates by magnitude (kbps/Mbps/Gbps, decimal base to match
                                Task Manager). Callers showing related values on one axis pick a
                                single unit from the shared peak via UnitFor. Format/Split/SplitPair pick the
                                unit from the value AS DISPLAYED, so 999.6 Mbps reads 1.0 Gbps, and read
                                NaN as zero; UnitFor stays the raw magnitude rule)
      ByteRateFormatter.cs     (disk rates by magnitude (KB/s, MB/s, GB/s, binary base to match Task
                                Manager). The unit is picked from the value AS DISPLAYED, so 1023.6
                                KB/s reads "1.0 MB/s", never "1024 KB/s". The Processes Disk column
                                stays MB/s on purpose, as Task Manager's does)
      UptimeFormatter.cs       ("Nd Nh Nm" with leading zero units dropped)
      ClockFormat.cs           (24-hour / 12-hour, the persisted clock preference)
      TimeOfDayFormatter.cs    (on-screen wall-clock times under that preference, with or without seconds
                                (default with: the Toolkit log). DelayToNextTick is the time to the next
                                displayed change, so the toolbar clock's timer can sit on minute boundaries
                                when seconds are off (plus a 5 ms cushion so an early tick cannot repaint
                                the old value). Invariant on BOTH arms: the 12-hour one must say AM/PM
                                whatever the host locale designates, and the 24-hour one must not pick up
                                a locale's separator)
      FileSave.cs              (the ONE save-file flow: offer the formats, take a destination from the
                                native dialog, write what the chosen extension asked for. Replaced three
                                near-identical copies — toolbar Export, the two Settings buttons, the
                                Toolkit log — which is what made adding a format a three-place edit.
                                Content is rendered only after a destination is picked, and only in the
                                one format chosen, and BEFORE the file is opened, so a renderer bug cannot truncate the destination
                                (caught broadly, logged as an error, returns null; the I/O catch is
                                filtered to IOException/UnauthorizedAccessException). RETURNS the path it wrote, or null for a cancelled pick
                                or a failed write, so all four callers confirm from one value rather than
                                each deciding what counts as a success)
                                arms: the 12-hour one must say AM/PM rather than whatever the host
                                locale designates. Display only — export names, the report's
                                "Generated" line and the app log stay 24-hour so files stay sortable)
      MemorySpeed.cs           (which of Win32_PhysicalMemory's two speeds to show: the CONFIGURED
                                clock (what Task Manager shows), falling back to the rated one. Two
                                tabs read the same modules and used to describe a stick two ways)
      PointerDrag.cs           (the movement threshold before a press counts as a drag, so a click
                                never nudges anything. Shared by NavigationView + the widget board)
      RevealFlash.cs           (tints an element when something elsewhere jumps to it. Toggles the
                                class only; the fade is Border.revealFlash's transition)
      ThemeResources.cs        (brush/shadow/radius lookups for visuals built in code. Asks with the
                                element's ActualThemeVariant: FindResource returns null for every
                                palette brush, all of which live in a theme dictionary. Uses
                                TryFINDResource: TryGetResource reads only the element's own
                                dictionary, so the chart axis text sat at its 10px fallback at
                                every text size)
```

## `src/Shared/Charts`

```
      /Charts
        MetricHistory.cs        (THE rolling buffer type: a double[window] plus HOW MUCH OF IT IS REAL, and
                                 the canonical shift (left by one, append at the end) that MetricChannel
                                 used to hold. Every page's histories and MetricChannel's own are these —
                                 do not declare a bare double[]. The fill count is what lets Points() plot
                                 only the samples taken, so a trace enters at the right edge and grows
                                 leftward instead of drawing a zero-filled buffer as measured idle)
        SparklinePoints.cs      (renders a rolling metric history to a Sparkline "x,y" points string on a
                                 fixed 0–100 axis; percentage metrics pass valueMax 100, unbounded ones a
                                 rolling peak. The `filled` overload emits only the newest slots AT THEIR
                                 REAL INDICES — Sparkline takes its x scale from the data's own maximum, so
                                 that alone right-anchors a partial trace. Reached through
                                 MetricHistory.Points, which supplies the count)
        ChartScale.cs           (peak/headroom/floor auto-scaling for the network throughput axis —
                                 Peak / FitPeak / FitAxis; shared by Dashboard + Performance + Network.
                                 Takes ReadOnlySpan<double>, so callers pass MetricHistory.Values)
        ChartAxis.cs            (where a chart's axis text sits + what an auto-scaled axis says. Gutter /
                                 Footer RESERVE NOTHING when there are no labels, which is what keeps every
                                 unlabelled chart measuring as it did before axis text existed; PlotRect
                                 gives a reservation up rather than inverting on a control too small for it;
                                 GridLine snaps a grid line to the half-pixel AND clamps it inside the plot
                                 — an edge line drew half outside a chart that does not clip, bleeding into
                                 the padding of whatever hosted it; RateLabels builds the three value labels
                                 for a throughput axis; EndLabelsFit drops the newest time label where
                                 the two ends would overlap, and LoneLabelLeft keeps the one left inside
                                 the plot's right edge. Pure geometry: text is MEASURED by the control,
                                 which alone has the typeface, and COMPOSED here, which is what keeps the
                                 layout rules testable with no render backend). MinHeightForLabels is the
                                 floor Sparkline measures against so two end labels never overlap at large
                                 text; the style MinHeight alone is fixed pixels and does not grow)
        ChartStatus.cs          (the cold-start wording, one place for the four pages that show it. Clears
                                 as soon as a chart has TWO samples — enough to draw a line — not when the
                                 window finally fills: a trace growing in from the right already says data
                                 is arriving, and the label sits on the plot it would be describing)
```

## `src/Shared/Styles`

```
      /Styles
        Palette.axaml           (colour brushes; merged in App.axaml. Light/Dark live in
                                 ResourceDictionary.ThemeDictionaries, alongside a high-contrast
                                 dictionary for each keyed by {x:Static theming:AppVariants...}; accent +
                                 chart-series keys sit top-level and are swapped at runtime — see Theming
                                 below. The authored accent values are Blue's, for the frame before
                                 ThemeService runs, and AccentIdentityTests pins them against AccentTone.
                                 Accent is NOT a text brush: a Foreground takes AccentText, the one accent
                                 key that follows the theme — and the same is true of every other colour
                                 that draws both a mark and a word: Chart*Text, Status*Text and
                                 BlueText/OrangeText/GreenText are the text halves and
                                 YellowGraphic/GreenGraphic the mark halves, authored per theme while the
                                 16% tint keeps the authored hue. SemanticBrushes mirrors both sets for
                                 the catalogues that hand a brush straight to a view. The LIGHT text ramp is spaced
                                 on CIE L*, not on opacity — equal alpha steps are not equal perceptual
                                 steps, and the ramp built from them had nowhere to lift its bottom two
                                 rungs into. TrackOff carries a STATE so it clears 3:1, and ThumbOff moves
                                 with it: a dark track under the old near-black knob passed every contrast
                                 check while reading as a filled dot. Hairline/RowLine sit at a stated
                                 floor BELOW 3:1 on purpose and ChartGrid a step lighter than both;
                                 PaletteLineTests pins the floor, the ceiling and the order. The light
                                 ramp is authored DARKER than contrast alone asks for — small antialiased
                                 text renders about twice as light as its token — and ChartAxisText gives
                                 axis labels, the smallest text in the app, their own rung on light while
                                 the other three variants keep exactly what TextSubtle drew. The high-contrast tables author only their DIFFERENCES and inherit
                                 the rest. Their chart grid deliberately does NOT strengthen with the
                                 other lines: at that weight it outshouts the trace drawn over it.
                                 Console* (the ping/DNS/execution-log inset) is per theme too; its light
                                 hues are measured against the gray inset, not white, and a theme key is
                                 never {StaticResource} — ThemeResourceBindingTests fails the build on one)
        SharedStyles.axaml      (REDUCE MOTION: the reveal flash's transition is undone here because it
                                 is declared here; the nav bar's and the Processes pulse's live in their
                                 own files, since a local style outranks an app-level one. The selector
                                 is :is(Window) — a bare "Window" matches the exact type, not MainWindow.
                                 ACCESSIBLE NAMES: one rule points a Button's
                                 AutomationProperties.Name at its tooltip, because an icon-only button
                                 otherwise reports its content's type name — "Avalonia.Controls.Border"
                                 for every nav item. A local Name in markup still wins.
                                 SCROLLBARS: AllowAutoHide is pinned off, which lays content BESIDE the bar,
                                 not under it. TreeView and ListBox are pinned separately — each template
                                 binds the flag, which outranks the ScrollViewer rule. The pins live HERE
                                 and not in the view that owns the control: ScrollViewerInsetTests matches
                                 the selector in this file exactly.
                                 HEADER HIERARCHY: shellTitle (the toolbar's page name, 18 Bold) and
                                 panelTitle (a widget's heading, 13.5 SemiBold) sit side by side so the
                                 rank is set once. shellTitle is the shell's alone and is kept out of
                                 src/Tabs; HeaderHierarchyTests pins the gap and the toolbar's lack of
                                 local setters, which would outrank the class.
                                 Also the reusable class styles: card, panel, seg, toggle, buttons,
                                 paneSplitter, revealFlash (the cross-tab reveal tint + its fade),
                                 tileLabel/tileValue, card.selectable, swatch (a colour chip with a
                                 selection ring, promoted from Settings), modalClose (a modal card's ×,
                                 promoted from the Help overlay), both once the accent picker wanted
                                 them, and modalCard (centered + a 24 margin that bounds a modal card
                                 inside its window; the card sets MaxWidth/MaxHeight, never a Width.
                                 ModalCardTests pins it on every *Overlay.axaml)…)
        Dimensions.axaml        (layout tokens: spacing, insets, radii, control heights. Theme-invariant,
                                 so always {StaticResource} — EXCEPT the runtime-swapped block at the
                                 bottom: UiScale, PopupFontSize and the TextSize* ladder, which
                                 ThemeService rewrites and which are therefore the only
                                 {DynamicResource} entries in this file. The values authored here are
                                 the unscaled defaults, seen at design time and in the moment before the
                                 first apply. TEXT SCALE: the ladder is every font size in the app,
                                 TextScale.BaseSizes mirrors it, and a test fails on any authored
                                 FontSize literal. A token with no call site should not exist — the
                                 ladder is the one authorized sweep, see AGENTS.md. The ladder's values
                                 were rebalanced once (~1.12, rounded to 0.5) after measuring against
                                 File Explorer; they must stay strictly increasing, which a test pins.
                                 ICON SIZES: IconSize (an icon that identifies something or fills a
                                 chrome button) and IconSizeSmall (inside a row button, a field or a
                                 tinted tile). The nav geometries are authored on an 18x18 grid whose ink
                                 fills ~78%, so a site must take Stretch="Uniform" — with "None" the box
                                 grows and the ink does not, which is how an icon "resized" and did not
                                 change. The Caret* set is the exception: it is authored 8x5 and stays
                                 Stretch="None", or Uniform blows it up to fill the box.
                                 ScrollGutter is the gap between a scroller's content and its bar, set as
                                 the content's Margin (or a ListBox/TreeView's Padding, which its template
                                 applies as the presenter's Margin). Never ScrollViewer Padding: the scroll
                                 extent leaves it out. ScrollViewerInsetTests pins both)
        Widgets.axaml           (the WidgetPanel and WidgetTable templates — TemplateBinding throughout,
                                 and the :collapsed rules. The header row is a
                                 JustifiedWrapPanel, so HeaderContent drops to its own line rather than
                                 being squeezed away, around a DockPanel for the chevron and a WrapPanel
                                 for title and lead, so the lead drops to its own line too. A Grid of
                                 Auto columns measures unbounded and cut a long title at the edge. The chevron is a FoldButton (a Button
                                 exposing ExpandCollapse), not a ToggleButton: Fluent's checked/pressed states would all need undoing,
                                 and Button.bare already strips the chrome. Its hit target is the
                                 Processes table's Button.chev idiom — stretched, with a NEGATIVE vertical
                                 margin bleeding over the panel's padding, since Button.bare zeroes
                                 MinHeight and a MinHeight instead would make every folding card taller. The glyph is set from the
                                 pseudo-class rather than a converter, which keeps it out of Icons —
                                 touching Icons at all throws without a render backend, so a test could
                                 not reach the rule. WidgetPanel.highlighted tints the surface while
                                 RevealFlash holds the class — with no fade, since a Background
                                 transition here would also animate every widget through a theme switch.
                                 which is what satisfies compiled bindings without an x:DataType)
        WindowChrome.axaml      (AppWindowDecorations: the ControlTheme for Avalonia 12's
                                 WindowDrawnDecorations, i.e. the caption buttons of a window that draws its
                                 own title bar. Merged in App.axaml and set as the window's
                                 WindowDecorationsTheme. It REPLACES Fluent's, which has no high-contrast
                                 colors and paints a second title of its own over the window content. Three
                                 things in it are load-bearing and pinned by WindowChromeThemeTests: each
                                 button's PART_ name (Avalonia wires minimize/maximize/close by it), each
                                 button's ElementRole (Avalonia answers WM_NCHITTEST with HTMINBUTTON /
                                 HTMAXBUTTON / HTCLOSE by it — the maximize role is what brings up the
                                 Windows 11 snap flyout), and the sizes taken from TitleBarRules by
                                 x:Static. Each button surface has a non-null Background, or only the
                                 glyph's stroke would be hit. The restore glyph's visibility is styled in
                                 BOTH states: a local IsVisible would outrank the :maximized rule)
```

## `src/Shared/Layout`

```
      /Layout
        WidgetBoard.cs          (a page's widgets as one flow: packs rows to fit, caps each widget's width
                                 so surplus buys a column, and drags by the header to reorder.
                                 PackWidth is a minimum that yields to a narrower page; its handler
                                 invalidates the board itself, since AffectsParentMeasure would stop
                                 at an item's presenter. A
                                 ReorderablePanel, so all it owns is the packing and the grip rule.
                                 Children may be generated: it reads a child's slot properties and its
                                 grip THROUGH the presenter an ItemsControl wraps around the item, since
                                 that is where the markup authored them)
        ReorderDrag.cs          (drag-to-reorder for any panel that can say where its children are:
                                 pointer, threshold, cursor, previewed order and drop hint. The drag
                                 cursor is set HERE, not in Widgets.axaml: a style cannot tell whether a
                                 panel is in a board, and one that could not advertised a drag on three
                                 tabs that have none. A dragged item is anchored to the pointer and
                                 frozen at its pickup size — offsetting it from its previewed slot threw
                                 it a whole column sideways the moment a reorder committed. The drop
                                 target goes through DropTarget, snapshotted as the drag begins; reading
                                 the panel's live slots instead is the flicker loop. Press/MoveTo are
                                 the pointer handlers' bodies, internal so ReorderDragTests can drive a
                                 real board through re-layouts and catch a revert to live slots.
                                 A PENDING press is dropped on Detach and on a move with no button held:
                                 a double click on a Dashboard card leaves the page mid-press, and the
                                 first move back would otherwise pick the card up. A panel that sets
                                 ConfineDrag has its held item clamped inside itself (WidgetBoardLayout.
                                 Confine) — the Dashboard card row)
        DropTarget.cs           (which slot a drag takes, against the slots FROZEN when it began, with
                                 hysteresis: the target changes only once the dragged box's center is
                                 Hysteresis (0.2) of the smaller slot past the boundary. The live layout
                                 includes the preview, so moving the item shifted the slots under a
                                 still pointer and flipped the answer back — a narrow widget held over a
                                 wide one is over the wide one's slot in BOTH orders. Relative, not a
                                 DIP constant, so it holds at every interface size)
        ReorderablePanel.cs     (KEYBOARD REORDERING: TryMoveFocused runs the same Begin/Preview/Commit
                                 a drag does, so both persist through one path. It also makes every
                                 item it lays out a tab stop — a card is usually a plain Border, and
                                 Focusable in the view does not work, only this does — EXCEPT a
                                 generated item whose root is already a focusable control (a Dashboard
                                 card's link, a Performance rail button), which would otherwise be two
                                 stops with the first doing nothing
                                 the half of reordering both panels share: the saved order and its
                                 re-entrancy guard, the previewed order, the children on screen and
                                 where their slots were arranged. A base class rather than a helper
                                 each panel forwards to — the forwarding would have been most of what
                                 they shared, and Order would have had to become an attached property
                                 to live anywhere else. Layout vocabulary stays with the panels. An EMPTY
                                 Order is a reset, not "nothing saved": it routes to ChildOrder.Reset, and
                                 it deliberately does not write Order back, so the two-way binding cannot
                                 echo the reset into the page that asked for it.
                                 PIXEL SNAP: Placed snaps every slot to whole pixels before arranging, and
                                 SnappedWidth gives both panels the same width to MEASURE at. Without it a
                                 fractional slot ended a pixel past the panel and a clipping ancestor cut
                                 the card's right border off — work item 89.
                                 MOTION: Placed slides a child whose slot moved ONLY while a drag
                                 re-packs, and eases the dropped item in from ReorderDrag.TakeSettle's
                                 let-go box. A resize, a keyboard move, a cancelled drag and Reduce motion
                                 (the window's reduceMotion class) all land at once; MotionReduced and
                                 Clock are the test seams)
        ReorderSlides.cs        (the motion of a drag, Avalonia-free: each moved item eases (out-cubic,
                                 180 ms) from where it was drawn to its new slot, as an offset the panel
                                 applies as a RENDER transform, so layout and the frozen drop slots never
                                 see it. A second move mid-slide carries the current offset in, so an
                                 item re-targeted while moving continues rather than jumping)
        PixelSnap.cs            (the snap itself, Avalonia-free: each edge to its nearest pixel, half UP
                                 so a moved span keeps its length; a span snapped under its child's
                                 MinWidth grows to it away from the panel's edge, with the minimum
                                 counted in pixels exactly as the framework's clamp counts it; the length is
                                 kept 1e-4 px short so the framework's round-up cannot add a pixel by a
                                 floating-point error. The tests mirror Avalonia's arrange rounding)
        KeyValuePanel.cs        (InfoRow's two texts. A key wraps once it passes the width the value
                                 leaves, and the value is guaranteed up to 40 % of the row (KeyCap);
                                 at half, one-word keys split mid-word at 200 % text. A Grid's Auto
                                 column cannot say this: it pushed the value out of the card)
        IReorderablePanel.cs    (what ReorderDrag needs of a panel: its items, their arranged boxes and
                                 row ends (SlotRects / SlotRowEnds — raw geometry, not a SlotAt, so the
                                 drag can snapshot it), what a handle is, and the previewed order.
                                 Reorder is always a permutation of the panel's own index list — a
                                 panel that reordered Children instead would re-enter its layout and,
                                 under an ItemsControl, fight the generator)
        WidgetBoardLayout.cs    (its arithmetic + SlotAt + DragRect — no Avalonia types, so it tests
                                 without layout. SlotAt is what a drag TAKES, not a gap it is inserted
                                 into: the row whose band holds the point, then the slot in that row it
                                 sits over. The gap reading could not express dragging straight down —
                                 x never changes, so which side of a slot's middle the drag sat on could
                                 not move it into the row below, and it landed one slot short, which in
                                 two columns is the slot up and to the right)
        DragDropHint.cs         (the accent band a drag draws where the thing will land, in the window's
                                 OverlayLayer. Shared by the nav bar's drag-to-dock and the board's
                                 drag-to-reorder; the board cannot host it as a child, which would
                                 re-enter its own layout. ShowFrom maps the whole box and its rounding,
                                 not just the origin: the overlay sits outside the ScaleHost, so a box
                                 moved by its origin alone kept its 100 % size)
        WidgetOrders.cs         (per-page order codec; the resolver that survives a widget being added,
                                 removed or renamed now lives in OrderResolver.cs, which this delegates
                                 to — the Processes columns want the same semantics)
        OrderResolver.cs        (that resolver, knowing only ids: drop what is gone, keep what is new
                                 beside the neighbours its author put it next to)
        ChildOrder.cs           (the permutation both reorderable panels share: settled order, previewed
                                 order, and the mapping from a drop index — which counts only what is on
                                 screen — into an order that holds every child. No Avalonia types, so it
                                 tests without a layout pass. Reset() is the way back to the declared
                                 order, and it needs its own method because neither neighbour can do it:
                                 ApplySaved is a deliberate no-op on an empty save, and Sync early-returns
                                 whenever the child count is unchanged, which is every reset.
                                 Sync(ids) — what ReorderablePanel calls — ALSO REBUILDS WHEN THE SAME
                                 COUNT CARRIES DIFFERENT IDS: one GPU's tiles swapped for another's of equal
                                 length kept the old permutation and applied it to the wrong tiles.
                                 A CHILD WITH NO ID IS A FIXED POINT in Move: it never moves and nothing
                                 crosses it, as ApplySaved already ranked it. That is what keeps a
                                 Dashboard chart out of the card row's place, and a keyboard move that
                                 falls through from the row's last card from moving the row itself)
        Reorder.cs              (the attached IsGrip mark for the one element inside an item a drag may
                                 start from; OwnsItsOwnGesture, the one list of controls that take clicks
                                 of their own, which a drag and a widget header's double-tap both refuse;
                                 plus how a panel names a child: an id attached in markup, else the
                                 control's own, else its item view model's where the children are
                                 generated. The attached one is for a tile written out by hand, which
                                 is the only kind that cannot name itself)
        JustifiedWrapPanel.cs   (the widget header's row: a justified WrapPanel that asks only for its
                                 children's width. The stock one asks for all it is offered, which
                                 stretched the content-sized Settings column)
        UniformFlowPanel.cs     (equal-width columns that wrap rather than shrink past MinItemWidth.
                                 With DragGrip set it also drags to reorder, through the same ReorderDrag
                                 a board uses — its children are usually generated, so the order is
                                 re-applied every time the generator rebuilds them. Every child but the
                                 dragged one (arranged at its pickup size) is ARRANGED at its row's height, so a child that stretches vertically
                                 shares a bottom edge with its row-mates — give a card no Height and no
                                 VerticalAlignment="Top" if it should, as the Hardware cards do)
        FlowLayout, GridColumns, TableColumns, WeightedRowLayout
```

## `src/Shared/Controls`

```
      /Controls
        BrandMark.axaml(.cs)           (the app mark, filled AccentDeep; the ONLY place it is drawn.
                                        Its Data is docs/brand/dashdetective-mark.svg verbatim on a
                                        64-unit Canvas, which keeps the asset's margin. Not in Icons:
                                        that static initializer needs a render backend, and
                                        BrandMarkTests compares the markup to the SVG headless)
        ChartLegend.axaml(.cs)         (a chart's key: up to two series, each a swatch beside its name.
                                        Pattern2 swaps both swatches for line marks — solid and dashed —
                                        mirroring Sparkline.PatternSecondSeries, so the key shows the
                                        same distinction the chart makes rather than repeating the
                                        color. Its dash array is in multiples of StrokeThickness, which
                                        is why the numbers differ from the chart's for the same rhythm)
        ScaleHost.cs                   (a LayoutTransformControl that scales its content by Scale: the
                                        content is MEASURED at the reduced size and RENDERED enlarged, so
                                        text and chrome grow together and no view has to know its own font
                                        size — which is why no authored FontSize needed changing.
                                        ONE IS NEEDED PER VISUAL ROOT: a popup, a flyout and a
                                        second window are each their own tree and inherit nothing from the
                                        shell's. Fluent templates the tooltip and context-menu presenters,
                                        so those two cannot host one and follow the scale by type size
                                        instead — see PopupFontSize in Styles above)
        FoldButton                     (the WidgetPanel fold chevron; exposes ExpandCollapse to UI Automation)
        WidgetPanel, WidgetTable
                                       (WidgetPanel is one widget: surface, header row, body. Title /
                                        Subtitle / HeaderLead / HeaderContent / WidgetId. A surviving
                                        Border Classes="panel" is a SURFACE, not a widget.
                                        Hand it a WidgetCollapse and it grows a header chevron; the
                                        STORE IS THE OPT-IN, so a page cannot offer the affordance
                                        without giving the state somewhere to live. It also folds on a
                                        DOUBLE-TAP of the header, gated on the same store, refusing a tap
                                        that started on anything Reorder.OwnsItsOwnGesture claims — on the
                                        chevron the two Clicks have already toggled twice and a third
                                        would land inverted. Folding hides the
                                        BODY, never the panel — hiding the panel would drop it out of a
                                        board's visible children and change what a drop index means.
                                        WidgetTable is a table's chrome: header above a scrolling body,
                                        one gutter for both. Columns and sorting stay at the call site)
        WheelScrolling.cs, WheelStep.cs
                                       (the wheel step, attached to every ScrollViewer by the app-level
                                        style in SharedStyles. Avalonia's own step is a HARDCODED 50 px
                                        with no property to change it — a little over half what the rest
                                        of the desktop moves. WheelStep turns the OS's lines-per-notch
                                        setting into a distance; WheelScrolling applies it. It EXTENDS the
                                        toolkit's scroll rather than replacing it: the presenter's handler
                                        is a class handler on a descendant and always runs first, so
                                        chaining, which nested surface acts, and the clamping stay the
                                        toolkit's. A surface the toolkit did NOT move is left alone —
                                        that is what an inner list at its end looks like, and stepping it
                                        anyway would break the hand-off to the page)
        ToolTipTracking.cs
                                       (moves an open tooltip with the cursor while the pointer stays
                                        over its owner, attached to every top level by the app-level
                                        style. Avalonia places a tip at the pointer ONCE and offers no way
                                        to move it, but re-reads the pointer whenever an open tip's offset
                                        changes, so each move toggles the owner's offset by a sub-pixel
                                        Nudge and restores it exactly on close. A move that lands ON the
                                        tip arrives in the tip's own window, so the owner is found through
                                        the tip's Popup and the tip shifted by the pointer's distance from
                                        its anchor. It never dismisses: closing on leave, and after a
                                        layout change under a still pointer, are the framework's)
        TitleBar.axaml(.cs), TitleBarRules.cs, WindowChrome.cs
                                       (the custom window title bar. WindowChrome.Custom is set on a
                                        Window and is the ONE place the platform is decided: it extends
                                        into the title bar on Windows only, and not under a Windows
                                        contrast theme — re-decided on ColorValuesChanged, so the OS
                                        caption comes back in the user's contrast colors. It also honors
                                        SC_CLOSE (taskbar close, thumbnail ×, Alt+F4) through a
                                        Win32Properties WndProc hook, since Avalonia greys Close in the
                                        system menu and Windows then ignores the command; an Alt+F4 key
                                        handler backs it up. TitleBar is the strip itself, placed at the top of a
                                        window's content: its Border carries ElementRole=TitleBar, which is
                                        what makes Avalonia answer HTCAPTION so WINDOWS owns drag, snap and
                                        double-click — never a BeginMoveDrag. It follows the window it sits
                                        in, not a view model, and hides itself whenever that window is not
                                        extended. It must sit OUTSIDE the ScaleHost: the caption buttons are
                                        drawn at the OS's scale. Its height is the window's
                                        WindowDecorationMargin.Top (plus OffScreenMargin.Top), as a
                                        MinHeight so a larger text size grows the bar instead of clipping.
                                        TitleBarRules holds the pure part — the platform decision, the
                                        geometry, and the Windows 11 caption metrics the theme reads)
        AlertBell.axaml(.cs)           (one resource's alert switch as a bell, bound to a shared AlertSwitch:
                                        filled when on, outlined and struck through when off, so the state
                                        is in the shape. HIDES ITSELF when Switch is null — hiding only the
                                        inner button left a zero-size child a panel's Spacing still counted.
                                        A ToggleButton
                                        with its Fluent template replaced, and its accessible name set HERE
                                        from the tooltip, since the app-wide tooltip-as-name rule matches the
                                        exact type Button. Its tooltip shows while disabled, the state that
                                        most needs explaining — the master switch off)
        CollapsedWidgets.cs            (the codec for which widgets are folded, beside the thing it
                                        encodes as WidgetOrders is. By id, never by index: a page that
                                        gains or loses a widget must not silently fold a different one)
        SearchField.axaml(.cs), FieldWidth.cs, GhostCompletionBox.axaml(.cs)
                                       (the app's search / filter field — magnifier, input, clear × — drawn
                                        by the toolbar search, the Processes filter and the Toolkit
                                        filter. It TAKES THE ROOM ITS CONTAINER OFFERS and never measures
                                        its text (FieldWidth.Desired, from a MeasureOverride), so a longer
                                        term, a ghost completion or the clear × appearing cannot move its
                                        edges — a call site sets MinWidth/MaxWidth, not Width. An unbounded
                                        container offers infinity and the measured content is the only
                                        answer left there, which is why the Toolkit's WrapPanel call site
                                        carries an explicit Width. TextSize is a FONT SIZE UNDER ANOTHER
                                        NAME: it is defaulted from the TextSize ladder on the control's
                                        own root tag and bound to it at every call site, because a literal
                                        is a size the Text size setting cannot reach — the font-size-
                                        literal scan covers it for that reason. The input is always a
                                        GhostCompletionBox, which draws the rest of a suggestion after the
                                        caret for Tab to accept and consumes Tab only when one was
                                        actually accepted, so a field with no suggestions still tabs on)
        Sparkline, StatCard, ChartLegend, InfoRow
                                       (reusable widgets; StatCard.Selectable is opt-in and adds the
                                        shared card.selectable hover for a card that is also a click
                                        target — the click itself belongs to the call site, which wraps
                                        the card in a button. Sparkline auto-fits to its data
                                        by default, or set YMin/YMax for a fixed axis —
                                        StatCard forwards YMin/YMax to its inner sparkline.
                                        Fixed-axis mode also supports an optional second series
                                        (Points2/Stroke2) + gradient area fill (Fill), used by the
                                        Network throughput panel for download+upload on one scale,
                                        a background lattice (ShowGrid), and OPT-IN AXIS FURNITURE:
                                        AxisMaxLabel/AxisMidLabel/AxisMinLabel down the left,
                                        AxisStartLabel/AxisEndLabel along the bottom, and StatusText
                                        over the plot. Each reserves room ONLY when set, so adding
                                        them to one chart cannot resize another. Render works against
                                        a plot Rect from ChartAxis and draws the grid + labels BEFORE
                                        the has-enough-points bail-out, so an empty chart still states
                                        its scale. All of this is fixed-range mode only.
                                        ChartLegend is a chart's key: up to two series, each a swatch
                                        in its own colour beside its name; an entry with no label takes
                                        no room, so the same control serves a single-series chart.
                                        InfoRow is a key/value row; long values wrap to multiple
                                        lines (flush-right) instead of clipping — see SharedStyles infoVal.
                                        KeyValueGap separates key and value, as in ExpandablePathRow;
                                        without it a long key touched a value that wrapped.
                                        Its two texts sit in a KeyValuePanel (Shared/Layout), so a
                                        long key wraps instead of pushing its value out of the card.
                                        Its Mono and Flush variants back the Network tab's IP config)
```

## `src/Shared/Shortcuts`

```
      /Shortcuts
        ShortcutId.cs           (every keyboard action. NavigateTab1..9 MUST STAY CONTIGUOUS —
                                 HandleGlobal maps them to nav positions by subtracting NavigateTab1)
        ShortcutScope.cs        (Global, Search, or the tab that owns the shortcut)
        Shortcut.cs             (one entry: gestures, Help copy, scope, whether it survives a focused
                                 text box, whether Help lists it, and for a global entry whether it
                                 catches a press the current tab declined)
        ShortcutGroup.cs        (one headed block of shortcuts, as Help renders them)
        IShortcutTarget.cs      (a page opts in with Scope + HandleShortcut, so no per-page shell wiring)
        ShortcutCatalog.cs      (the SHIPPED DEFAULTS, one static table, plus the pure table-taking
                                 TryResolve/Resolve/GroupForHelp. Invariant: neither an action nor a gesture
                                 bound twice WITHIN one scope — one id may serve several scopes, which is
                                 how "/" focuses both the Processes and Toolkit filters. A tab binding
                                 SHADOWS a global one on the same gesture; Resolve offers the global one
                                 second only when it is marked CatchesFallThrough, and the listener runs
                                 the first that acts. Only Back is marked, which is how File Explorer's
                                 Alt+Left reaches page Back at the start of its folder trail. OPT-IN on
                                 purpose: a user rebinding another global action onto a tab's gesture
                                 keeps the old shadowing)
        ShortcutBindings.cs     (the bindings ACTUALLY IN FORCE: those defaults with the user's rebinds
                                 applied. Resolution and Help grouping live here because both have to see
                                 what the user chose; the catalog's helpers do the work, so neither
                                 exists twice. A rebind replaces ALL of a shortcut's default gestures, so
                                 rebinding Refresh leaves neither F5 nor Ctrl+R firing it. A clash is
                                 refused only WITHIN one scope — Alt+Up is legally both Processes sort
                                 and File Explorer up, since only one tab is ever current. KeysFor gives a
                                 binding's live display string, for a tooltip that names its key)
        GestureFormatter.cs     (a KeyGesture as Help spells it. Only REBOUND entries use it — a default
                                 keeps its hand-written copy, which says things a formatter cannot
                                 ("Ctrl+1 … Ctrl+9" covers nine bindings in one row). Also owns
                                 IsModifierKey: a binding of "Ctrl" alone would fire on touch)
        ShortcutOverrideCodec.cs
                                (the rebinds as one opaque string for AppSettings, the WidgetOrders
                                 shape. Ids, keys and modifiers BY NAME, so inserting an enum member
                                 cannot silently rebind someone's keyboard — a numeric or undefined value is
                                 refused, since Enum.TryParse would take it; an unreadable entry is
                                 skipped, leaving that shortcut on its default)
```
## `src/Services/Settings`

```
      /Settings
        AppSettings.cs          (immutable persisted-preferences record + Defaults; schemaVersion field.
                                 GraphColorsName replaced the "AccentName" key WITHOUT a schema bump — a
                                 bump resets every setting. LegacyAccentName reads the old key, is never
                                 written (WhenWritingNull, and capture leaves it null), and
                                 EffectiveGraphColorsName falls back to it. The accent is AccentColor
                                 (#rrggbb, null = Blue) for exactly that reason: "AccentName" in an old file
                                 means graph colors, and must never be read as an accent)
        SettingsStore.cs        (load-on-start soft-fail to defaults; debounced atomic save to
                                (Load MERGES the file over AppSettings.Defaults key by key — LOAD-BEARING,
                                 not belt-and-braces. Deserializing directly discards every non-default
                                 initializer the file omits: the source generator treats a record's init
                                 properties as constructor parameters, builds the object from one args
                                 array, and fills absent slots with default(T). That silently loaded
                                 ShowInTray as false, and every alert threshold as 0 — which is OFF)
                                 %AppData%/DashDetective/settings.json; Flush on shutdown. Pure
                                 persistence — knows no view-models; the composition root applies/observes)
        SettingsJsonContext.cs  (System.Text.Json source-gen context for AppSettings; string enums)
```

## `src/Services/Startup`

```
      /Startup
        IStartupRegistration.cs (the seam + ForCurrentPlatform(); see Provider seams below)
        WindowsStartupRegistration.cs
                                (HKCU …\Run add/remove for "Launch at startup"; Microsoft.Win32.Registry,
                                 soft-failing. IsEnabled ALSO reads Explorer\StartupApproved\Run: Task
                                 Manager disables an app by writing THAT and leaving Run alone, so the
                                 toggle read On for an app that would not start; turning it on deletes a
                                 disabled flag. The registry sits behind IStartupRunStore so the logic
                                 runs on every CI leg; only the parameterless ctor carries
                                 [SupportedOSPlatform]. Holds UnsupportedStartupRegistration too — reports
                                 "not enabled" and ignores writes off Windows)
        StartupApproval.cs      (pure decode of that value: first byte, low bit set = disabled; 02/06
                                 enabled, 03/07 disabled; no value = enabled)
        LinuxStartupRegistration.cs
                                (the XDG counterpart: ~/.config/autostart/DashDetective.desktop, honouring
                                 XDG_CONFIG_HOME when it is absolute. IsEnabled READS THE FILE, not just
                                 its existence — the spec disables an entry with Hidden=true, and some
                                 desktop tools write that instead of deleting; GNOME writes
                                 X-GNOME-Autostart-enabled=false, which counts as disabled too)
        DesktopEntry.cs         (the .desktop body as pure statics. Exec is QUOTED and its four reserved
                                 characters escaped, "%" doubled and a backslash written four times and the other escapes doubled (the
                                 string-level escape runs first): unquoted, a path under /home/My User/ parses as two
                                 arguments and launches the wrong thing)
```

## `src/Services/Identity`

```
      /Identity
        CurrentUserProvider.cs  (the interactive user's login name, initials badge and whether the ACCOUNT is
                                 an administrator — not whether the process is elevated: UAC gives an
                                 administrator's apps a filtered token where the Administrators group is
                                 deny-only, so a bare IsInRole read everyone as "Standard User"; the
                                 DenyOnlySid claim finds it. Linux: root, or a sudo/wheel/admin group.
                                 Read once. Every source degrades independently — a denied token
                                 read reports the neutral "User" rather than guessing "Standard User",
                                 which would be a near-miss)
        IUserPictureProvider.cs (the seam + ForCurrentPlatform(); see Provider seams below. Returns the
                                 file's ENCODED bytes, not a decoded image, so it holds no UI type and is
                                 testable without a render backend)
        WindowsUserPictureProvider.cs
                                (the account picture: the AccountPicture\Users\{SID} registry index
                                 first, since that is what Windows itself maintains, then the tiles in
                                 %PUBLIC%\AccountPictures\{SID} for a stale or missing index. Tries 448
                                 downward, NOT the 1080 Windows also stores — the avatar is 32–64px. Holds
                                 UnsupportedUserPictureProvider too. Reads only; nothing here writes)
        LinuxUserPictureProvider.cs
                                (~/.face, then ~/.face.icon, then the AccountsService icon cached per user
                                 name. HOME FIRST because AccountsService holds a display-manager copy
                                 that can be older than what the user last set)
        UserPictureFile.cs      (the read both arms share: an 8 MB cap and one soft-fail, so a picture
                                 found through the registry and one at ~/.face obey identical rules)
```

## `src/Services/Diagnostics`

```
      /Diagnostics
        Log.cs                  (minimal soft-failing logger → Debug output + a per-day rolling file in
                                 %LocalAppData%/DashDetective/logs; never throws. The sampler / provider /
                                 MetricChannel catch blocks route through Log.Warn, and Program.cs hooks
                                 AppDomain.UnhandledException + TaskScheduler.UnobservedTaskException →
                                 Log.Error. No logging packages)
        FailureStreak.cs        (true only for the first failure of an unbroken run, so a polling loop logs a
                                 repeating failure once per streak; the alert watcher's GPU and disk reads use it)
        DiagnosticsReport.cs    (the report as DATA — sections of key/value rows — rather than as text.
                                 It used to be built by string concatenation split across the shell and
                                 the Dashboard, which is why there was only ever one format)
        DiagnosticsFormat.cs    (the export formats + what each saves as, and the one place a report is
                                 rendered into one. FromFileName reads the format off the CHOSEN NAME:
                                 Avalonia does not report which picker filter was used, and a typed
                                 extension should beat a selected one)
        ReportFormatters.cs     (text / Markdown / HTML / CSV renderers. The TEXT one is pinned byte for
                                 byte by a test — a saved report and a new one still have to diff
                                 cleanly. Each escapes what its own syntax reserves, which is not
                                 hypothetical: every DNS list holds a comma and a machine name is
                                 user-controlled text. Markdown also turns a newline into <br> (a raw
                                 one ends the table row — the Toolkit log's multi-line output) and
                                 entity-escapes "<" so a "<DIR>" is not read as a tag. EXEMPT from the
                                 palette-ownership rule, since an exported page is a browser document
                                 with no access to the theme)
        DiagnosticsJsonContext.cs
                                (source-gen context for the JSON export, like SettingsJsonContext — it
                                 is what keeps the trimming/AOT gate clean)
```

## `src/Services/Theming`

```
      /Theming
        ThemeService.cs         (single seam that applies theme + accent + GRAPH COLORS + CONTRAST to Application at
                                 runtime. ApplyContrast picks a ThemeVariant rather than writing keys, for
                                 the reason in AppVariants below; under "System" it resolves which scheme
                                 the OS is showing via PlatformSettings and re-applies on
                                 ColorValuesChanged, since resolving System itself is what takes
                                 Avalonia's automatic switch out of the picture. Plain System re-applies
                                 there too (FollowsOsFlip, only on a real scheme change): Avalonia's own
                                 switch never reaches the per-theme top-level keys written here. Also
                                 the brush seam for a page that assigns colours in code rather than through
                                 {DynamicResource} — BrushFor(ChartSeries), cached per palette, plus a
                                 SeriesChanged event so that page can re-resolve. Only the Performance tab
                                 needs it; everything else binds the resource keys. ApplyGraphColors
                                 writes the series ONLY and ApplyAccent the accent ONLY — CurrentAccent is
                                 reinstalled on a theme change for its text pair, never a graph colors
                                 choice)
        AppTheme.cs             (enum: System / Light / Dark)
        GraphColors.cs          (the Settings "Graph colors" choices: a name and the hue ChartPalette.Derive
                                 re-hues the series from. null is the authored Default. Find() resolves a
                                 persisted name, unknown → Default. Charts only — nothing accent reads it.
                                 Its hex literals put it in PaletteOwnershipTests' allowed list)
        AccentPreset.cs         (record: one accent's Identity, its graphic Shades and per-theme Text pair.
                                 Blue is Default and the ONLY authored accent; FromIdentity names any other
                                 colour Custom and drops alpha. Hex / FromHex / TryParseHex are the
                                 persisted form — #rrggbb or #rgb, '#' optional, no names or alpha, always
                                 saved as #rrggbb; unreadable → Default. The graphic shades are the same in both
                                 themes; only Text(dark) differs. No longer derives the chart palette)
        AccentTone.cs           (the rule those shades follow, stated once: hue and saturation never vary.
                                 An identity on the Fill rung (Blue) takes the rungs EXACTLY — Step's half-L*
                                 band is what keeps it byte-identical. A custom identity keeps each shade's
                                 L* DISTANCE instead. OnAccent is 14 L*, else 98, else black/white (one
                                 always clears AA); hover moves AWAY from it; dark text lifts to 58 L*,
                                 light darkens to Tone.LightText; a hover past black or white steps the
                                 other way (Reachable), or it would clamp onto the fill and vanish)
        AccentResources.cs      (the accent key list and what goes in each. ThemeService writes it to the
                                 application, the Settings preview to its own subtree — one list, so a key
                                 added to Palette.axaml cannot stay blue in one and not the other;
                                 AccentResourcesTests pins it against the palette's top-level keys)
        AccentGuard.cs          (whether a fill all but vanishes on a theme: under 1.5:1 against any of that
                                 theme's surfaces. WARNS, never corrects — correcting the fill would change
                                 the colour chosen. Its surfaces mirror Palette.axaml, pinned by
                                 AccentGuardTests, which is why it is in PaletteOwnershipTests' allowed list)
        Tone.cs                 (the lightness maths itself: Lightness, WithLightness, CompositedLightness,
                                 and the two shared rungs — LightText 48 L* for anything read, LightGraphic
                                 61 L* for a trace. Contrast on white depends only on luminance and L* is a
                                 function of luminance, so ONE number serves every hue at a rung. Both
                                 helpers DARKEN ONLY: a colour already below the rung is handed back
                                 untouched, which is what keeps ColorVision's searched tables out of reach
                                 — re-lightening one would undo its separation, and light's margin is 21.5
                                 against a bar of 20. WithLightness snaps when asked for a colour's own
                                 lightness: the HSL round-trip is lossy by an 8-bit step, and half an L* is
                                 finer than a channel can express. CompositedLightness weighs a ramp rung,
                                 which is an opacity over a surface rather than a colour — read as the
                                 brush's own colour every rung would weigh the same. Pure colour maths over
                                 Avalonia.Media value types, so it is unit-testable like ChartPalette)
        ColorVision.cs          (the color-blind-safe tables: status and chart series, per MODE and per
                                 THEME. Per-theme is not a nicety — a color must clear 3:1 on its
                                 background before its hue matters, and one set doing that on both
                                 near-black and white leaves too narrow a lightness band to separate five
                                 categories (measured: 11-16, against a bar of 20). The hues are
                                 Okabe-Ito and the assignments were SEARCHED against a dichromacy
                                 simulation; every hand-picked attempt failed. Its hex literals are why it
                                 is in PaletteOwnershipTests' allowed list)
        SemanticBrushes.cs      (the fixed semantic colors as brushes, for code that cannot reach
                                 {StaticResource}. The STATUS brushes are mutable and each is its OWN
                                 instance: Apply() re-points them for a color-vision mode, and because
                                 SolidColorBrush.Color is a styled property every consumer repaints with
                                 no event and no service threaded through it. Aliasing them back onto the
                                 fixed hues beside them — which is how they started — would drag the
                                 file-type glyphs and the icon tints along with them. Status*Text and the
                                 fixed hues' *Text / *Graphic pairs are mutable for the same reason, but
                                 move on the THEME rather than on a color-vision mode: ApplyHues() takes
                                 only the theme, since a fixed hue is paired with a shape and a label and
                                 so does not follow a mode. The plain hues and the *Soft tints stay
                                 authored — a 16% tint needs neither rung)
        AppVariants.cs          (the app's own ThemeVariants: HighContrastDark / HighContrastLight, each
                                 INHERITING from the plain variant it thickens so only the differences
                                 need authoring. High contrast has to be a variant because a key inside
                                 ResourceDictionary.ThemeDictionaries CANNOT be shadowed by writing the
                                 same key into Application.Resources — the theme lookup wins and the write
                                 is silently ignored. That is why the accent and chart series, which are
                                 top-level keys, can be swapped that way and the surfaces cannot)
        ChartPalette.cs         (THE source of every chart series colour, for the default look and for each
                                 graph colors hue, plus the ChartSeries enum and the ChartSeriesColors record.
                                 A hue ROTATES the palette rather than flattening it: the hue is the
                                 CPU (and net-down) series, and every other series keeps its own saturation
                                 and lightness while its hue turns by the same offset from the default
                                 blue. The Blue choice reproduces Default exactly, which
                                 is what makes the blue swatch and the "Default" swatch agree. Pure HSL
                                 maths over Avalonia.Media value types — no render backend, so it is
                                 unit-testable)
```

## `src/Services/Accessibility`

```
      /Accessibility
        AccessibilityService.cs (the state behind Settings -> Accessibility, and the one place it is
                                 applied. Writes NOTHING to Application itself — appearance goes through
                                 ThemeService, which stays the only writer. It exists so the card's options
                                 have a single owner: that is what "Restore defaults" resets, and what the
                                 shell reads to size its window minimum. Re-applying the current value is
                                 deliberate — startup has to push it through either way — but only a real
                                 change raises Changed, or every launch would report one and persist)
        ScaleRange.cs           (the range BOTH scales offer — 80 to 200% in 5% steps — and the arithmetic
                                 over it, pure so it is testable without a layout pass and shared so the
                                 interface size and the text size cannot drift into offering different
                                 things. Normalize() CLAMPS and then rounds onto a step: the settings file
                                 is hand-editable and 0 would collapse the window rather than degrade, and
                                 the slider and the % field both have to be able to show the stored value
                                 exactly. It replaced a snap-to-ladder, which is what a five-segment
                                 control needed instead. Factor() is taken from the normalized value, so
                                 what is in force and what is on screen cannot disagree)
        UiScale.cs              (what the interface size means beyond its range: the tooltip and
                                 context-menu type size, which those two carry themselves because Fluent
                                 templates their presenters and neither can host a ScaleHost.
                                 BasePopupFontSize is a C# mirror of Dimensions.axaml's PopupFontSize, as
                                 SemanticBrushes mirrors Palette.axaml, and a test pins the two together)
        TextScale.cs            (every authored type size the text scale scales, keyed by resource
                                 name. Rebalanced once against File Explorer — every step ~1.12 bigger,
                                 rounded to 0.5, body 12.5 -> 14 — and strictly increasing, since rounding
                                 is how two steps merge onto one value. Mirrors the TextSize* defaults in
                                 Dimensions.axaml, pinned both ways by a test)
```

## `src/Services/Notifications`

```
      /Notifications
        NoticeService.cs        (the ONE place a completed action says so: Show puts a message up, an
                                 IUiTimer takes it down again after Duration, Dismiss is the early exit.
                                 A second Show REPLACES rather than queues — the newer message is the one
                                 matching the click the user just made, and a queue reports actions out of
                                 step with the clicks that caused them. Expiry is on the IUiTimer seam and
                                 not DispatcherTimer.RunOnce, which no headless test can drive. The shell
                                 subscribes and draws the banner; Settings and Toolkit only raise)
        Notices.cs              (the confirmation copy, in one file — the SettingCatalog reasoning: four
                                 call sites announce a saved export and the wording has to be one string)
```

## `src/Services/Links`

```
      /Links
        IWebLinkOpener.cs       (seam over opening a web address in the default browser; never throws, so
                                 a refused or failed launch reports false. NO PLATFORM ARMS and no
                                 Unsupported twin — UseShellExecute reaches the shell on Windows and
                                 xdg-open on Linux, so the implementation is portable and keeps its plain
                                 name)
        WebLinkOpener.cs        (the real one. https ONLY, the same rule as ToolkitRunner: the shell acts
                                 on any scheme it has an association for, so a caller's typo must not
                                 become an arbitrary launch. Soft-fails through Log.Warn — a service logs,
                                 a view model does not. The Action<string> ctor is the test seam, so the
                                 guard is provable without a browser existing)
```

## `src/Services/Input`

```
    /Input
      IWheelScrollLines.cs           (seam: how far the OS asks one wheel notch to scroll. -1 is its
                                      "one screen at a time", 0 its "do not scroll", null "cannot tell" —
                                      the three cases WheelStep reads)
      WindowsWheelScrollLines.cs     (SPI_GETWHEELSCROLLLINES, read per notch rather than cached: the
                                      Mouse control panel can change it under a running app and the call
                                      costs nothing. The annotation is on the CONSTRUCTOR so Interpret
                                      stays covered on the Linux leg. Unsupported* sits at the bottom of
                                      the file — Linux keeps this in each desktop environment's own
                                      store, so there is nothing single to read and no Linux arm to write)
```

## `src/Services/Platform`

```
      /Platform
        /Linux
          IProcFileSystem.cs    (the /proc + /sys read seam, also used for /etc/os-release and
                                 /etc/group — Exists/ReadAllText/ReadAllLines/
                                 ListDirectory/ResolveLink, all never-throwing and empty-on-miss.
                                 Infrastructure, not a provider seam, so it sits in its own Services
                                 folder like IUiTimer. ProcFileSystem is the real one; the tests' fake
                                 is what makes every Linux provider testable from a Windows box.
                                 See "/proc access" below for the Path.Combine rule)
          ProcFileSystem.cs
          ProcStatParser.cs     (/proc/stat cpu-line format knowledge, shared by the aggregate and
                                 per-core samplers: label + busy/total jiffies, read by index with a
                                 length check. steal counts as busy; guest/guest_nice are excluded
                                 because the kernel already folds them into user/nice)
          ProcMeminfoParser.cs  (/proc/meminfo format knowledge, shared by the memory sampler and the
                                 system-counters provider: "Key: value kB" → a byte-valued lookup. The
                                 kB unit is KIBIbytes, so suffixed values scale by 1024 (saturating);
                                 unitless values are counts and stay verbatim. Absent key → 0)
          ProcCpuinfoParser.cs  (/proc/cpuinfo format knowledge, shared by CpuFacts and the frequency
                                 sampler: one key/value block per logical processor, split on blank
                                 lines. Keys are trimmed around the colon — the file separates them
                                 with a VARYING number of tabs, so a fixed-column split passes a
                                 hand-written fixture and fails on a real machine. Keys are prose, so
                                 lookups are OrdinalIgnoreCase. Absent key → "")
          CpuFacts.cs           (the derivation on top of ProcCpuinfoParser, shared by the Dashboard's
                                 CPU tile and the Hardware tab's Processor card so the two cannot
                                 disagree: name, physical/logical cores, base clock. Physical cores =
                                 distinct (physical id, core id) PAIRS — block count over-reports on a
                                 hyperthreaded chip and core id alone merges sockets. Base clock (what
                                 WMI's MaxClockSpeed means on Windows) is intel_pstate's base_frequency
                                 (kHz), else acpi_cppc/nominal_freq (MHz — amd-pstate's nominal; 0 = not
                                 implemented), else the model name's "@ 3.60GHz", each the highest across
                                 cores (cpu0 can be an E-core), else 0 so the Processor card takes the
                                 datasheet. cpuinfo_max_freq IS NEVER USED: under intel_pstate/amd-pstate
                                 it is the turbo ceiling and read "5.3 / 5.3 GHz". Nor cpu MHz, the
                                 instantaneous clock (an idle 800 MHz under a scaling governor). Reports ""
                                 and 0 honestly; each consumer applies its own placeholder.
                                 L3CacheKilobytes is a separate static, not a field — only the Hardware
                                 card has a row for it. Sysfs writes that size SUFFIXED ("8192K", "16M"),
                                 never as bytes. It SUMS THE DISTINCT L3 INSTANCES OF cpu0'S PACKAGE, not
                                 cpu0's alone: each CCD of a chiplet part has its own L3, so a 5900X read
                                 32 MB against WMI's 64 MB. Instances are told apart by cache id, else
                                 shared_cpu_list, else counted once; other packages are left out, as WMI's
                                 first processor row does)
          ProcPids.cs           (the live PIDs, from /proc's all-digit entries. A shared DERIVATION, not a
                                 parser: the Performance tab's process count and the Processes tab's full
                                 walk both start here, so what counts as a process is decided once. Empty
                                 means the listing failed, never that the machine is idle)
          ProcPidStatParser.cs  (/proc/[pid]/stat format knowledge — NOT ProcStatParser, which is the
                                 machine-wide /proc/stat. Yields comm, state char, parent PID, utime+stime
                                 and num_threads, so one open covers most of a process row. THE comm FIELD
                                 IS PARENTHESISED AND MAY HOLD SPACES AND PARENTHESES — "(Web Content)",
                                 "(a (b) c)" — so it splits on the LAST ')'. A whole-line Split(' ') lands
                                 on the wrong token for every field after the name, and does it for exactly
                                 the processes users care about. Read by index behind an 18-token minimum;
                                 anything shorter is a torn read and the process is skipped)
          ProcPidStatusParser.cs
                                (/proc/[pid]/status, for the two fields stat cannot supply: the real uid and
                                 VmRSS. PPid, Threads and State are in this file too and are DELIBERATELY
                                 NOT read — stat is already open, and one number should have one source.
                                 The Uid line carries FOUR values (real, effective, saved-set, filesystem)
                                 and only the first is the owner. An unknown uid is null, NOT 0: 0 is root,
                                 and a denied read must never promote a user process into the System group.
                                 A missing VmRSS is 0 bytes — a kernel thread has no address space, and
                                 requiring the field would drop every kworker from the list. ParseGroups
                                 reads the Groups line for the current user's role, separately from Parse,
                                 which stops early on the per-process hot path)
          ProcPidIoParser.cs    (/proc/[pid]/io, for the Disk column. rchar + wchar, NOT read_bytes +
                                 write_bytes: the Windows column is ReadTransferCount + WriteTransferCount,
                                 which counts bytes through the syscall layer including cache, and rchar/
                                 wchar are that same measurement. Mode 0400 — readable for your own
                                 processes, denied for root's and other users', which is a blank rate)
          ProcCgroupParser.cs   (/proc/[pid]/cgroup, the input to LinuxProcessClassifier. Every line is
                                 hierarchy-ID:controllers:path and the unified v2 hierarchy is the one with
                                 ID 0 AND AN EMPTY CONTROLLER LIST — a hybrid v1/v2 host lists a dozen v1
                                 controllers alongside it, so taking the first or last line yields a v1
                                 path. Leaf() splits the last segment, which two classifier rules match on.
                                 A v1-only host has no unified line at all and yields "")
          ProcMountsParser.cs   (/proc/mounts format knowledge, used by LinuxVolumeProvider: space-separated
                                 device / mountpoint / fstype, read by index with a length check. The device
                                 and mount-point fields are OCTAL-ESCAPED (\040 = space, \134 = backslash),
                                 because the separator is a space — read raw, a literal "\040" shows up in
                                 the Partitions table for most removable media. A malformed escape is left
                                 as written. UnescapeUdev handles the DIFFERENT \xNN hex convention the
                                 /dev/disk/by-label symlink names use for the same job)
          ProcDiskstatsParser.cs
                                (/proc/diskstats format knowledge, used by the throughput sampler. Keyed by
                                 the PACKED major:minor of columns 1-2 — the same identity SysBlockFacts
                                 derives, which is what lets an independently-ticking sampler agree with the
                                 drive cards. Read by index behind a 14-FIELD MINIMUM: the row grew to 18
                                 fields in 4.18 (discards) and 20 in 5.5 (flushes), so only the first
                                 fourteen may be assumed. Sectors are 512 bytes, as in /sys/block/*/size)
          SysBlockFacts.cs      (the /sys/block derivation, shared by the Storage tab's drive cards, its
                                 Partitions table and the Hardware tab's Storage Devices card — the CpuFacts
                                 shape applied to disks. THE JOIN KEY FOR THE WHOLE STORAGE SURFACE is
                                 Pack(major, minor) = (major << 20) | minor, read from /sys/block/*/dev:
                                 PhysicalDiskInfo, VolumeInfo and DiskThroughputSample are all keyed by an
                                 int disk number that Windows gets from the OS, and Linux has no such
                                 number, so three independently-sampled providers derive one from the
                                 kernel's own device identity. A positional index would drift the moment a
                                 USB drive is plugged in mid-run. FILTERS loop*/ram*/zram*/sr* — a stock
                                 Ubuntu GNOME install has ~25 snap loop devices and without this the Storage
                                 tab is unusable. dm-*/md* are RESOLVED, NOT DROPPED: anything with a
                                 slaves/ entry is followed (to a depth cap, for LUKS-over-LVM) to the disk
                                 backing it, so an LVM root still lands on a real card. Partition→disk needs
                                 no symlink resolution — the kernel nests partitions inside their disk and
                                 prefixes them with its name. size is in 512-BYTE SECTORS regardless of the
                                 drive's physical sector size. DiskNumbers() is the cheap half, for the
                                 sampler, which runs every tick and only needs to tell a disk from a
                                 partition; DiskNumberOf() is the single-read name→number path, for a
                                 caller that already knows the device name — WHOLE DEVICES ONLY, since a
                                 partition's dev file carries the partition's number)
          DrmCardFacts.cs       (the /sys/class/drm derivation, shared by the adapter enumeration, the
                                 utilisation sampler, the sensor reader and the Hardware Graphics card —
                                 the CpuFacts shape applied to GPUs. THE JOIN KEY FOR THE WHOLE GPU SURFACE
                                 is Key = the card's PCI ADDRESS, standing in for a DXGI LUID: the inventory
                                 keeps only adapters the enumeration AND the sampler both report, so two
                                 readers deriving keys separately means no GPU card at all, silently.
                                 COUNTS cardN ONLY — /sys/class/drm mixes cards with renderD* nodes and one
                                 entry per connector (card0-DP-1), and counting those turns one GPU into
                                 four. SKIPS a node with no PCI vendor: no ids, no name, nothing to show.
                                 PCI id files carry an 0x PREFIX that NumberStyles.HexNumber REJECTS — miss
                                 the strip and every id reads 0. IsSoftware flags ONLY simpledrm/vkms: unlike
                                 DXGI's flag, a paravirtualised GPU IS the VM's real display adapter and
                                 hiding it leaves the VM with no GPU card at all. Bundled vendor table +
                                 driver name gives "AMD amdgpu (1002:73df)", degrading to raw hex. GttBytes
                                 (amdgpu's mem_info_gtt_total, the shared pool) is NULL, not 0, when absent:
                                 a driver that publishes no GTT is not a zero-sized pool, and it matches
                                 GpuAdapter's nullable shared total. DriverVersion is the module's own
                                 driver/module/version, "" for an in-tree driver like amdgpu — never the
                                 kernel release; shared by the Hardware card and the GPU details.
                                 ReadNamed() IS THE SECOND ENTRY POINT — same walk plus one pci.ids scan,
                                 so AdapterName becomes the product name — the bracketed part of the entry
                                 only (MarketingName: "GeForce RTX 3060", not "GA106 [...]"). ONLY the
                                 two readers that DISPLAY a name call it (graphics card, adapter
                                 enumeration); the per-tick utilisation and sensor readers keep plain
                                 Read and pay nothing)
          PciIdDatabase.cs      (the system pci.ids table — what lspci reads, from hwdata/pciutils. EXISTS
                                 BECAUSE THE KERNEL IDENTIFIES HARDWARE BUT DOES NOT NAME IT: sysfs gives
                                 ids, the spec catalog keys on model tokens, so without this the Graphics
                                 card's CUDA/boost/bus rows are blank on Linux and filled on Windows from
                                 the identical lookup. KEEPS ONLY THE IDS ASKED FOR, never the whole table —
                                 the file is ~1.5 MB and a machine has one or two adapters. INDENT IS THE
                                 FORMAT: vendor at column 0, device one TAB in, subsystem two — and hex
                                 parsing ALLOWS LEADING WHITESPACE, so the two-tab guard is load-bearing,
                                 not decorative. STOPS AT THE "C xx" DEVICE-CLASS SECTION or class codes
                                 read as vendor ids. Absent file → Empty → every caller keeps its own name.
                                 Reads via IProcFileSystem though /usr/share is not a pseudo-file: the
                                 contract fits, and a second seam would buy only a second fake)
          ProcNetParser.cs      (/proc/net/{tcp,tcp6,udp,udp6} format knowledge, used by
                                 LinuxConnectionsInterop. ONE parser for all four files: they share the ten
                                 leading columns (sl, local, remote, st, queues, timer, retrnsmt, uid,
                                 timeout, inode), so only the trailer differs. ADDRESSES ARE HEX 32-BIT
                                 WORDS IN HOST BYTE ORDER, NOT NETWORK ORDER — 0100007F is 127.0.0.1, and
                                 an IPv6 address is FOUR such words reversed INDEPENDENTLY; reversing all
                                 sixteen bytes instead puts a ::ffff: marker at the wrong end and yields a
                                 plausible but wrong global address. Ports sit in the same field and must
                                 NOT be swapped. State passes through as the KERNEL's code — translation is
                                 the interop's job. The sl header survives a column count (twelve fields)
                                 and is dropped by failing to decode as an address)
          SocketInodeMap.cs     (socket inode → owning PID by walking /proc/[pid]/fd for socket:[N] — the
                                 only rootless attribution, since /proc/net names an inode and never a PID.
                                 STATEFUL AND CACHED on purpose: the walk is a readlink per descriptor
                                 across every process and the connections table polls at 2.5 s, so it only
                                 walks when asked about an unseen inode. AN INODE A WALK COULD NOT FIND IS
                                 REMEMBERED AS UNATTRIBUTABLE until a new inode forces the next walk:
                                 another user's socket can never be found, and without that every poll
                                 walked twice for it (once for TCP, once for UDP). The set is rebuilt from
                                 inodes asked since the previous walk's call, so a walk one protocol
                                 triggers keeps the other's. A SHARED SOCKET RESOLVES TO THE
                                 LOWEST PID, not the first one walked — /proc listing order is unspecified,
                                 and the row's identity key carries the PID, so an unstable choice would
                                 break the UI's keyed diff. Reads the inode by locating the socket:[ marker
                                 ANYWHERE in the link target, because ResolveLink returns a full path
                                 (/proc/1/fd/socket:[N]) rather than the bare target. An unlistable fd
                                 directory is the natural other-user filter, at one call per process)
          ProcPidName.cs        (the cmdline→comm name derivation, shared by the Processes tab and the
                                 Network tab's connection owners — the CpuFacts shape applied to names, so
                                 the same process cannot read systemd-resolved on one tab and the 15-char
                                 truncated systemd-resolve on the other. cmdline holds NUL-separated args,
                                 so argv[0] ends at the first NUL. A TITLE WRITTEN OVER argv FALLS BACK TO
                                 comm: sshd's "sshd: user@pts/0" and Chromium's space-joined renderer line
                                 have no path, and their last '/' segment reads "0" or a flag value. Judged
                                 by shape — a space, nothing after the NULs, and a basename that is not
                                 comm (or a 15-char comm's prefix) — because a space alone is a legal path
                                 ("/opt/My App/run"). Reports "" for a process that names
                                 itself nowhere, because the consumers' placeholders differ — Processes
                                 wants "Unknown", Network wants "PID 1234". No .exe is appended)
          IVolumeCapacityReader.cs
                                (a mounted filesystem's total/free bytes by mount point, over DriveInfo —
                                 the managed statvfs. A seam of its own beside IProcFileSystem for the same
                                 reason: /proc/mounts carries no sizes and statvfs is not a pseudo-file, so
                                 without it LinuxVolumeProvider could not be tested until someone ran the
                                 VM. Free is TotalFreeSpace, not AvailableFreeSpace — only that makes the
                                 cards' used figure agree with df, and it is what the WMI arm's
                                 SizeRemaining means)
          OsReleaseParser.cs    (/etc/os-release format knowledge: KEY=value into a lookup. The file is
                                 a shell fragment, so the same body mixes quoted and bare values — one
                                 MATCHED pair of surrounding quotes is stripped and an unbalanced one is
                                 left alone. Splits on the first = only. Absent key → "")
          EtcGroupParser.cs     (/etc/group: name → gid only. The member list is NOT used — it omits each
                                 user's primary group — so membership comes from /proc/self/status)
          DmiIdReader.cs        (the one-line files under /sys/class/dmi/id, shared by the Dashboard's
                                 System Information panel and the Hardware tab's Motherboard card.
                                 EXPOSES ONLY THE WORLD-READABLE KEYS as named properties —
                                 product_uuid, board_serial and product_serial are mode 0400 and are
                                 deliberately not offered, so no caller can depend on a value that
                                 silently reads "" for every non-root user. Carries Join (the DMI
                                 counterpart to WmiRead.Join) and Year, which reads SMBIOS's MM/DD/YYYY
                                 from the END — the opposite side from WmiRead.DmtfYear's yyyymmdd)
        /Windows
          VideoControllers.cs   (the Win32_VideoController rows — PCI-bus adapters only — shared by the
                                 Hardware tab's Graphics cards and the Performance tab's GPU details, so
                                 both show one driver version per adapter. Transparent like WmiRead.ForEach;
                                 each caller keeps its own soft-fail. LocationInformation reads the device's
                                 Enum registry key, readable without admin. pci.sys STORES IT AS A RESOURCE
                                 REFERENCE, "@System32\drivers\pci.sys,#65536;PCI bus %1, …;(1,0,0)", so
                                 it is parsed by PciLocation, never shown raw)
```

## `src/Services/SystemMetrics`

```
      /SystemMetrics
        IProcessorFrequencySampler.cs (seam + ForCurrentPlatform() + the ProcessorClockSample record,
                                 which carries EITHER a ratio or an absolute clock — Windows PDH reports
                                 % of base clock, Linux reports MHz directly and has no dependable base
                                 to divide by. Page-local to the Performance tab's CPU Speed tile)
        WindowsProcessorFrequencySampler.cs
                                (live CPU current-clock ratio via PDH
                                 \Processor Information(_Total)\% Processor Performance — × the WMI base
                                 clock, like Task Manager. NOT the % Processor Utility counter, which is
                                 utilisation, not clock speed. Holds UnsupportedProcessorFrequencySampler)
        LinuxProcessorFrequencySampler.cs
                                (cpufreq scaling_cur_freq averaged over the online cores, falling back to
                                 /proc/cpuinfo's cpu MHz — which is what a VM usually has, since cpufreq
                                 is typically absent under VirtualBox)
        ILogicalProcessorSampler.cs (seam + ForCurrentPlatform() + the LogicalProcessorSample record;
                                 per-logical-processor % for the Performance tab's CPU "Detailed" view)
        WindowsLogicalProcessorSampler.cs
                                (per-core % via the PDH \Processor Information(*)\% Processor Utility
                                 array, _Total roll-ups dropped. Holds UnsupportedLogicalProcessorSampler)
        LinuxLogicalProcessorSampler.cs
                                (per-core % from /proc/stat's cpu0..cpuN. /proc/stat lists ONLINE cpus
                                 only, so state is keyed by core number and a core appearing mid-run
                                 reports 0 until it has an interval — never its since-boot average)
        ICpuSampler.cs          (seam over the total-CPU readers + UnsupportedCpuSampler)
        CpuUsageSampler.cs      (live total CPU %; its public ctor is the ONE place the CPU reader's
                                 platform is chosen — LinuxCpuSampler, else the PDH-then-GetSystemTimes
                                 chain on Windows, else Unsupported)
        LinuxCpuSampler.cs      (total CPU % from /proc/stat's aggregate line. STATEFUL — holds the
                                 previous jiffy snapshot, so it must not go into HardwareProviders)
        IMemoryUsageSampler.cs  (seam + ForCurrentPlatform() + the MemorySample record; live RAM % +
                                 used/total + the commit pair, feeding the shared Memory metric)
        WindowsMemoryUsageSampler.cs
                                (GlobalMemoryStatusEx. Latches inert in Sample() rather than a ctor, since
                                 there is no query to stand up. A failed call on a working sampler throws, so the
                                 placeholder can show. Holds UnsupportedMemoryUsageSampler)
        LinuxMemoryUsageSampler.cs
                                (/proc/meminfo; used = MemTotal − MemAvailable, the closest analogue to
                                 the Windows load figure and what `free -h` calls available. Falls back to
                                 MemFree + Cached + Buffers on pre-3.14 kernels. Committed_AS/CommitLimit
                                 pass through UNCLAMPED — overcommit legitimately exceeds the limit)
        ISystemPerformanceProvider.cs
                                (seam + ForCurrentPlatform() + the SystemPerformanceSample record: file
                                 cache + process/thread/handle totals, shared by the Performance tab's CPU
                                 and Memory panes. EVERY member is nullable — a platform with no analogue
                                 reports null, which the tiles render "—")
        WindowsSystemPerformanceProvider.cs
                                (psapi GetPerformanceInfo — all four figures from one call, no PDH counter
                                 and no per-tick process enumeration. Holds
                                 UnsupportedSystemPerformanceProvider)
        LinuxSystemPerformanceProvider.cs
                                (cache = Cached + SReclaimable; threads = /proc/loadavg's nr_threads (the
                                 DENOMINATOR of field 4 — it is threads, not processes); processes =
                                 /proc's numeric entries, one listing and no per-PID opens. HANDLES ARE
                                 PERMANENTLY "—": a Windows handle covers events, threads and registry keys
                                 too, so /proc/sys/fs/file-nr would mean something else under the label)
        IGpuUsageSampler.cs     (seam: SampleAdapters() only. ITS KEYS MUST MATCH IGpuAdapterProvider'S —
                                 DeviceInventory intersects the two, so an arm that derives the adapter key
                                 differently from its enumeration counterpart yields NO GPU AT ALL rather
                                 than a wrong one, with every individual reading still looking fine. Also
                                 carries NvidiaMetricsEnabled as a DEFAULT interface member (get => false),
                                 so only the one arm with a spawn-costing source pays for the setting)
        WindowsGpuUsageSampler.cs
                                (live GPU % via PDH GPU Engine counters; owns a PDH query handle.
                                 SampleAdapters() = per-physical-GPU split keyed by adapter LUID token, and
                                 the whole surface: the combined Sample()/SampleEngines() pair the multi-GPU
                                 split replaced has been removed. Page-local per tab — the Dashboard cards +
                                 Performance rows each own one. TWO MORE COUNTERS on the same PDH query,
                                 \GPU Adapter Memory(*)\Dedicated Usage and \Shared Usage, fill
                                 GpuAdapterSample.DedicatedUsedBytes / SharedUsedBytes from the same collect;
                                 if either fails to add, utilization still samples and that usage stays null)
        GpuMemoryUsage.cs       (pure half of those counters, one parser for both: luid_..._phys_N
                                 instances → bytes per LUID token (summed across phys, parsed with
                                 GpuEngineInstance.TryParseLuid so it joins the inventory key), and Join()
                                 of both maps onto the engine samples. These sums ARE Task Manager's
                                 dedicated and shared figures — no other arithmetic. A memory-only LUID is
                                 dropped — the inventory keys GPUs off the engine counter — and a missing
                                 reading stays null, never 0)
        GpuEngineInstance.cs    (parses one \GPU Engine(*) instance name into pid (optional) / luid / phys /
                                 eng / type. phys + eng NAME THE ENGINE; the type only labels it — one
                                 adapter carries several engines of a type (six Copy on an RTX 3060). The
                                 LUID is re-formatted through GpuAdapter.FormatLuidToken so it joins the
                                 inventory. Pure, so it runs on every CI leg. THE ONE PARSER: the
                                 Processes tab's ProcessGpuSampler reads the same names through it)
        GpuEngineLoad.cs        (Task Manager's rule over those instances: an engine's load = the SUM of its
                                 process instances, clamped; adapter = busiest engine; a type = its busiest
                                 engine; a process = its busiest engine. SAME-TYPE ENGINES ARE NEVER SUMMED —
                                 keying by type inflated Copy past any one engine's load. ByProcess is
                                 the Processes tab's GPU column, so a row and the adapter total it sits
                                 under cannot follow different rules)
        LinuxGpuUsageSampler.cs (amdgpu gpu_busy_percent per card, keyed by the shared DrmCardFacts.Key.
                                 EVERY ADAPTER IS REPORTED, with a NULL Overall where the driver publishes
                                 no figure — omitting one would delete its card entirely, and a 0 would show
                                 real hardware as permanently idle. NO ENGINE BREAKDOWN: sysfs has one
                                 scalar per card and the per-engine split is root-only debugfs, so the
                                 Performance tab's Detailed toggle stays hidden. Card list resolved once at
                                 construction; only the utilization file and amdgpu's mem_info_vram_used
                                 and mem_info_gtt_used (dedicated VRAM and GTT/shared memory in use; null
                                 for a driver that publishes none) are re-read per tick)
        NvidiaSmiReader.cs      (the only rootless NVIDIA utilisation source — the proprietary driver
                                 publishes nothing in sysfs. SPAWNS A PROCESS, so it is off the sampling
                                 path entirely: at most one run per 15 s of WALL CLOCK (not per N ticks —
                                 the tick interval is a user setting), never overlapping, never blocking,
                                 gated behind an off-by-default setting, and retired for the session on the
                                 first failure. A run that EXITS NON-ZERO or TIMES OUT clears the readings
                                 (the last good ones would sit frozen, looking live). NORMALISES THE BUS ID: nvidia-smi writes an EIGHT-digit PCI
                                 domain and uppercase hex where sysfs writes four and lowercase, so a raw
                                 join matches nothing and every reading silently fails to find its card.
                                 Runs over the Toolkit's IProcessLauncher seam, so tests spawn nothing)
        HardwareProviders.cs    (the "what hardware is in this machine" bundle + the single
                                 ForCurrentPlatform() that picks the Windows, Linux or unsupported set
                                 for all SEVEN members. The Linux arm is now complete except for per-DIMM
                                 memory, which stays Unsupported* for good (dmidecode needs root).
                                 It carries NO
                                 [SupportedOSPlatform]: the Linux readers are portable managed code over
                                 IProcFileSystem, so there is no annotated API for CA1416 to see.
                                 Built by each consuming page's public ctor (Dashboard,
                                 Performance, Storage) and handed to DeviceInventory.LoadAsync.
                                 EVERY MEMBER MUST BE STATELESS — it is constructed three times and its
                                 members run concurrently; stateful providers are deliberately excluded)
        DeviceInventory.cs      (what hardware exists, grouped by kind: the DeviceCategory enum, the
                                 DeviceInstance record and DeviceIds, which mints each instance's id —
                                 cpu / mem / net / gpu:{luid} / disk:{n}. THE IDS ARE A CROSS-PAGE
                                 IDENTITY, not a local detail: a Dashboard card names its device by one
                                 and the Performance rail reveals the row carrying it, so minting them
                                 here is what stops the two spelling the same device differently)
        IGpuAdapterProvider.cs  (seam + the GpuPciId / GpuAdapter records. GpuAdapter.FormatLuidToken —
                                 pure, unit-tested — lives on the record, not the DXGI reader.
                                 GpuAdapter.LuidToken IS NAMED FOR WINDOWS BUT IS NOT ALWAYS A LUID: it is
                                 whatever this platform uses to say "the same adapter" across independent
                                 readers — the PDH luid token on Windows, the card's PCI address on Linux)
        LinuxGpuAdapterProvider.cs
                                (/sys/class/drm enumeration over the shared DrmCardFacts, taking its Key
                                 rather than deriving one. Packs the two sysfs subsystem id files into the
                                 single field DXGI reports, so a card reads the same on both platforms)
        IGpuDetailsProvider.cs  (seam + the GpuDetails record — driver / DirectX / location, each NULL where
                                 unpublished; FormatDirectX writes a D3D_FEATURE_LEVEL as "12 (FL 12.1)".
                                 DELIBERATELY NOT PART OF THE INVENTORY: the Windows DirectX probe loads
                                 d3d12, D3D12Core and the vendor UMD (and can wake a dGPU), so only the
                                 Performance tab asks, after its GPU rows exist. ForCurrentPlatform() is
                                 ONE PROCESS-WIDE GpuDetailsCache over the platform reader)
        GpuDetailsCache.cs      (each adapter's details kept for the run, keyed by adapter key; only unseen
                                 adapters reach the reader, reads serialized so a Refresh during the first
                                 read waits rather than probing twice. An adapter the reader had nothing
                                 for is asked again; a reader that throws caches nothing. Portable)
        WindowsGpuDetailsProvider.cs
                                (DirectX via D3D12CreateDevice's capability test on the live adapter —
                                 handed through WindowsGpuAdapterProvider.Enumerate's visit hook — any
                                 SUCCESS code counts, 12_2 down to 11_0; a missing d3d12.dll is LOGGED ONCE
                                 and never probed again. Driver and location from VideoControllers via
                                 GpuDriverRows; WMI is not touched when no requested adapter exists.
                                 TYPE-ANNOTATED, not constructor-annotated: its methods call annotated BCL
                                 APIs (WMI, registry) and the type-annotated adapter provider, so a
                                 constructor-only attribute does not build. Removing the IsWindows guard in
                                 ForCurrentPlatform fails CA1416. Holds UnsupportedGpuDetailsProvider)
        LinuxGpuDetailsProvider.cs
                                (DrmCardFacts by Key: the module's driver version (none for amdgpu), the
                                 PCI address as a location, DirectX always null — there is none)
        PciLocation.cs          (an adapter's bus/device/function from EITHER notation — the Windows
                                 registry's "(1,0,0)" argument tuple (or a slot's "(3,1,0,0)", last three
                                 taken) or a Linux address "0000:01:00.0", which is HEX — written as Task
                                 Manager's "PCI bus 1, device 0, function 0" in DECIMAL. Plain-text "PCI
                                 bus …" and "PCI Slot N (PCI bus …)" are read too. Anything unrecognized is
                                 null, so the row is omitted)
        GpuDriverRows.cs        (joins the Win32_VideoController rows to the DXGI adapters BY PCI IDENTITY
                                 (PnpPciParser + GpuPciMatcher, the sensor readers' join), since those rows
                                 carry no LUID. TWO CARDS OF ONE MODEL match the same rows: the driver
                                 version still stands when every match agrees, but the location is given
                                 only for a single match — pairing by order could swap the slots. Pure)
        WindowsGpuAdapterProvider.cs
                                (DXGI adapter enumeration via raw vtable fn-pointers — LUID→name + software
                                 flag + VRAM; the authoritative LUID→name map for multi-GPU, async. Its
                                 DedicatedVideoMemory rides through DeviceInventory onto
                                 DeviceInstance.VramBytes → the Performance GPU VRAM tile, and
                                 SharedSystemMemory onto DeviceInstance.SharedBytes → its shared memory tile;
                                 that total is the one Task Manager's "Shared GPU memory" reads.
                                 Enumerate(visit) hands each adapter's live pointer to an optional callback
                                 before release — how the details reader probes Direct3D without a second
                                 walk. The inventory passes none, so it never loads Direct3D)
        IPhysicalDiskProvider.cs / WindowsPhysicalDiskProvider.cs
                                (all-disks WMI enumeration; takes IDiskTemperatureProvider by ctor —
                                 ForCurrentPlatform shares ONE reader with the Storage page)
        LinuxPhysicalDiskProvider.cs
                                (the same cards from SysBlockFacts, taking IDiskTemperatureProvider the same
                                 way. HEALTH IS ALWAYS HEALTHY — SMART needs root and has no rootless
                                 near-miss. Temperature IS read, and unlike the Windows arm it is asked for
                                 on EVERY drive, not just NVMe: the source is hwmon, and drivetemp covers
                                 SATA/SAS too, so a media-kind gate here would make that path dead code)
        IVolumeProvider.cs / WindowsVolumeProvider.cs
                                (MSFT_Volume enumeration incl. unlettered Recovery/EFI. VolumeInfo carries
                                 BOTH DriveLetter and MountPoint — the platforms name the same thing
                                 differently and callers fall through from one to the other; a Windows
                                 volume leaves MountPoint empty and a Linux one DriveLetter null)
        LinuxVolumeProvider.cs  (/proc/mounts joined to SysBlockFacts, sized through IVolumeCapacityReader.
                                 ONE FILTER RULE does the whole job: keep a mount only when its device
                                 resolves to a disk that has a card. tmpfs/cgroup/proc name no /dev device
                                 and every snap mount resolves to an excluded loop, so both floods fall out
                                 and no volume points at a cardless disk — a filesystem allowlist would be a
                                 weaker second guess. DEDUPES BY RESOLVED DEVICE, shortest mount point
                                 winning: /proc/mounts lists one device many times (bind mounts, btrfs
                                 subvolumes) and StorageComposer SUMS a disk's volumes, so duplicates
                                 multiply its capacity. /dev/mapper and /dev/disk/by-uuid names are
                                 symlinks and are resolved. Labels come from the by-label symlinks)
        SystemVolume.cs         (which volume hosts the OS, and through it which disk — the Dashboard's
                                 Storage tile and the Storage tab's Disk Activity panel both need it and
                                 each used to hold its own copy. Tries SystemDrive.Letter, then the "/"
                                 mount point; only one arm can ever match on a given platform)
        IDiskTemperatureProvider.cs / WindowsDiskTemperatureProvider.cs
                                (NVMe composite temp via non-admin IOCTL health log. SYNCHRONOUS by
                                 design — called per-disk on a slow sub-tick of a timer the caller owns)
        LinuxDiskTemperatureProvider.cs
                                (temp1_input from the drive's hwmon, in MILLIDEGREES. MATCHED ON THE
                                 HWMON'S name, NEVER ITS INDEX — numbering is not stable across boots and
                                 the low ones are usually coretemp/acpitz, so an index read reports the CPU
                                 on a drive card. TWO WALKS reach the block device: an nvme hwmon hangs off
                                 the CONTROLLER with the device a namespace child (nvme0 → nvme0n1), a
                                 drivetemp one off a SCSI target with the device under block/. FINDING
                                 NOTHING IS THE COMMON CASE — drivetemp is not loaded by default on most
                                 distros; that is correct, not a bug. Stateless: re-walks per call)
        IPhysicalDiskThroughputSampler.cs
                                (seam + the DiskThroughputSample record + ForCurrentPlatform(). Unlike the
                                 HardwareProviders members this is deliberately STATEFUL — every arm reports
                                 the interval since the previous call — so each page owns its own instance.
                                 Holds UnsupportedPhysicalDiskThroughputSampler's contract; the twin itself
                                 sits under the Windows arm)
        WindowsPhysicalDiskThroughputSampler.cs
                                (per-disk read/write/active/response/queue from the PDH \PhysicalDisk(*)
                                 counter ARRAY — deliberately not the _Total instance, whose % Idle Time is
                                 a mean across every disk. Holds the Unsupported twin)
        LinuxPhysicalDiskThroughputSampler.cs
                                (the same five figures from /proc/diskstats, diffed over a Stopwatch
                                 interval like NetworkUsageSampler. ACTIVE TIME COMES FROM io_ticks
                                 (milliseconds with a request outstanding) — the direct analogue of
                                 100 − % Idle Time, and what every headline number and sparkline on the
                                 Storage tab and the Dashboard's disk cards renders; without it they all
                                 read a flat zero. Response = Δ(ms reading + ms writing) over Δ completed
                                 transfers; queue depth is INSTANTANEOUS, not a delta. REPORTS WHOLE DISKS
                                 ONLY — /proc/diskstats lists sda and sda1 alike and their I/O overlaps, so
                                 counting both roughly doubles every figure. A counter that goes backwards
                                 (device re-plugged) reads as no activity)
        MetricChannel.cs        (reusable "sampler + DispatcherTimer + rolling MetricHistory"
                                 unit — one try/catch per tick → onFailed + permanent stop; SampleNow for
                                 paused Refresh. Non-generic MetricChannel for plain-double metrics,
                                 generic MetricChannel<TSample> for snapshot samples + a no-history variant)
        SystemMetricsService.cs (SINGLE owner of the three SHARED samplers — CPU, Memory, Network;
        ResourceAlert.cs        (AlertMetric + the breach being reported: resource, DEVICE NAME, reading,
                                 threshold. Named because "a GPU is busy" on a two-GPU machine is not
                                 actionable)
        ResourceAlertOptions.cs (the user's thresholds. ZERO MEANS OFF, which collapses "enabled" into the
                                 value — one check in the watcher. GPU and disk activity default off:
                                 sustained saturation of either is what legitimate heavy work looks like.
                                 From(AppSettings) is the ONE fold of the persisted switch + threshold
                                 pairs into that shape, so it is testable without the shell)
        AlertSwitch.cs, AlertSwitches.cs
                                (the five per-resource alert on/off flags, ONE instance built by the shell
                                 and handed to Performance and Storage, so a bell flipped on either page is
                                 the state the shell persists and re-arms the watcher from. Load sets the
                                 flags silently; a user flip raises Changed. Reflect mirrors the master
                                 switch, thresholds and wait onto the switches ONLY so each bell's
                                 Description (its tooltip and accessible name) states the live rule — it
                                 never moves a flag. CaptureInto writes the flags under the existing
                                 AppSettings keys)
        ResourceAlertWatcher.cs (watches CPU/memory (shared feeds) plus GPU, disk activity and free space
                                 against those thresholds. Owns its OWN GPU + disk samplers, which their
                                 contracts require, and never aggregates — it takes the WORST device and
                                 names it, so the no-shared-aggregate rule above still holds. Setting
                                 Options clears ONLY the metrics whose threshold changed (all usage streaks
                                 if the wait did): every Settings edit and every bell flip re-applies the
                                 whole set, and clearing all five made one bell retract another resource's
                                 banner — and its dismissal. Free space switched on is read AT ONCE, not on
                                 the minute timer. Apply(AppSettings) is the shell's one entry. Sustain is
                                 SECONDS converted against the live interval, not a sample count, which
                                 used to mean 5 s at the 0.5 s cadence and 50 s at the 5 s one. Free space
                                 skips UNLETTERED volumes: Recovery/EFI sit near-full by design, so
                                 watching them is a banner that never goes away. A free-space read is
                                 DISCARDED if it was superseded or the bell, master switch, Live pill or
                                 threshold moved during its await — a stale verdict re-raised a banner
                                 whose timer was already stopped)
                                 per-metric 1 Hz channel fans each sample out to subscribers (ref-counted — a
                                 channel runs only while it has one), Pause/Resume for the Live pill,
                                 RefreshAll for Refresh, per-metric fault isolation. Dashboard / Performance /
                                 Processes SUBSCRIBE instead of owning these samplers. Per-GPU and per-disk
                                 readings are page-local instead (multi-instance; a shared aggregate feed would
                                 report a mean across every device under a label naming one of them), as is
                                 the Network tab's own NetworkUsageSampler. Built in
                                 the App composition root and disposed on shutdown.
                                 THE ALERT WATCHER IS OPT-IN (AlertsEnabled, mirroring the "Resource alerts"
                                 setting and off by default like it): it subscribes to CPU + Memory, so left
                                 on it holds both channels sampling with every page deactivated — which is
                                 most of what the app used to cost hidden in the tray. Clearing it also
                                 clears any active alert, so a banner cannot outlive its setting.)
        MetricSubscriptions.cs  (a page's subscriptions as FACTORIES rather than tokens, with idempotent
                                 Attach/Detach, so IActivatablePage can drop and re-establish them.
                                 DROPPING THEM IS WHAT STOPS THE FEED — the service ref-counts subscribers,
                                 so a deactivated page that merely ignored its callbacks would still be
                                 paying for them. Re-attaching replays the cached latest sample (or the
                                 failure, when the last read failed), so a page returning to screen seeds
                                 with real data instead of a blank frame. Replay attaches and releases at
                                 once: it is how a PAUSED page takes a Refresh. RefreshAll samples every
                                 feed, subscribed or not, to renew that cache; gating it on subscribers left
                                 a paused page's Refresh doing nothing)
```

## `src/Services/Network`

```
      /Network
        NetworkGateway.cs       (the machine's own IPv4 default gateway, over NetworkUsageSampler
                                 .SelectPrimary; Pick skips 0.0.0.0, which some adapters report for
                                 "no gateway". Shared because two features want it: the Toolkit's
                                 parameterised ping/tracert boxes and the Network tab's ping panel.
                                 REPORTS null RATHER THAN A FALLBACK HOST — the two callers answer "no
                                 gateway" differently, and the lookup must not decide for them: the
                                 Toolkit substitutes a literal (a `ping <host>` row with an empty box is
                                 a dead button), while the Network tab leaves its box empty rather than
                                 offering a host the user never asked to contact. Never throws; slow
                                 enough that callers run it off the UI thread)
        NetworkUsageSampler.cs  (live down/up Mbps via managed NetworkInterface; samples ONE primary
                                 adapter — internet-facing, has a default gateway — NOT a sum of all
                                 adapters, see the gotcha below. Shared: Dashboard and the Network tab
                                 each own an instance, and the Network tab's AdapterInfoProvider reuses
                                 SelectPrimary() to identify the primary adapter — one source of truth.
                                 Moved here from src/Tabs/Dashboard with sign-off when the Network tab
                                 was activated.)
```

## `src/Shell`

```
    /Shell                      (the app frame — the "default window")
      MainWindow.axaml(.cs), MainWindowViewModel.cs, ViewLocator.cs
                                (MainWindow's content is the custom TitleBar docked on top, OUTSIDE the
                                 ScaleHost, and the ScaleHost below it; the window opts in with
                                 WindowChrome.Custom + WindowDecorationsTheme=AppWindowDecorations, the
                                 theme set FIRST so the decorations are never built from Fluent's.
                                 The bar sits inside the client area MinHeight bounds, so code-behind
                                 reports TitleBarRules.Reserved to MainWindowViewModel.SetCaptionHeight
                                 and MinWindowHeight adds it after scaling. MainWindowTests pins the wiring.
                                 Inside the ScaleHost, a DockPanel hosts the NavigationView at the
                                 user-chosen edge (DockPanel.Dock bound to Nav.Dock) + the main area.
                                 MainWindow's page-host is a Panel with two mutually-exclusive hosts:
                                 a scrolling ScrollViewer (ScrollingPage) and a bounded ContentControl
                                 (SelfScrollingPage), so ISelfScrollingPage pages self-scroll within
                                 the viewport — see File Explorer. The toolbar's page title and
                                 subtitle are the shared shellTitle and cardSub classes with no local
                                 size, weight or color, since a local setter would outrank the class.
                                 The scrolling host (PageScroll) is
                                 SHARED by every scrolling page, so code-behind calls ScrollToHome on
                                 each CurrentPage change; without it a page opened at the last page's
                                 offset. Synchronous, so a reveal's posted BringIntoView still wins.
                                 Between the toolbar and the page sit the TWO banners, in a StackPanel so
                                 a confirmation cannot displace a live warning: the amber resource alert,
                                 pinned, and the green NoticeService confirmation below it, which takes
                                 itself down. Both messages are trimmed with the full text on a tooltip,
                                 since an export names a path and a deep one is exactly the case worth
                                 reading. Esc dismisses the confirmation first and the warning only if
                                 there is no confirmation. Notify(string) is the forwarder view
                                 code-behind calls — MainWindow's own Export among them. The page hosts
                                 are named (ScrollingHost / SelfScrollingHost) so RefreshSections can
                                 read the current page's titled widgets and pageSection-marked cards
                                 for the nav bar's section list,
                                 on each page change and each open; a pick is scrolled and flashed here)
      KeyHint.cs                (appends the live keys bound to a shortcut to a tooltip: "action (keys)";
                                 BackHint, RefreshHint and the Live, Export, Help and search tooltips use it)
      BackHint.cs               (the toolbar Back button's tooltip: "Back to <page> (<key>)", the key read
                                 from the live ShortcutBindings so a rebind shows. Pure, the RefreshHint
                                 shape, so it is testable without constructing the shell)
      MouseNavigation.cs        (what the mouse's back/forward buttons do, in the chain's order: capture
                                 leaves the press alone, a modal swallows it, a FOCUSED TEXT BOX keeps it,
                                 then the tab's own step, then (back only) page history. Pure and split
                                 out like ModalShortcuts so it is testable. The text guard is the one Alt+←
                                 gets from AllowInTextInput; without it a press in File Explorer's path box
                                 fell past the tab, which declines while editing, and left the page)
      ModalShortcuts.cs         (the MODAL step of HandleShortcut and ActiveScope: while Help or the
                                 accent picker is open, Esc dismisses it, Enter falls through to the
                                 focused button, everything else is swallowed, and keys resolve in
                                 Global. Split out, like RefreshHint, because MainWindowViewModel
                                 builds every page and its samplers and cannot be constructed in a
                                 test; it takes the two modal view models, which can)
      Search/UniversalSearchView.axaml(.cs), UniversalSearchViewModel.cs
                                (the toolbar search box and its dropdown. The Popup's IsOpen is TWO-WAY:
                                 Avalonia 12 binds it OneWay by default and the popup closes itself with
                                 SetCurrentValue, which the view model never hears, so IsOpen stayed true
                                 and every later open was a no-op (work item 66). The view model also
                                 ignores NotifyFocused while it is writing IsOpen false, because the popup
                                 restores focus to the box inside that write and the box's GotFocus would
                                 re-open the dropdown mid-close. Every false write goes through
                                 CloseDropdown, which holds that guard. LostFocus to anything outside
                                 the box AND the popup calls NotifyFocusLeft, since the popup is not
                                 light-dismiss and Tab otherwise left it open holding the arrows)
```

## `src/Shell/TrayNotice`

```
      /TrayNotice
        TrayNoticeWindow.axaml(.cs) (the ONE-TIME "this app is still running" dialog, shown before the
                                     FIRST hide-to-tray and never again (AppSettings.TrayNoticeShown).
                                     Asked BEFORE hiding, over the window the user has just closed: a
                                     toast afterwards would have to guess where the tray is, and can be
                                     missed. MainWindow.OnClosing cancels the close and awaits it from a
                                     helper, the ExportReportAsync split, since a closing handler cannot
                                     await. AskAsync returns bool? ON PURPOSE — with a plain bool a
                                     title-bar dismissal is default(bool) and would EXIT the app; the
                                     safe answer is the one the setting already gives. No view model:
                                     it holds no state but which button was pressed)
```

## `src/Shell/Help`

```
      /Help
        HelpOverlay.axaml(.cs)      (the Help modal — a full-window scrim with a centred card, embedded
        HelpViewModel.cs             directly by MainWindow rather than routed through the ViewLocator,
                                     so it sits above every surface including the nav bar. NOT a page:
                                     no NavItem, no ViewLocator entry. The scrim's non-null Background
                                     is what makes it modal — it swallows pointer input bound for the
                                     window behind it. Esc is NOT handled in the code-behind: the
                                     shell's shortcut chain owns the key app-wide, and lets Enter
                                     fall through its modal swallow so a focused button presses.
                                     Modal for the KEYBOARD too: Tab cycles in the card, the × takes
                                     focus on open, and closing hands focus back to what held it
                                     (ring included) or clears it. Without that, Tab walked out to
                                     the page behind and could open the accent picker ON TOP of
                                     Help. A press on the Card ITSELF counts as inside
                                     (IsInsideCard): IsVisualAncestorOf is false for the element,
                                     and an empty spot on the card reports the card. The VM takes
                                     ShortcutBindings, not the catalog, so the table lists the keys the
                                     user actually chose, and re-announces its groups on a rebind.
                                     The accent picker is the second overlay on this shape; see
                                     AccentPickerOverlay under src/Tabs/Settings. The Card takes the
                                     shared modalCard class with MaxWidth 660 / MaxHeight 640 and
                                     Stretch, NEVER a Width: a fixed 660 overflowed a narrow window
                                     and, unbounded by height, left the body's end off screen)
        HelpContent.cs              (the CURATED copy — the description, the page tour, the tips. A
                                     static table like HardwareCatalog, so it is testable with no UI.
                                     The shortcut table is NOT here: it is generated from
                                     ShortcutBindings, so it cannot drift from what the keys do. The
                                     tour restates the nav labels rather than reading NavItem, whose
                                     Geometry icon needs a render backend the tests do not have)
        HelpTopic.cs                (one entry of copy: Key + optional Title + Body. Key is both the
                                     search identity and the Tag the reveal flash finds)
        HelpTab.cs                  (enum: Overview / GettingStarted / Tips / Shortcuts. Overview is a
                                     FILTER, not a section — it turns every ShowX flag on, so each
                                     section's markup exists once and no all-in-one view can drift)
        HelpTabOption.cs            (selectable item VM for the segmented tab strip, like ThemeOption)
        (searching this copy is HelpSearchProvider in Shell/Search/Providers; its results carry a
         topic's tab + key, and MainWindowViewModel.RevealHelp opens the modal and reveals the row)
```

## `src/Shell/Navigation`

```
      /Navigation
        NavigationView.axaml(.cs)   (the collapsible/dockable nav-bar component; brand + item list +
        NavigationViewModel.cs       footer, with no permanent control chrome — collapse is the hover
                                     puck, re-docking is the right-click menu or the drag gesture. The
                                     VM owns Orientation + IsCollapsed and exposes all layout as computed
                                     properties — Dock, Rail sizes, ItemsOrientation, Hairline edge,
                                     scroll axis, puck geometry — no converters. AutoCollapseThreshold is
                                     the ONE place the fold-to-icons width is decided: rail +
                                     MinPageWidth for a vertical rail, the measured labeled width for a
                                     horizontal bar. Selection/layout visuals
                                     are styled in NavigationView.axaml via DynamicResource so they
                                     follow theme + accent. The rows' hover lift is a render transform on
                                     navContent, and its reduce-motion undo sits in this file AFTER it —
                                     a local style outranks an app-level one, and the later of two
                                     matching rules wins)
        NavItem.cs, Icons.cs        (NavItem is a pure data model, with optional search Keywords so a
                                     renamed page keeps its old name; Icons holds the glyph geometries, all
                                     authored in an 18x18 space and STROKED — except the Caret* set, which
                                     is FILLED and is the app's one disclosure glyph, matching the ▾/▸ the
                                     widget headers and the Processes table draw as text. A consumer of a
                                     caret sets Fill, not Stroke. Play (the Toolkit's run button) is filled
                                     in the same family, a size up, and drawn at Stretch="None". The stroked ChevronLeft/Right pair is the
                                     Network pager's step arrows and the toolbar's Back: paging is navigation
                                     rather than disclosure. CaretFirst/CaretLast, the pager's skip pair, are
                                     FILLED (a Caret triangle plus a stop-bar rectangle) so the mark reads as
                                     a triangle, not a letter, and shares the caret family's fill)
        NavOrientation.cs           (enum: the dock edge — Left/Right/Top/Bottom)
        ChevronDirection.cs         (enum: which way the puck's chevron points. Split from the geometry
                                     so the rule is testable — Geometry.Parse needs a render backend,
                                     which the unit tests do not have, so touching Icons at all throws)
        NavPositionOption.cs        (selectable item VM for the dock menu, like NavItem/ThemeOption)
        PageHistory.cs              (the page trail behind the toolbar's Back, held by MainWindowViewModel
                                     rather than the bar so collapsing or re-docking cannot clear it.
                                     A step back makes the popped page CURRENT without pushing anything,
                                     so the navigation it triggers reports a repeat that Visit absorbs.
                                     Without that, two Backs would bounce between two pages. Capped at 50.
                                     Generic so tests use strings: NavItem's icon needs a render backend.
                                     Same idea as File Explorer's NavigationHistory, which is tab-local)
        PageSections.cs             (which widgets are the current page's SECTIONS and in what order:
                                     a WidgetPanel, or a card carrying the pageSection class titled by
                                     its automation name (Hardware's cards, which are not widgets);
                                     visible, titled, in reading order of where they were ARRANGED
                                     (rows within RowTolerance, then left to right), since a dragged
                                     board no longer matches its markup. Pure over SectionCandidate
                                     records the shell measures, so it needs no layout pass. Fewer than
                                     two sections and the list is not offered. PageSection.Source is the
                                     candidate index, which is how MainWindow finds the widget again
                                     without the view model holding a control)
        PageSectionOption.cs        (one row of the section list: the section plus its jump command)
```

## `src/Tabs/Dashboard`

```
      /Dashboard                DashboardView.axaml(.cs) + DashboardViewModel.cs
                                (Refresh rebuilds the GPU and disk cards, and each surviving one keeps
                                 its MetricHistory, keyed by LUID / disk number. InitialLoad is the
                                 constructor's loads as one task, as on Performance, so tests await it
                                 instead of sleeping: off the UI thread a load's rebuild of Cards races
                                 anything a test enumerates.)
                                ICpuInfoProvider.cs + WindowsCpuInfoProvider.cs
                                                        (CPU info via WMI, async. Reached through the shared
                                                         HardwareProviders bundle, NOT statically)
                                LinuxCpuInfoProvider.cs (the same card from /proc/cpuinfo + cpufreq, via the
                                                         shared CpuFacts. Substitutes only the placeholder
                                                         name; physical cores and clock stay 0 → "—")
                                DashboardCard.cs        (one stat card's live state, plus the identity that
                                                         makes it a link: DeviceId (the inventory id) and
                                                         OpenCommand, which asks the shell to reveal it in
                                                         Performance. WidgetId names it in the card row's
                                                         saved order (dashboard.cards) — by device id, except
                                                         a GPU, by its "GPU" / "GPU 0" label: its device id
                                                         carries a LUID, which Windows mints again every boot.
                                                         A GPU count change renames them, and their saved
                                                         slots fall back to the declared position. Tip is ONE tooltip with a fallback —
                                                         the card's no-reading note when it has one, else
                                                         the open hint — because a card has no room for a
                                                         line of its own and the note has more to say)
                                DashboardLink.cs        (the card/chart jump to Performance: a Button,
                                                         styled as one, whose single pointer click does
                                                         NOTHING — a double click or Enter/Space goes.
                                                         Every gesture passes Respond, the one gate)
                                CpuStaticInfo.cs        (record for the result)
                                IMemoryInfoProvider.cs + WindowsMemoryInfoProvider.cs
                                                        (RAM info via WMI, async)
                                MemoryStaticInfo.cs     (record for the WMI result)
                                (the CPU/Memory/GPU/Storage/Network *samplers* now live under
                                 src/Services/SystemMetrics + /Network and are owned by
                                 SystemMetricsService — the Dashboard VM subscribes, it no longer owns them)
                                ISystemInfoProvider.cs + WindowsSystemInfoProvider.cs
                                                        (static system identity — OS/device/BIOS/board/build —
                                                         via WMI + registry, async; uptime is live off
                                                         Environment.TickCount64 in the VM, no sampler file)
                                LinuxSystemInfoProvider.cs
                                                        (the same panel from /etc/os-release (PRETTY_NAME, then
                                                         NAME+VERSION_ID, then OSDescription),
                                                         /proc/sys/kernel/osrelease for Build — the kernel
                                                         release is the analogue of the Windows build number —
                                                         and DmiIdReader for BIOS + board, which falls back to
                                                         the chassis fields laptops populate more reliably)
                                SystemStaticInfo.cs     (record for the system-identity result)
```

## `src/Tabs/Toolkit`

```
      /Toolkit                  ToolkitView.axaml(.cs) + ToolkitViewModel.cs
                                (designed as the "Commands" tab. Filter bar (search box + category
                                 chips + count) over a grouped command list, beside a pinned 340px
                                 Execution Log. ISelfScrollingPage (each column scrolls itself) +
                                 IShortcutTarget. Running a row is an async RelayCommand that refuses
                                 concurrent runs and prepends one stanza to the log. CancelRunCommand
                                 stops a CAPTURED command in flight (IsCapturing gates it; the VM owns
                                 one CancellationTokenSource per run and nulls it before disposing).
                                 IDisposable only so MainWindowViewModel.Dispose cancels a run at
                                 shutdown; leaving the page does NOT cancel. View code-behind
                                 owns the search focus + the search-reveal flash, like
                                 ProcessesView/SettingsView. The row body is a chrome-less Button whose
                                 click only SELECTS; a double click (code-behind), Enter (the page's
                                 Activate case) and the play button all run through RunCommand. Enter
                                 asks the view's FocusProbe what holds focus WINDOW-WIDE at press time,
                                 so a focused toolbar or nav button keeps the key. The row's buttons are
                                 SIBLINGS of the body, not nested)
                                ToolkitActivation.cs    (pure activation decisions: which row Enter runs
                                                         for what holds focus — a row body, nothing, or
                                                         anything else, which keeps the key — and the play
                                                         button's repeat-press guard)
                                ToolkitCategory.cs      (enum: the four sections, declaration order =
                                                         display order)
                                ToolkitEntryKind.cs     (enum: Folder / App / Command / Panel / Link —
                                                         what a command opens, driving its icon + badge)
                                ToolkitEntry.cs         (immutable row model; its Icon/Badge* getters
                                                         resolve through ToolkitIcons ON READ, so the
                                                         filter/catalog tests never load geometry.
                                                         DefaultActionText words what activating the row
                                                         does, per action kind, and leads its tooltip —
                                                         plain strings, outside ToolkitIcons, so the
                                                         wording is testable headlessly)
                                ToolkitGroup.cs         (immutable category section: upper-cased header
                                                         + the entries that survived the filter)
                                ToolkitCategoryOption.cs (filter-chip item VM, the FilterOption shape)
                                ToolkitLogEntry.cs      (one console stanza in the Execution Log.
                                                         OBSERVABLE, and it keeps the raw Timestamp beside
                                                         the formatted Time: the clock-format preference can
                                                         change while rows are on screen, and a row storing
                                                         only its pre-formatted string could not be re-stamped.
                                                         IsRunning marks the in-flight placeholder of a
                                                         CAPTURED command, the one stanza that shows Cancel;
                                                         fixed at construction, because the finished stanza
                                                         is a new instance)
                                ToolkitLogExport.cs     (the log as a DiagnosticsReport — one "Run n"
                                                         section per stanza in panel order, rows Started /
                                                         Command / Output — so every non-text format reuses
                                                         the shared renderers. Text is NOT rendered from it:
                                                         ToolkitViewModel.BuildLog sends Text to the
                                                         BuildLogText transcript, which users rely on)
                                ToolkitCatalog.cs       (static COPY table only — categories, section
                                                         headers, badge labels. Reads the same on every
                                                         platform, which is why it stayed static when the
                                                         command set did not)
                                IToolkitCatalog.cs      (the per-platform command set, three arms:
                                                         WindowsToolkitCatalog / LinuxToolkitCatalog /
                                                         UnsupportedToolkitCatalog. NO
                                                         [SupportedOSPlatform] on any of them — they are
                                                         string literals with no platform API surface,
                                                         and Instance is a static field initialised
                                                         outside the guard anyway)
                                WindowsToolkitCatalog.cs, LinuxToolkitCatalog.cs,
                                UnsupportedToolkitCatalog.cs
                                                        (the tables. Unsupported is EMPTY on purpose:
                                                         a platform with no table gets the page's own
                                                         empty state and can still author its own rows,
                                                         which beats thirty rows that can only fail.
                                                         EACH TABLE HAS EXACTLY ONE ELEVATED ROW —
                                                         sfc /scannow, fwupdmgr refresh — pinned by name
                                                         in that catalog's own tests, because a table is
                                                         the only place elevation can be authored at all)
                                ToolkitRows.cs          (the shared row factories — Folder/Tool/Panel/
                                                         Diagnostic/Doc. Both tables build through them,
                                                         so a category cannot drift away from the kind
                                                         and action it is supposed to pair with)
                                ToolkitActionKind.cs    (enum: OpenPath / OpenUrl / Launch / Capture /
                                                         Elevated — how a row is carried out. An enum,
                                                         not flags, so "elevated AND captured" cannot be
                                                         expressed: Windows forbids redirecting a runas
                                                         process's streams)
                                ToolkitAction.cs        (immutable: target + argument LIST + timeout,
                                                         built only via static factories. WithArgument
                                                         appends exactly one element, so a parameterised
                                                         entry's value can never split into a flag)
                                ToolkitRunner.cs        (THE single entry point for running a row. Never
                                                         throws — a missing tool, non-zero exit, timeout,
                                                         cancel or declined UAC prompt all become worded
                                                         failures. Expands env vars in the TARGET only;
                                                         refuses any OpenUrl that isn't https://. Takes
                                                         the cancel token for a CAPTURE only; a launch
                                                         ignores it)
                                ToolkitRunResult.cs     (record: Success / Output / ExitCode)
                                ToolkitOutputFormatter.cs (pure statics: stream merge, CRLF normalising,
                                                         console sign-off trim, 200-line / 16 KB caps with
                                                         the trim announced, plus the outcome wording —
                                                         TimedOut and Cancelled stay separate wordings)
                                IProcessLauncher.cs +   (the process seam + its real implementation — the
                                SystemProcessLauncher.cs only place in the app that starts a process.
                                                         Arguments go via ProcessStartInfo.ArgumentList,
                                                         never the joined string. Both output streams are
                                                         drained CONCURRENTLY and WITHOUT the timeout
                                                         token, or a command that floods its pipe
                                                         deadlocks and a killed one loses what it printed.
                                                         A cancel and the timeout share one linked token,
                                                         and the process TREE is killed from that token's
                                                         own callback (synchronous, so a cancel at app
                                                         shutdown cannot lose the race with the exit);
                                                         ProcessCapture.Cancelled vs TimedOut says which
                                                         fired, and the user's cancel wins a tie.
                                                         BuildLaunchInfo takes the platform as a parameter
                                                         so both elevation arms are testable from either
                                                         host: runas verb on Windows, pkexec as the file
                                                         name with the target as its first argument on
                                                         Linux — and UseShellExecute MUST be off there or
                                                         the launch goes to xdg-open, which cannot carry
                                                         arguments)
                                ToolkitFilter.cs        (pure statics: Matches (chip AND term, over the
                                                         command and its description) + Group (buckets
                                                         into catalog order, dropping emptied sections).
                                                         The ProcessFilter pattern)
                                ToolkitIcons.cs         (feature-local per-kind glyphs + fixed badge
                                                         tints, the HardwareIcons pattern)
```

## `src/Tabs/Settings`

```
      /Settings                 SettingsView.axaml(.cs) + SettingsViewModel.cs
                                                        (fully live: Appearance + Accessibility +
                                                         Navigation + Monitoring
                                                         + Layout + Export & Data; view code-behind owns the
                                                         export save dialog + clipboard, like MainWindow.
                                                         The Layout card resets every page's widget order,
                                                         and the reset is an Action HANDED IN BY THE SHELL,
                                                         like buildReport/buildMetricsCsv: the orders are the
                                                         shell's, and this page is not itself reorderable)
                                ThemeOption.cs, GraphColorsOption.cs, ClockFormatOption.cs,
                                IntervalOption.cs
                                                        (selectable item VMs for the Appearance and
                                                         refresh-interval segmented controls, like NavItem.
                                                         The two SCALE rows are not among them: a segment
                                                         per 5% step would be twenty-five of them, so they
                                                         carry a Slider plus a NumericField instead, over
                                                         ScaleRange. Both their grid columns are star —
                                                         they are the only rows their own setting narrows,
                                                         and at 200% the page measures at half its width)
                                AccentPickerViewModel.cs
                                                        (the accent picker MODAL: a draft picked on the wheel,
                                                         typed as hex or reverted to Blue, applied only by
                                                         Apply. IsOpen is STORED, not derived from the draft —
                                                         derived, an edit landing back on the applied colour
                                                         closed it mid-keystroke. Open while open does nothing
                                                         and the backdrop dismisses only when clean, so a pick
                                                         cannot be lost. _syncing guards the wheel/hex pair;
                                                         gray keeps the wheel's hue and black its saturation.
                                                         Raises Changed through SettingsViewModel on Apply
                                                         ONLY — a draft is not a setting)
                                AccentPickerOverlay.axaml(.cs)
                                                        (its view, on HelpOverlay's shape and HOSTED BY THE
                                                         SHELL beside it, so the scrim covers the nav bar.
                                                         Same modal rules as Help: a press on the Card ITSELF
                                                         counts as inside — IsVisualAncestorOf is false for
                                                         the element, and an empty spot reports the card — and
                                                         Tab cycles in the card. The body scrolls so the footer
                                                         survives 200 % in a short window; the Card's margin and
                                                         centering come from the shared modalCard class. Esc is the shell's;
                                                         Enter falls through its modal swallow so buttons press)
                                AccentPreviewScope.cs   (a ThemeVariantScope writing the draft into its OWN
                                                         Resources through AccentResources — the accent keys
                                                         are top-level, so a subtree can shadow them. It
                                                         RE-ASSERTS its variant on every app theme change:
                                                         after a runtime switch, inline {DynamicResource} theme
                                                         keys inside it followed the app's variant)
                                AccentPreview.axaml(.cs)
                                                        (one strip of real shared styles — nav row, logo,
                                                         segments, toggle, checkbox, primary button, link,
                                                         accent figure, selected card. Its automation peer is
                                                         one named Image with no children, or a screen reader
                                                         met a second set of dead Apply buttons)
                                ColorPickSurface.cs, ColorWheel.cs, BrightnessBar.cs, ColorPickerGeometry.cs
                                                        (the wheel and brightness bar: code-only controls on
                                                         one base — pointer capture, arrow nudges with Shift for
                                                         coarse, Ctrl/Alt/Meta chords left to the app, a black
                                                         and white thumb that reads on any colour, a focus ring
                                                         only for keyboard focus. Hue 0 is at the TOP running
                                                         clockwise because ConicGradientBrush draws it so.
                                                         NormalizeHue wraps non-finite and huge hues:
                                                         HsvColor.ToRgb's own wrap loops forever on 1e20)
                                NumericField.axaml(.cs) (a typed whole number with its unit beside it —
                                                         "90 %", "10 s". Digits only, filtered on a
                                                         TUNNELLED TextInput so a paste cannot smuggle a
                                                         letter past it. Takes the value AS IT IS TYPED,
                                                         so a number is kept even if the edit never ends.
                                                         Enter, Escape and a click ANYWHERE ELSE end it by
                                                         clearing focus: a click on a card or heading takes
                                                         no focus of its own, and a box left holding the
                                                         caret suppresses every bare-key shortcut app-wide.
                                                         Escape restores the value from before the edit.
                                                         Only the ceiling is enforced mid-edit — raising a
                                                         too-small number to the floor rewrites the box
                                                         under the caret — and the box is reconciled to
                                                         the stored value when the edit ends. The box
                                                         SWALLOWS RequestBringIntoView WHILE UNFOCUSED:
                                                         Avalonia scrolls to any caret move, including the
                                                         TextBox's own clamp when Text shrinks, so a render
                                                         on load opened Settings at the Alerts card and one
                                                         on focus loss yanked the page back to it. Guarding
                                                         the caret write alone misses the clamp. Committed
                                                         is raised when the edit ENDS, for the caller that
                                                         must act on the finished number rather than on
                                                         each keystroke — the scale rows, which normalize
                                                         what they are given and would otherwise rewrite
                                                         the box mid-typing)
                                ShortcutCaptureBox.axaml(.cs)
                                                        (arms, then captures the next key press as a
                                                         binding. The SHELL SEES THE KEY FIRST — its
                                                         listener tunnels from the window — so it raises
                                                         CapturingChanged for the view model to hold, and
                                                         the shell stands down on it. Modifier-only
                                                         presses are ignored; Esc or the Cancel ×, shown
                                                         only while armed, abandons. Cancel is NOT
                                                         focusable, or pressing it would stand the capture
                                                         down through LostFocus and hide itself mid-click)
                                CaptureKeyAction.cs     (CaptureKeys.Classify: what an armed box does with a
                                                         key — wait on a modifier, cancel on Esc, ignore bare
                                                         and Shift+Tab (focus traversal), capture anything else. Out of the control so it is
                                                         testable without a render backend)
                                ShortcutRow.cs          (one Keyboard-card row: the action, its keys,
                                                         whether it is custom, and the note explaining a
                                                         refused capture where it happened)
                                AlertThresholdRow.cs    (one Alerts row: the threshold ONLY. Whether the
                                                         resource is watched is its bell's AlertSwitch,
                                                         so the number stays editable and is kept while
                                                         the resource is off — GPU ships "off, defaulted
                                                         to 90")
                                GpuMetricsSupport.cs    (whether reading NVIDIA GPU utilization costs a
                                                         helper process here. LINUX ONLY: there the figure
                                                         exists solely through nvidia-smi, which is why the
                                                         setting is opt-in at all; Windows takes it from a PDH
                                                         counter it already polls, so the toggle has nothing to
                                                         turn on and the sampler discards the write. The
                                                         TrayIntegration shape — one named capability, read by
                                                         SettingDescriptions.NvidiaGpuMetricsFor and by
                                                         SettingsViewModel.CanUseNvidiaMetrics)
                                SettingCards.cs         (which card a catalog SECTION is drawn on, as the
                                                         panel's WidgetId. Keyed off the section rather
                                                         than the id, so there is no third table to keep
                                                         in step with the enum. Reveal expands that card
                                                         BEFORE the view looks for the row: a folded card's
                                                         body is never measured, so its rows are not in the
                                                         visual tree to find, and the jump dies silently)
                                SettingDescriptions.cs  (the descriptions that name a MECHANISM rather
                                                         than an effect, or a platform that cannot honor
                                                         one, so cannot be shared — "Start with Windows",
                                                         the tray row's, and the NVIDIA row's. Each is the
                                                         label the page shows AND the text search matches,
                                                         so a wrong one is both misleading and unfindable.
                                                         Takes the platform as a parameter, the
                                                         ProcessGroupNames shape. KEYWORDS ARE NOT
                                                         per-platform: they are shared, so editing them
                                                         changes the Windows search index too. TWO rows are
                                                         DISABLED-NOT-HIDDEN on a platform that cannot
                                                         honor them (ShowInTray, NvidiaGpuMetrics): the
                                                         search index must not vary by platform, the search
                                                         reveal finds a row by its Tag IN THE VISUAL TREE
                                                         so a collapsed one is a dead hit, SettingCatalog
                                                         tests pin a catalog<->SettingId bijection, and a
                                                         settings.json carried between machines has to
                                                         survive. IsEnabled goes on the row BORDER, not the
                                                         toggle — a disabled toggle alone reads as an off
                                                         one)
```

## `src/Tabs/FileExplorer`

```
      /FileExplorer             FileExplorerView.axaml(.cs) + FileExplorerViewModel.cs
                                                        (the view REPLACES the tree chevron
                                                         ToggleButton's template to draw the app's filled
                                                         caret instead of Fluent's stroked V. Restyling
                                                         that button's inner Path is not reachable: a
                                                         selector cannot cross two template boundaries and
                                                         the Path lives in the button's own control theme,
                                                         so a `/template/ ToggleButton#… /template/ Path`
                                                         selector compiles and matches nothing.
                                                         Both carets sit on one Panel with exactly one
                                                         visible, for the same reason.
                                                         The address field holds an invisible line of crumb
                                                         text, so with no folder open (no crumbs) it keeps
                                                         its height and the toolbar never jumps on first
                                                         open; a fixed Height would not follow text scale.
                                                         The file list is a ListBox whose container theme is
                                                         a bare presenter, so Border.fileRow alone paints it;
                                                         the row sets no local Background, which would
                                                         outrank the hover/selection styles. Movement keys
                                                         are tunnelled, and focus is parked on the list
                                                         across a refill (which destroys the focused row).
                                                         VM implements ISelfScrollingPage +
                                                         IRefreshablePage; owns filter, sort + ShowHidden
                                                         state and RebuildVisibleEntries, which holds
                                                         SelectedEntry across the Reset because a bound
                                                         ListBox writes null back; drives live
                                                         auto-refresh + scroll-to-top-on-navigation.
                                                         OnNodeSelected skips the open folder: the tree
                                                         sync after a non-tree move re-enters it, and a
                                                         second read cleared a search jump's selection.
                                                         PendingLoads lets a test await the loads)
                                DirectoryService.cs     (async System.IO enumeration: lazy subdirectories,
                                                         folder entries; per-entry soft-fail, Task.Run off
                                                         the UI thread; takes includeHidden to reveal
                                                         hidden/system entries. FileItem carries raw
                                                         Size/Modified sort keys. GetEntriesAsync takes
                                                         IShellInterop and GetDrivesAsync takes
                                                         IFileSystemRoots — both per-platform questions are
                                                         asked of a seam. Still static: it holds no state
                                                         and is in no bundle. RootHasChildren is the one
                                                         chevron probe both roots providers share.
                                                         GetEntriesAsync returns a FolderRead — the items
                                                         PLUS a FolderReadStatus saying why an empty one is
                                                         empty. IgnoreInaccessible suppresses the failure to
                                                         open the FOLDER ITSELF, not just its children, so a
                                                         denied folder is otherwise a successful empty list;
                                                         Diagnose re-asks WITHOUT the suppression and ONLY
                                                         when the listing produced nothing, which keeps the
                                                         partial-list contract and costs an ordinary folder
                                                         nothing. Do not just turn IgnoreInaccessible off)
                                FolderMessages.cs       (why the file list is blank, worded: title + hint for
                                                         denied / gone / unreadable / hidden-only / empty /
                                                         filtered-to-nothing / no-folder-open. Pure and
                                                         render-free BECAUSE FileExplorerViewModel cannot be
                                                         tested — the FileExplorerPanes shape)
                                DirectoryWatcher.cs     (debounced FileSystemWatcher over the open folder;
                                                         raises Changed → VM auto-refreshes the list + tree.
                                                         Windows-guarded, soft-failing, app-lifetime)
                                FileSystemNode.cs       (tree-node item VM; lazy children on expand;
                                                         threads a Func<bool> includeHidden accessor;
                                                         SyncChildrenAsync reconciles a branch in place)
                                FileEntry.cs            (file-list row item VM; exposes raw Size/Modified.
                                                         IsSelected is set from the VM's SelectedEntry)
                                FileListKeys.cs         (pure: which row a movement key selects)
                                FileSortKey.cs          (enum: Name / Type / Modified / Size)
                                SortColumn.cs           (clickable-header VM: Key + SortCommand + IsActive
                                                         + Arrow — same shape as FilterOption)
                                FileSizeFormatter.cs    (humanize bytes KB/MB/GB/TB; folders → "—")
                                FileTypeCatalog.cs      (extension → vector glyph + fixed colour. TOUCHES
                                                         AVALONIA — its Geometry.Parse initialiser needs a
                                                         render backend, so nothing testable may live here)
                                FileTypeDescriptions.cs (extension → friendly name, render-free precisely
                                                         because FileTypeCatalog is not. A table rather
                                                         than xdg-mime, which costs a subprocess per row.
                                                         Treats a leading dot as hidden, not an extension)
                                IShellInterop.cs        (seam + ForCurrentPlatform())
                                WindowsShellInterop.cs  (feature-local shell32 P/Invoke:
                                                         SHGetFileInfo type name + SHObjectProperties.
                                                         Holds UnsupportedShellInterop + the shared
                                                         ShellFallback. NOTE Open() stays live in BOTH —
                                                         it is managed Process.Start with UseShellExecute
                                                         and was never platform-guarded)
                                LinuxShellInterop.cs    (no interop at all: names from the table above,
                                                         Open via ShellFallback. NO PROPERTIES DIALOG
                                                         EXISTS — no desktop offers one to a foreign
                                                         process — so it reveals the containing folder
                                                         instead. RevealTarget is split from the launch so
                                                         it is testable without starting a file manager)
                                IFileSystemRoots.cs     (seam + ForCurrentPlatform(): what the tree's roots
                                                         are is the one per-platform question here)
                                WindowsFileSystemRoots.cs
                                                        (ready drives via DriveInfo, "Local Disk (C:)".
                                                         Holds UnsupportedFileSystemRoots — an EMPTY list,
                                                         which is what the old IsWindows() guard returned.
                                                         NO [SupportedOSPlatform]: DriveInfo, the
                                                         VolumeLabel getter and DriveType are unannotated,
                                                         so it would be decorative)
                                LinuxFileSystemRoots.cs (/, $HOME, and removable mounts from /proc/mounts
                                                         via ProcMountsParser. Matches the /media/,
                                                         /run/media/ and /mnt/ PREFIXES so no user name is
                                                         resolved — udisks2 uses the first on Ubuntu and
                                                         the second on Fedora/Arch)
```

## `src/Tabs/Network`

```
      /Network                  NetworkView.axaml(.cs) + NetworkViewModel.cs
                                                        (VM implements IRefreshablePage + ILiveSamplingPage
                                                         + IActivatablePage; it polls only while it is the
                                                         visible tab. Owns the throughput sampler +
                                                         adapter/connection/ping timers and the keyed-diff
                                                         for the connections list. THE PING AND DNS PANELS
                                                         ARE USER-INITIATED and start nothing on their own —
                                                         see the write-up in the Appendix. MonoFont and
                                                         the per-theme Console* brushes are app-level in
                                                         Palette.axaml, shared with the Toolkit log)
                                NetworkProviders.cs     (the tab's provider bundle + ForCurrentPlatform();
                                                         see Provider seams above. TWO platform choices here
                                                         — which IConnectionsInterop and which
                                                         IProcessNameResolver — and the bundle makes neither:
                                                         each seam picks its own arm and the bundle takes
                                                         what it is handed. Everything else is portable)
                                IAdapterInfoProvider.cs (seam + the AdapterSnapshot record)
                                AdapterInfoProvider.cs  (async snapshot: all adapters + primary IP config
                                                         via managed NetworkInterface; per-adapter/field
                                                         soft-fail. No platform prefix — portable; the one
                                                         Windows-only field (DHCP) is guarded inline → "—")
                                AdapterInfo.cs          (record + AdapterKind enum; fixed status-dot brushes)
                                IpConfigInfo.cs         (record: IPv4/mask/gateway/DNS/MAC/DHCP; .Unknown)
                                IPublicAddressProvider.cs
                                                        (seam + the PublicAddresses record; null per family
                                                         = unavailable. IT LEAVES THE MACHINE, so callers run it
                                                         only when the user asks)
                                PublicAddressProvider.cs
                                                        (ipify over https, v4 and v6 concurrently, 4 s bound
                                                         each, one shared HttpClient. Accepts a body only if
                                                         it parses as the family asked for — a captive
                                                         portal page must not be shown as an address. Filtered
                                                         catch; portable, no platform arms)
                                IConnectionsInterop.cs  (seam + ForCurrentPlatform() + the RawConnection
                                                         struct. ADDRESS FAMILIES ARE WHATEVER THE PLATFORM
                                                         CAN SUPPLY, not a fixed set — Linux includes IPv6,
                                                         Windows is IPv4-only. State is a MIB_TCP_STATE value
                                                         whatever the platform's own numbering is)
                                WindowsConnectionsInterop.cs
                                                        (feature-local iphlpapi P/Invoke:
                                                         GetExtendedTcpTable/GetExtendedUdpTable, IPv4
                                                         OWNER_PID tables; port byte-order swap. IPv6
                                                         deferred — the OWNER_PID tables use different
                                                         16-byte-address structs. Holds
                                                         UnsupportedConnectionsInterop — reports none)
                                LinuxConnectionsInterop.cs
                                                        (/proc/net/{tcp,tcp6,udp,udp6} over ProcNetParser,
                                                         owners via SocketInodeMap. TRANSLATES THE KERNEL'S
                                                         TCP STATE CODES TO THE MIB NUMBERING — the two
                                                         tables are unrelated (Linux LISTEN 0x0A is MIB
                                                         Last-ack, Linux ESTABLISHED 0x01 is MIB Closed), so
                                                         passing them through labels every row wrongly AND
                                                         plausibly. 8→8 is a coincidence, not a shared code.
                                                         Reports UDP as connectionless to match the Windows
                                                         row shape, even for a socket the kernel tracks as
                                                         connected. No [SupportedOSPlatform] — portable
                                                         managed reads over IProcFileSystem)
                                IProcessNameResolver.cs (seam + ForCurrentPlatform() + the shared Unnamed(pid)
                                                         wording. Naming a process is NOT portable even
                                                         though looking one up is)
                                WindowsProcessNameResolver.cs
                                                        (Process.GetProcessById + ".exe"; 0 → "System Idle",
                                                         4 → "System". Holds UnsupportedProcessNameResolver.
                                                         [SupportedOSPlatform] ON THE CTOR even though it
                                                         calls no Windows-only API: what it ENCODES is
                                                         Windows-only, and off Windows it would mislabel real
                                                         rows rather than fail. Verified load-bearing —
                                                         removing the factory guard fails the build)
                                LinuxProcessNameResolver.cs
                                                        (over the shared ProcPidName. No .exe and NO
                                                         WELL-KNOWN PIDS — PID 4 is an ordinary kernel thread
                                                         on Linux. A socket with no visible owner shows "—",
                                                         not PID 0, which is not a process)
                                IConnectionsProvider.cs (seam + the ConnectionsSnapshot record)
                                ConnectionsProvider.cs  (TCP+UDP snapshot off the UI thread; PID→name cache
                                                         with stale eviction; de-dupe by key; sort; cap 1000.
                                                         Takes BOTH seams by ctor. IPv6 endpoints are
                                                         BRACKETED — "::1:631" gives no way to tell the port
                                                         from another hextet, and the identity key is built
                                                         from these strings. SINGLE-CONSUMER: the name cache
                                                         is per-instance mutable state)
                                ConnectionInfo.cs       (record + composite identity Key)
                                ConnectionRow.cs        (mutable row VM: only State/StateBrush observable,
                                                         reused across polls via the keyed diff)
                                MeasureCap.cs           (Decorator: caps what its child ASKS for when measured,
                                                         then arranges it into the full slot. Wraps the Adapters
                                                         list. A MaxHeight on the scroller instead clamps the
                                                         arrange too, and a clamped Stretch child is CENTERED in
                                                         a card stretched to its row: a gap above and below)
                                PingMonitor.cs          (reused in-box Ping; rolling avg/loss + last-3
                                                         lines; soft-fails to a timeout. NO DEFAULT TARGET:
                                                         Target starts EMPTY. It used to default to 8.8.8.8,
                                                         which is how the app came to ping a public resolver
                                                         from launch — and since SetTarget ignores a blank
                                                         value, leaving the constant would let an empty box
                                                         silently resolve back to it)
                                ConsolePanel.axaml(.cs) (the shape Ping and DNS Lookup share: target
                                                         field, optional link icon, submit button and two
                                                         console lines. LinkCommand null hides the icon, so
                                                         the control stays general; its tooltip is on a
                                                         WRAPPER because a disabled button takes no
                                                         pointer-over and the disabled state is the one
                                                         needing an explanation. THE CONSOLE LINE HEIGHT IS
                                                         SET IN CODE from the font size (ConsoleCapacity.
                                                         LineHeightFor), never a literal, so Text size
                                                         spaces lines instead of overlapping them. The box is Classes="flat"
                                                         like every box inside a field Border — Fluent's
                                                         focus block otherwise paints a filled rectangle
                                                         around the text alone, beside the icon)
                                ConsoleCapacity.cs      (pure arithmetic for the console box: lines that
                                                         fit a height, and the line height derived from the
                                                         font size at 1.25x — 15 at the default. Derived,
                                                         never a literal, so Text size spaces lines rather
                                                         than overlapping them; the box's padding, footer
                                                         line and gap are the reserved height)
                                ConnectionsTableLayout.cs
                                                        (the connections table's responsive columns:
                                                         Protocol drops first, then State, then Remote;
                                                         Process stays. Minimums are at 100 % text and are
                                                         MULTIPLIED BY THE TEXT SCALE, which the view reads
                                                         off the header's font size. All columns are STARS:
                                                         the header and each row are separate grids, so an
                                                         Auto column would size to each one's own content
                                                         and misalign. Over TableColumns, like File
                                                         Explorer's list)
                                HostLink.cs             (the https URL a typed target means, or null when
                                                         it is not a usable host — which is what leaves the
                                                         link icon disabled. Uri.CheckHostName decides, and
                                                         an IPv6 literal is BRACKETED: a bare one is not a
                                                         legal URL authority, its colons reading as a port.
                                                         NOT ToolkitHostValidator, whose rule is about a
                                                         value becoming a command-line flag)
                                IDnsLookupProvider.cs   (seam + the DnsResult record)
                                DnsLookupProvider.cs    (one-shot Dns.GetHostEntryAsync with a 3 s CTS;
                                                         record type by address family. DefaultHost seeds
                                                         the BOX only — nothing resolves until the user
                                                         presses Look up. No platform prefix — portable)
```

## `src/Tabs/Hardware`

```
      /Hardware                 HardwareView.axaml(.cs) + HardwareViewModel.cs
                                                        (spec grid; whole-page scroll like the Dashboard
                                                         — not self-scrolling. VM builds the six fixed
                                                         HardwareCard models, populates them from
                                                         HardwareInfoProvider in the ctor, and implements
                                                         IRefreshablePage; Sensors card left as "—".
                                                         GetReportRows reports every card, so each Graphics
                                                         adapter is exported, not just the first.
                                                         Every card drags to reorder — the grid is a
                                                         UniformFlowPanel with Reorder="Item", saved under
                                                         the "hardware" key. The card Border fills its
                                                         row's height and sets only a MinHeight floor
                                                         from Dimensions.axaml — see FEATURES.md. It
                                                         carries pageSection, which lists it in the nav
                                                         bar's section list, and revealFlash for the pick)
                                IHardwareInfoProvider.cs (seam + ForCurrentPlatform(); ONE interface over the
                                                         whole surface — the public shape is already a
                                                         single method returning one aggregate. Holds the
                                                         per-platform reader factories: Windows() carries
                                                         the SupportedOSPlatform because resolving the WMI
                                                         readers is the only Windows-specific step; Linux()
                                                         supplies processor + motherboard and leaves the
                                                         other three cards on Unsupported*)
                                HardwareInfoProvider.cs (async composer: one soft-failing section per card
                                                         → HardwareInfo, the five run concurrently. NO
                                                         platform prefix and NO attribute — the composition
                                                         and its per-card guard are portable, which is what
                                                         keeps them callable from tests on every platform.
                                                         Holds UnsupportedHardwareInfoProvider — .Unknown
                                                         for every card, for a platform with no readers)
                                HardwareInfo.cs         (aggregate snapshot record + per-card sub-records,
                                                         each with .Unknown; fields default to "—")
                                HardwareCard.cs         (observable: fixed title/icon/colours, observable
                                                         Subtitle + ObservableCollection<HardwareSpec> Rows.
                                                         Carries a WidgetId a saved order names it by — the
                                                         title cannot, since a two-adapter machine has two
                                                         cards called Graphics)
                                HardwareSpec.cs         (observable: fixed Key, observable Value → "—")
                                HardwareIcons.cs        (feature-local card glyph geometries + fixed
                                                         per-card icon colours)
                                /Providers              one seam + reader per card, each with its own
                                                         never-throw fall back to that card's .Unknown, so
                                                         one dead source can't blank the others. The
                                                         Windows graphics reader takes its rows from the
                                                         shared VideoControllers (Services/Platform/Windows)
                                                         so its driver version is the Performance tab's;
                                                         the Linux one takes DrmCardFacts.DriverVersion
                                                         for the same reason. WmiRead
                                                         holds the WMI boilerplate the Windows readers
                                                         share. Windows* AND Linux* for all five bar memory
                                                         modules; Unsupported* twins (at the bottom of their
                                                         Windows file) cover any other platform, and memory
                                                         modules' is Linux's too, permanently.
                                                         LinuxProcessorInfoProvider — the shared CpuFacts
                                                         plus its L3 read; SOCKET HAS NO SYSFS SOURCE AT
                                                         ALL (SMBIOS type 4 needs dmidecode as root), so
                                                         that row is the catalog's rated socket or "—".
                                                         Base clock and L3 take the same fallback, which is
                                                         what fills them in a VM: no cpufreq policy and no
                                                         cache/index* tree, but the model name is reported.
                                                         THE LIVE READING ALWAYS WINS — the datasheet is a
                                                         fallback, never an override, or a down-binned or
                                                         power-limited chip would report someone else's
                                                         numbers.
                                                         LinuxMotherboardInfoProvider — DmiIdReader +
                                                         HardwareCatalog, composing the same
                                                         "version (year)" BIOS string as the WMI arm; PCIE
                                                         SLOTS IS PERMANENTLY "—" (SMBIOS type 9 likewise;
                                                         /sys/bus/pci counts occupied devices, not slots).
                                                         LinuxStorageInfoProvider — the shared SysBlockFacts,
                                                         so this card and the Storage tab's cards cannot
                                                         disagree about a drive while keeping their own
                                                         wording ("NVMe" here, "NVMe SSD" there);
                                                         DRIVE HEALTH IS PERMANENTLY "—" (SMART needs root).
                                                         LinuxGraphicsInfoProvider — DrmCardFacts.ReadNamed,
                                                         so the card carries its pci.ids product name and
                                                         the spec catalog can match it — EXCEPT a name listing
                                                         several models ("RX 7700 XT / 7800 XT"), which gets no
                                                         lookup, or one model's datasheet fills another's rows;
                                                         VRAM comes from the
                                                         driver, the other rows from that match.
                                                         UnsupportedMemoryModulesProvider is permanent too —
                                                         per-DIMM facts are SMBIOS type 17.
                                                         ChipsetNames — the board-name token scan BOTH
                                                         platforms fall back to when the catalog has no
                                                         entry; ordered most-specific-first so B650E does
                                                         not match the B650 token)
                                /Catalog                HardwareCatalog.cs (facade + name normalizer +
                                                         longest-key match) over per-domain static spec
                                                         tables: CpuCatalog / GpuCatalog / BoardCatalog /
                                                         MemoryCatalog (each a spec record + Data dict).
                                                         Fills rated specs WMI can't report; unknown → "—")
```

## `src/Tabs/Performance`

```
      /Performance              PerformanceView.axaml(.cs) + PerformanceViewModel.cs
                                (LIVE — Task-Manager-style master-detail: a 220px resource-selector
                                 rail (ResourceRow item VMs) swaps a right detail pane (MinWidth 220, so
                                 the two fit the window minimum) — one large
                                 Sparkline utilization chart + a 4-tile stat strip (StatTile item VMs).
                                 Fills the viewport via ISelfScrollingPage, like File Explorer. All five
                                 resources (CPU/Memory/Disk/GPU/Ethernet) subscribe to the shared
                                 SystemMetricsService; IRefreshablePage/ILiveSamplingPage/IActivatablePage/
                                 IDisposable. Both strips reorder: the rail only by the GRIP on each row,
                                 since the rows are buttons and a press anywhere else selects the device,
                                 and the stat tiles by the tile. The tile order is saved PER DEVICE KIND
                                 — performance.stats.cpu and so on — because the tiles are the same for
                                 every CPU, and a key naming one adapter goes stale when the hardware
                                 does. The chart panel between them does not move. THE DETAIL PANE
                                 SCROLLS ON ITS OWN: a GPU's details list sits below the tiles, and at a
                                 large interface or text size it would otherwise be cut off at the
                                 window's foot. ResourceRow.Stats is observable because a GPU's Copy /
                                 video engine tiles arrive with its first sample, not with its row, and
                                 Details because the GPU details are a separate read LoadInventoryAsync
                                 makes only after the GPU rows are built. InitialLoad is the constructor's
                                 loads as one task, so tests await it instead of sleeping.)
                                (Reveal(deviceId) is the jump INTO this page, the counterpart to the
                                 detail header's jumps out of it. Rows carry the DeviceInstance id they
                                 were built from. The rail always lists every device (the old Primary/All
                                 toggle is gone), so a reveal has nothing to un-hide; it must HOLD a
                                 reveal whose row does not exist yet,
                                 since disk and GPU rows arrive with an async inventory load.
                                 RebuildResources matches the surviving selection BY DEVICE ID, not by
                                 reference: a rebuilt disk or GPU row is a new object, so the toolbar
                                 Refresh used to drop the selection back to the CPU. The rebuild also
                                 carries each surviving disk's and GPU's MetricHistory (and the GPU's
                                 per-engine charts) over, keyed by disk number / LUID.)
                                PerformanceRailLayout.cs (when a rail card's reading moves under its name.
                                                         The view sets a style class from TextScaleWatch,
                                                         and BOTH placements are styles: a local value in
                                                         the markup would outrank the stacked one. The
                                                         rail's MinWidth is wider while stacked)
                                CpuSpeedFormatter.cs    (Speed tile: the WMI base clock × the PDH clock
                                                         ratio, as GHz; "—" when either is missing)
                                MemoryCacheFormatter.cs (Cached tile: bytes → binary GB, "—" when the
                                                         provider reports nothing)
                                GpuEngineTiles.cs       (which engines get a tile beside 3D: Copy, Video
                                                         Encode, Video Decode — Task Manager's other default
                                                         graphs. ONLY UNAMBIGUOUS NAMES MAP: AMD's "Video
                                                         Codec" does encode and decode, so it gets no tile.
                                                         A tile appears the first tick its engine reports
                                                         and never exists for an engine the adapter lacks)
                                GpuDetailRows.cs        (a GPU's GpuDetails as the Driver version / DirectX
                                DetailRow.cs             version / Physical location rows under the tiles,
                                                         drawn with InfoRow. An unpublished fact has NO
                                                         row — never a dash)
                                GpuMemoryFormatter.cs   (VRAM in use and Shared memory in use tiles:
                                                         "used / total", Memory-caption
                                                         style; MB under 1 GiB; "— / 12 GB" for an
                                                         unknown usage, a bare "—" for an unknown total)
                                IGpuSensorProvider.cs   (GPU Temp/Power tiles. THE TWO PLATFORMS HAVE
                                WindowsGpuSensorProvider.cs OPPOSITE SHAPES. Windows has no in-box sensor
                                IGpuSensorReader.cs      API, so it fans out to one reader per vendor SDK:
                                GpuPciMatcher.cs         NVIDIA temperature via NVAPI (nvapi_QueryInterface
                                GpuSensorFormatter.cs    function-id dispatch, the DXGI vtable technique) and
                                NvApiInterop.cs          power via NVML; AMD temperature via ADL's PMLOG
                                NvmlInterop.cs           snapshot. Those SDKs report NO LUID, which is the
                                NvidiaGpuSensorReader.cs only reason GpuPciMatcher exists — adapters are
                                AdlInterop.cs            joined by PCI identity instead.
                                AmdGpuSensorReader.cs    LinuxGpuSensorProvider needs NEITHER: the kernel
                                PnpPciParser.cs          nests each card's hwmon under the card, so the
                                LinuxGpuSensorProvider.cs adapter key alone finds it and the pci argument is
                                                         unused. temp1_input is MILLIDEGREES and
                                                         power1_average MICROWATTS — two more scales, both
                                                         range-checked, since a wrong divisor still looks
                                                         plausible. No packages, no admin. Every vendor and
                                                         EVERY METRIC soft-fails to "—" independently.
                                                         The vendor readers' EMPTY ANNOTATED CONSTRUCTORS are
                                                         what make the three static interop classes
                                                         unreachable off Windows — see the CA1416 section.
                                                         AMD power + Intel are deferred — see Deferred work)
```

## `src/Tabs/Storage`

```
      /Storage                  StorageView.axaml(.cs) + StorageViewModel.cs
                                (LIVE — read-only drives/health view: DriveCard summary cards over a
                                 Partitions table (PartitionRow item VMs) + a Disk Activity
                                 card (shared Sparkline, ChartStorage key). ONE ItemsControl over
                                 PageItems with the WidgetBoard as its ItemsPanel, so a drive card is a
                                 board child like the panels and reorders among them — the two panels
                                 are StorageSection markers because a board child's DataContext is its
                                 item and markup has none. Page-scrolls like Network
                                 (not ISelfScrollingPage). Cards from PhysicalDiskProvider/StorageComposer/
                                 VolumeProvider; Disk Activity + Queue from the page-local throughput sampler
                                 feed; per-disk Read/Write from IPhysicalDiskThroughputSampler; NVMe Temp
                                 from DiskTemperatureProvider (IOCTL health log). IRefreshablePage/
                                 ILiveSamplingPage/IActivatablePage/IDisposable.)
      PartitionsTableLayout.cs  the Partitions widths, times the text scale: the panel's PackWidth
                                (440) and the table's floor (406), below which it scrolls sideways
```

## `src/Tabs/Processes`

```
      /Processes                (the tab itself is described under Feature notes; only its seams and the
                                 column model are mapped here. The four summary tiles above the table
                                 drag to reorder, saved under "processes.summary"; the table below them
                                 does not move, and its own column drag is unrelated)
                                ProcessColumnId.cs      (enum: the seven columns, declaration order =
                                                         the order the table ships in)
                                ProcessColumns.cs       (one table of per-column minimum width + weight,
                                                         and the pinned column. Indexed BY THE ENUM, so
                                                         the two must stay in the same order — asserted)
                                ProcessColumnOrder.cs   (codec + Resolve for the user's column order.
                                                         Encoding is EnumListCodec's; only Resolve, which
                                                         forces the pinned column leftmost, is local)
                                ProcessSortState.cs     (codec for the remembered sort column+direction)
                                ProcessTableLayout.cs   (pure layout arithmetic: the column definitions
                                                         for an order, the width floor below which the
                                                         table scrolls, when the filter row stacks and
                                                         how wide the chevron slot is, all following the
                                                         text scale. Stacking is decided from the PAGE
                                                         width, which the switch cannot change)
                                IProcessTerminator.cs   (seam: ends a process and reports whether it
                                                         exited. Exists so End task is testable — see
                                                         ProcessTerminator.cs beside it. NOT a platform
                                                         seam: it is managed and touches no annotated
                                                         platform API, so no Windows*/Unsupported* split
                                                         and no [SupportedOSPlatform])
                                ProcessEndOutcome.cs    (enum: Ended / AlreadyGone / Denied / Failed. A
                                                         bool conflated "already gone" with "access
                                                         denied", which are opposite things to tell the
                                                         user — only one of them is actionable)
                                ProcessEndScope.cs      (resolves a selection to the processes it stands
                                                         for. A collapsed row shows its subtree's
                                                         aggregate but carries only the root PID, so
                                                         ending the selection alone left an app's helpers
                                                         running. Descendants ONLY for a collapsed node.
                                                         NOT Kill(entireProcessTree: true) — nesting here
                                                         needs a matching image name, so the OS tree is
                                                         not this tree and that call would end processes
                                                         the row never claimed)
                                ProcessEndBatch.cs      (issues every kill, then waits for the survivors
                                                         against ONE budget shared by the batch — per
                                                         process it would cost thirty budgets for thirty
                                                         rows. Process.Kill only requests termination, so
                                                         a row used to go on the request alone and come
                                                         back on the next poll)
                                ProcessRowClick.cs      (pure rule: does a click deselect? Plain single left
                                                         click on the sole selected row only. Decided on the
                                                         press and applied on the tap, so a double-click's
                                                         first click or a drag never clears the selection)
                                ProcessGpuSampler.cs    (per-process GPU % from PDH \GPU Engine(*), Task
                                                         Manager's counter, pinned by a test. PDH only: the
                                                         parse and the per-engine rule are the shared
                                                         GpuEngineInstance / GpuEngineLoad.ByProcess)
                                IProcessInterop.cs      (seam + ForCurrentPlatform())
                                WindowsProcessInterop.cs
                                                        (kernel32 I/O counters + shell32 Properties sheet.
                                                         Holds UnsupportedProcessInterop. Duplicated from
                                                         File Explorer's shell interop ON PURPOSE — the
                                                         self-contained-tab rule)
                                LinuxProcessInterop.cs  (resolves /proc/[pid]/exe and reveals its folder,
                                                         since no desktop offers a Properties dialog for
                                                         a foreign process. TryGetIoBytes reports nothing
                                                         and that costs the tab NOTHING: the Linux
                                                         snapshot provider does not take this seam and
                                                         reads /proc/[pid]/io itself)
```
