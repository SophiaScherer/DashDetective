# DashDetective — Completed Features

The detailed write-up behind each shipped feature: what it does, and the decisions inside it that are
load-bearing. **Everything here is live** — this is reference, not a plan, and nothing in it is a
to-do.

Read [ARCHITECTURE.md](ARCHITECTURE.md) first for how the pieces fit together, and
[SOURCE-MAP.md](SOURCE-MAP.md) for what individual files do. The rules for changing any of this are in
[AGENTS.md](../AGENTS.md), which also lists the few things that are deliberately **not** built.

## Contents

- [Navigation bar (shell-level)](#navigation-bar-shell-level)
- [Window chrome](#window-chrome)
- [Dashboard](#dashboard)
- [Universal search](#universal-search)
- [Settings](#settings)
- [Accessibility](#accessibility)
- [File Explorer](#file-explorer)
- [Network](#network)
- [Processes](#processes)
- [Performance](#performance)
- [Toolkit (shown as Utilities)](#toolkit-shown-as-utilities)
- [Keyboard shortcuts](#keyboard-shortcuts)
- [Help](#help)
- [Storage](#storage)
- [Hardware](#hardware)
- [Page lifecycle](#page-lifecycle)
- [Wheel scrolling](#wheel-scrolling)
- [Tooltip tracking](#tooltip-tracking)
- [Widget system](#widget-system)
- [Multi-GPU](#multi-gpu)
- [Repo-hygiene / portfolio pass](#repo-hygiene--portfolio-pass)
- [De-duplication / composition refactor](#de-duplication--composition-refactor)


## Navigation bar (shell-level)

The sidebar is a self-contained, **collapsible and dockable**
component — `NavigationView` + `NavigationViewModel` under `src/Shell/Navigation/`. The shell root
(`MainWindow.axaml`) is a `DockPanel` that hosts the bar via `DockPanel.Dock="{Binding Nav.Dock}"`,
so the user can dock it to any edge — **left, right, top, or bottom** — and **collapse it to an
icons-only rail**, in any orientation. The bar carries **no permanent control chrome**; every entry
point drives the **same shared** `NavigationViewModel`:
- **Collapse/expand** — a **semi-circular puck domed INTO the bar**, its flat side flush on the
  content-facing edge, revealed while the pointer is over the bar **and for a 600 ms grace period after
  it leaves**. It is a true half-disc: one radius deep, two long, both **inward** corners rounded by the
  full radius (no clamping). Its chevron points the way the bar will move (at the docked edge when
  expanded, away from it when collapsed). It is a sibling of the rail, not a child, so its rounding and
  alignment stay its own. **It used to stand outside the bar and that was the bug**: a hidden control is
  not hit-testable, so reaching for it left the rail, dropped `:pointerover`, and took the puck away
  mid-reach. Inside the bounds, reaching for it never leaves the rail. Two consequences: the view needs
  no `ClipToBounds` and the shell no `ZIndex` (both existed only to let it draw outside), and the
  reveal is a **bound flag, not a style** — `ShowChevron` (`IsChevronVisible && !IsDragging`), because a
  style setter cannot override a local `IsVisible` binding, so the drag rule had to move to the VM. The
  grace period is an `IUiTimer` on the `UniversalSearchViewModel` debounce shape (internal ctor +
  `FakeUiTimer`), which is what makes it testable headlessly.
- **Re-dock** — **right-click anywhere on the bar** for a "Dock navigation" menu at the pointer. The
  `ContextFlyout` is declared once on the rail `Border`: `ContextRequested` bubbles, so the brand, the
  items, the footer and any empty space all reach it.
- **Re-dock by drag** — press and drag the **brand area** to the nearest window edge. The bar **dims
  in place** for the gesture while an accent drop band and a cursor chip preview the target edge.
- **Motion — the bar animates its own two moves and a hover.** A
  **collapse tweens a vertical rail's width** (~150ms, `CubicEaseOut`), on `Border.rail:not(.horizontal)`
  only: a horizontal bar's height follows its content, so there is no fixed value to tween between, and
  `RailWidth` is `NaN` on that axis. A **re-dock fades** — out 120ms, change edge, back in — because
  a `DockPanel` offers no path between edges to slide along. Every re-dock path (command, picker, drag)
  funnels through `BeginRelocate`, so none can skip it, and the move takes **two timer beats**: the first
  changes the edge while still faded out and with size transitions suspended by the `.relocating` class,
  the second fades back in. `.relocating` is declared **after** the drag dim so it wins the overlap — a
  dropped drag re-docks before `EndDrag` clears the dim. These tweens are earned by moves that would
  otherwise read as glitches, not a licence to animate the bar's styling; the row-hover rule below still stands.
- **Hover lift** (work item 49) — a nav row's icon and label rise 1.5px as the pointer passes, over a
  120ms `CubicEaseOut` `TransformOperationsTransition`, upward on every dock edge. Decisions inside it:
  it is a **render transform on `StackPanel.navContent` only**, so layout never changes, no neighbor
  moves and the hover background and accent indicator stay where they are; the hover background itself
  keeps no transition, per the row-hover rule. The duration is time-based, so it runs at one speed at
  every interface and text size; the 1.5px is in DIPs inside the `ScaleHost`, so the distance grows with
  the interface size as everything else does. **The selected row lifts too** — it is still a button, and
  rows that answer the pointer alike read as one control. **Pointer only**: keyboard focus already draws
  Fluent's ring, and a lift on focus would fight it. A list scrolled under a resting pointer lifts each
  row briefly as it passes; that is the transition on the content rather than the hover-bearing element,
  so it reads as a ripple rather than the smeared highlight the row-hover rule guards against. **Reduce
  motion drops the tween AND the lift** (an instant 1.5px jump is still motion), from a rule in
  `NavigationView.axaml` declared after the hover rule so it wins while both match;
  `NavigationViewMotionTests` pins the direction, size, tween and that ordering.
- **Settings → Appearance → Navigation** — Position + Collapse, both segmented controls.
- **Page sections** (work item 46) — **press the current page's nav item again** for an "On this page"
  list of its sections; choosing one scrolls it to the top of its scroller and flashes it. A section is a
  visible `WidgetPanel` with a title, or a card marked `pageSection` and titled by its automation name
  (the Hardware cards, which are not widgets), outermost only, listed in reading order of where it was
  **arranged** — rows top to bottom, left to right within a row — because widgets are reordered by
  dragging and the markup order is stale. Pages with fewer than two have no list. Decisions inside it:
  - **Hardware is marked, not rebuilt.** Its cards draw their own icon-tile header, so making them
    `WidgetPanel`s would redraw the page. The marker class is the whole change: the reader accepts it,
    and the card also takes `revealFlash` so a pick tints its surface (a widget's flash also turns its
    border to the accent; the card's does not). A machine with two GPUs lists
    Graphics twice, in page order, since the list shows titles only.
  - **The item itself is the trigger, with a caret as the cue**, not a second button. A caret button at
    the end of the row was the first idea, but it would nest inside or overlay the item's own button, add
    a tab stop to every page, and have nowhere to go on a horizontal bar without moving its neighbors.
    The caret glyph (`Icons.CaretDown`) shows on the selected item only when the page has sections, and
    overlays the row's padding so it never moves anything: at the end of an expanded vertical row, under
    the icon on a collapsed rail, in the trailing padding of a horizontal item. Keyboard: Tab to the
    selected item and press Enter; the first section takes focus, Esc closes.
  - **`Activate`, not `Navigate`, is the item's press.** `Navigate` is also what `Ctrl+1…9`, search and
    the cross-page jumps call, and landing on the page already showing must not open a list.
  - **Built live, on every open and every page change**, from the page's visual tree in `MainWindow`
    (`RefreshSections`): the view model never holds a control, and a reorder or a fold since the last
    read is always reflected. Nothing persists.
  - **The scroll asks for a viewport-tall rect from just above the widget**, so its heading lands at the
    top rather than wherever it first comes into view. `BringIntoView` finds the nearest scroller, so a
    self-scrolling page's own pane scrolls instead of the shell's; a folded widget is its header, so
    that is what shows.
  - **The popup is the Processes options shape**: one `ScaleHost` of its own, not light-dismissed so the
    window stays hoverable, an outside press closing it from code-behind, and `IsOpen` bound two-way.
    Esc is the shortcut chain's while focus is in the window (`HandleSectionsShortcut`, beside the
    search dropdown's step) and the popup's own `KeyDown` while focus is inside it, since the popup is a
    separate visual root the window's listener never sees.
  - **The flash is `WidgetPanel.highlighted`**, tinting the whole surface for `RevealFlash`'s hold. It
    does not fade, unlike `Border.revealFlash`: a transition on the surface would also animate every
    widget through a theme switch while the page behind it snaps.

The footer avatar shows the **device's own account picture** when the OS has one, read through the
`IUserPictureProvider` seam (`src/Services/Identity`) — the `AccountPicture\Users\{SID}` registry index
on Windows, `~/.face` / AccountsService on Linux. The reader returns encoded bytes rather than a decoded
image, so it holds no UI type; `NavigationViewModel` decodes once and falls back to the accent-gradient
**initials badge** whenever there is no picture, the read is denied, or the file will not decode. The
gradient stays the backdrop either way, so it still re-tints with the accent. The **role line under the
name describes the account, not the process** (work item 70): an administrator reads "Administrator"
whether or not the app runs elevated. A plain `IsInRole(Administrator)` read every administrator as a
standard user, because UAC runs their apps with a filtered token whose Administrators group is
deny-only; the filtered group still shows as a `DenyOnlySid` claim, which is what marks the account. On
Linux, root or membership of `sudo`, `wheel` or `admin` (from `/proc/self/status`'s `Groups`, matched by
gid against `/etc/group`) is an administrator; an unreadable file is the neutral "User", never a guess.

Orientation/collapse and every derived layout value (dock edge, rail thickness, item axis,
label/brand/footer visibility, accent-indicator bar↔underline, scroll axis, the puck's size /
alignment / rounding) are **computed properties on the VM — no value converters**. The rail
thickness has a **single owner**, `RailThickness(horizontal)`, which `RailWidth` delegates to and the
drop preview measures against; it takes the axis as an argument because a drag previews edges the bar
is not docked to yet. `MainWindowViewModel` owns page routing and delegates the bar to
`Nav`, wiring `Nav.SelectionChanged` → `CurrentPage`. Orientation and collapse **persist** (see
*Persistence* below); this is shared shell work, not a tab-local change.

**Back returns to the previous page** (work item 44): a stroked `ChevronLeft` button at the left of the
toolbar, `Alt+←`, and the mouse's back button (XButton1). The decisions inside it:

- **History lives in the shell, not the bar.** `PageHistory<NavItem>` (`src/Shell/Navigation`) is held by
  `MainWindowViewModel` and fed from `OnNavSelected`, the one place every route to a page ends up — a nav
  click, `Ctrl+1 … 9`, a search result, a cross-page reveal. Hooking each caller would miss the next one.
  The button is toolbar chrome, so it is on every page, and collapsing or re-docking the bar cannot move
  it or clear the trail (`MainWindowTests` pins that it is not in `NavigationView`).
- **A step back pushes nothing.** `TryGoBack` makes the popped page current, so the visit the navigation
  then reports is recognized as a repeat and absorbed. Without that, two Backs would bounce between two
  pages. A repeat of the current page is never recorded, and the trail keeps the last 50 pages.
- **No page forward.** It was not asked for. The mouse's forward button (XButton2) steps File Explorer's
  own folder forward, the way `Alt+→` does, and does nothing on any other tab.
- **At the start of history Back does nothing and consumes nothing.** The button is disabled with a dimmed
  glyph (the `navBtn` treatment), and the key and mouse button are reported unhandled.
- **The tooltip names where Back goes** ("Back to Processes (Alt+←)"), through `BackHint`, and reads the key
  from the live bindings, so a rebind shows there too.
- **Every shortcut tooltip reads the live bindings.** The toolbar's Live, Refresh and Export, the nav bar's
  Help and the search field all build their text through `KeyHint.With`, and `MainWindowViewModel` re-raises
  them from `ShortcutBindings.Changed`. Refresh names every key bound to it ("F5 / Ctrl+R"), not just F5.
- **File Explorer goes first.** On that tab, `Alt+←` resolves to its own folder back as well as to page
  Back, and the shell offers them in that order (`ShortcutCatalog.Resolve`). While the folder trail has
  somewhere to go, the press steps back a folder. At the trail's start the tab reports it unhandled, and
  the same press goes back a page. The mouse button follows the same order.
- **A capture, a modal or a focused text box comes first, for both inputs.** The key goes through
  `HandleShortcut`; the mouse buttons go through `MouseNavigation` (`src/Shell`), a pure step split out
  like `ModalShortcuts` so the rule is tested. With Help or the accent picker open, the press is swallowed
  and nothing happens. While a shortcut capture is armed, the key reaches the capture box and the mouse
  press is left alone. While a text box has focus, neither input navigates. That is the case that needed
  the guard on the mouse: File Explorer declines its folder back while the path box is open, so an
  unguarded button press fell through to page Back and left the page mid-edit.

**A horizontal bar is as tall as its content, not a fixed height.** It used to be 64px (54 collapsed)
times the text scale, but on a top or bottom bar only the labels grow with the text — the icons, the
avatar and the logo do not — so at 150 % a ~96px bar held ~50px of content and read as an empty band
above and below it. It now has no `Height` at all, and its footer drops to `14,6` padding so the
avatar does not out-grow the item rows. The drop preview cannot measure a bar that is not horizontal
yet, so `RailThickness(horizontal: true)` answers the height the view last reported
(`ReportBarHeight`, from the rail's `SizeChanged`), and `HorizontalBarEstimate` (45) until there is
one. A text-scale or collapse change made while the bar is vertical discards the report, since the
labels change height with both; a horizontal bar reports its new height itself. The estimate is a
preview only — the bar itself never reads it. The band is multiplied by the interface size
(`UiScale`), because the overlay it is drawn in sits outside the scale host.

**The bar folds to icons at one derived breakpoint, `AutoCollapseThreshold`** (work item 48). A
vertical rail folds when the page beside it would drop under `MinPageWidth` (772), counting the rail
at its text-scaled width: 1008px at 100 %, the width Fluent's NavigationView leaves its expanded mode
at. It used to be a flat 820 that ignored text size, so at 200 % text a 472px rail kept its labels
until the page was down to ~350px — the window felt cramped long before the rail adapted. A
horizontal bar folds where its **labeled items stop fitting**, measured rather than guessed: after each
layout pass the view reports how far the strip's **desired** width overruns its viewport
(`ReportLabelOverflow`), and the fold point is the window's current width plus that overrun — the width
at which the strip's scroll bar would appear. **Measured as an overrun against the window, not as the
bar's own width:** the window's frame keeps the bar a few pixels narrower than the window width the
threshold is compared with, and a first version built the need from the bar and let the labels
overflow into a scroll bar for ~5px before the fold. **Not the scroller's `Extent` either:** Avalonia
stretches the content to at least the viewport, so while the labels fit the extent equals the
viewport. Nor `ScrollChanged`, which does not fire while a pinned extent hides a change in the labels'
width. That can only be measured while the labels are showing, so until an expanded horizontal bar has
been laid out — and after a text-size or interface-size change — it uses the vertical breakpoint. The
threshold is re-tested on a width, interface-size, text-size or dock change; the crossing rule
still lets an explicit toggle stick.

- **Active Connections pager.** `« ‹ 1 2 3 4 › »` — the numbered `PageLink`s with **first/prev/next/last
arrows** bracketing them. The arrows are **stable `[RelayCommand]`s on the view model, deliberately NOT
`PageLinks` entries**: that collection is cleared and rebuilt on every 2.5s connections poll, so anything
living in it would be torn down twenty-four times a minute. All four route through the **same
`TryGoToPage`** the `Ctrl+←`/`Ctrl+→` shortcuts use, so keyboard and mouse cannot disagree, and page maths
stays in `PagerMath`. `HasPreviousPage`/`HasNextPage` drive `CanExecute` and are refreshed in
`RebuildPageLinks`; **the failure path must reset them by hand** (unlike `PageLinks`, stable commands
survive a `Clear()`, so an unavailable list would otherwise keep a live pager over nothing). Styled
`Button.pageArrow`, which copies File Explorer's `navBtn` disabled treatment — dim the glyph, keep the
surface transparent — because Fluent's default disabled state paints a filled box. **The skip pair is
filled and the step pair is stroked, on purpose.** First/last draw `Icons.CaretFirst`/`CaretLast` — a
Caret-family triangle against a filled stop-bar rectangle, as `Path.filled` — because the stroked
bar-and-chevron read as a letter and sat apart from the app's one disclosure glyph. Prev/next stay stroked
chevrons: a single step is not a skip, and the pair is left alone until a second reason to change it. The
bar is a closed rectangle, not a stroke, so one `Fill` colors the whole mark and the disabled dim (an
`Opacity`) needs no per-geometry case. Geometry rather than a font glyph, so it renders the same on
Windows and Linux. No ellipsis: the
provider's 1000-row cap over a page size of 100 means at most ten numbers, which fit on one row.

- **Network type follows the shared scale.** Each Network text element takes the rung its equivalent
elsewhere uses: connection rows (process, remote address, state, protocol) are **Body**, as the Processes
and Storage table rows are; headers are the shared `colHead`; IP Configuration is the shared `InfoRow`;
adapter name/description match the Performance device cards; the console is Caption like the Toolkit log.
Nothing is a literal. Three things around the text had to learn to grow with it, because a fixed size
holding scaled text is where Text size breaks: the **connection row** and the **pager buttons** use
`MinHeight` rather than `Height`; the **console's line height is derived from its font size**
(`ConsoleCapacity.LineHeightFor`, 1.25x, so 15 at the default) instead of a literal 15, and the capacity
it reports is re-derived when the size changes — a fixed 15 overlapped the lines at 200 %. The **connections table drops columns as it narrows or the text grows**
(`ConnectionsTableLayout`: Protocol, then State, then Remote address; Process stays), its minimums scaled by
the text size, and every cell ellipsizes inside its own column so values and headers never run into the next.
The Throughput readouts wrap onto a second line before they would meet the peak caption, and the Ping/DNS
field and its button use minimum heights so they grow together. The Throughput caption wraps, as it is a
short sentence. **The console text is clipped by design, not wrapped**: it is a fixed-width terminal whose
line count is the capacity arithmetic, so a wrapped line would break `ConsoleCapacity`; a long line is cut
at the box edge like a real terminal. The page size
(100 rows) and the table's 240px body cap do not depend on row height: the body scrolls. Pager step
arrows are `IconSizeSmall`, like other row-level icon buttons.

- **Cross-tab jumps from Performance.** The Performance detail header carries a **"View in …" link** to the
tab that owns the selected device: a disk row to **Storage** (selecting that drive), the network row to
**Network** (flashing that adapter), and CPU/Memory/GPU to **Hardware** (tab only — it is a static spec
sheet with nothing to select). Built on the **`ToolkitViewModel.FileExplorerRevealRequested` shape**, and
that is the rule: `PerformanceViewModel` raises `StorageRevealRequested(int)` /
`NetworkRevealRequested(string)` / `HardwareRevealRequested`, naming a device and **nothing about which
tab shows it** — only `MainWindowViewModel` knows the wiring. Payloads are identities the destinations
already key on (the physical disk number, the adapter's friendly name), and the disk number match is exact
by construction: `DeviceInventory` names disk rows from the same `StorageComposer.Compose` the Storage
cards use. `ResourceRow` stays a data model — it carries a `ResourceLink` (label + command) built by the
view model, never routing of its own. **Both destinations load asynchronously from their constructors**, so
each needs the pending-slot treatment: `StorageViewModel._pendingReveal` is drained in `SelectDefaultDrive`
(outranking both the previous-disk and system-disk defaults), and `NetworkViewModel` re-raises after
`LoadAdaptersAsync`. A name or disk that matches nothing **degrades to a plain navigate**, never a failed
jump. The link is a new shared **`Button.link`** style (accent text + arrow) rather than a clickable title:
a bare title offers no resting cue that it goes anywhere.

## Window chrome

On Windows the window draws its own title bar — the app mark and the title on the shell's sidebar
surface — while Windows keeps owning everything a title bar *does*: drag, snap, the snap zones,
Win+arrows, double-click to maximize and the Windows 11 snap flyout. Any window opts in with
`WindowChrome.Custom="True"`, the `AppWindowDecorations` theme and a `TitleBar` at the top of its content
(`src/Shared/Controls`, `src/Shared/Styles/WindowChrome.axaml`). The spec and the manual checklist are
[specs/custom-title-bar.md](specs/custom-title-bar.md).

**How Avalonia 12.1.2 does it, read from its source rather than remembered from 11:**
- `ExtendClientAreaToDecorationsHint` is the switch; `ExtendClientAreaChromeHints` is gone. On Win32 an
  extended window gets **Avalonia-drawn** caption buttons (`WindowDrawnDecorations`, themed through
  `Window.WindowDecorationsTheme`), not DWM's: the frame is extended by 0–1 px only, and Close is greyed
  in the system menu.
- `WindowDecorationProperties.ElementRole` is what the OS sees. Avalonia answers `WM_NCHITTEST` by walking
  up from the topmost hit visual to the first element with a role: `TitleBar` → `HTCAPTION`, the three
  caption roles → `HTMINBUTTON` / `HTMAXBUTTON` / `HTCLOSE`. **An element with no role anywhere above it
  answers `HTCLIENT`** (the Win32 fallback's default), so anything hit-testable in the caption band steals
  the caption unless it or an ancestor is marked. That is why the whole bar carries the role.
- `HTCAPTION` hands the gesture to `DefWindowProc`, which is what makes snap native. `BeginMoveDrag` from
  a pointer handler is the approach this avoids: no double-click, and snap by imitation.
- `WindowDecorationMargin.Top` is the drawn title bar's height (the theme's `DefaultTitleBarHeight`), and
  the bar is sized from it. `OffScreenMargin` is always zero on Win32 in 12.x — `WM_NCCALCSIZE` already
  pulls a maximized client area on screen — but the bar adds it anyway.

**Decisions that must not be undone:**
- **The bar sits outside the `ScaleHost`.** The caption buttons are drawn at the OS's scale; a bar that
  followed the interface size would stop lining up with them. It is the one surface in the window that
  interface size does not reach, and that is deliberate. Its text still follows text size, and the bar's
  height is a minimum so larger text grows it rather than clipping.
- **Windows only, and not under a Windows contrast theme.** Off Windows the hint is never set and the
  bar hides, so Linux keeps its window manager's title bar. Under a Windows contrast theme the OS caption
  comes back, drawn in the user's own contrast colors — re-decided on `ColorValuesChanged`. The app's
  *own* high-contrast variants keep the custom bar, whose caption buttons take the palette's text ramp and
  hover overlays.
- **The theme replaces Fluent's.** Fluent's has no high-contrast colors and paints a second title over the
  window content. Close turns Windows' own red in every theme.
- **SC_CLOSE is honored by hand while extended.** Avalonia greys Close in the system menu, and Windows
  ignores `SC_CLOSE` while that item is disabled — which is how the taskbar's "Close window", its
  thumbnail × and Alt+F4 all arrive. A `Win32Properties.AddWndProcHookCallback` hook, which runs before
  Avalonia's own window procedure, catches it, closes the window the ordinary way and swallows the command.
  A bubbling Alt+F4 key handler backs it up for the case where Windows drops the key before it becomes
  `SC_CLOSE`; it marks the key handled, so the two cannot both fire. `Win32Properties` is unannotated and
  inert off Windows, so neither needs a platform attribute.
- **The window minimum counts the bar.** It sits inside the client area, which is what `MinHeight`
  bounds, so `MainWindow` reports `TitleBarRules.Reserved` to the view model and the minimum is the scaled
  page height plus that — the real decoration margin, and 0 where the system title bar is outside.

**The brand is the reflection D in `docs/brand`, the source of record.** `Assets/dashdetective.ico` is
that mark at 16–256 px (BMP frames to 48, PNG above); the window, tray and tray notice load it, and the
csproj's `ApplicationIcon` stamps it into the exe. In the app the mark is drawn only by `BrandMark`
(title bar, nav brand, accent preview), filled `AccentDeep`:

- **The mark follows the accent; the icon does not.** The asset's `#0084c7` is Blue's deep shade, so the
  default is the asset exactly and a custom accent re-tints the mark. The OS caches
  the icon, so it stays the brand blue.
- **A very dark custom accent dims the mark on a dark surface.** `DeepFloor` lifts the shade off black and
  `AccentGuard` warns; neither corrects it, the same recorded cost as the accent's other fills.
- **The nav keeps live text beside the mark**, not the outlined wordmark: text follows the type ladder,
  the theme and a screen reader, and the outline is fixed-size near-black.

**Known gaps:**
- **Alt+Space does not open the system menu.** Avalonia swallows keyboard `SC_KEYMENU` in its window
  procedure (upstream issue 14545, open), extended or not.
- **Right-clicking the bar does not open the system menu.** Upstream added that after 12.1.2 (PR 21630).
- The system menu's Close stays greyed while extended, though every close path above works.
- The nav bar's drag-to-dock band is measured against the whole window, so its Top band draws over the
  title bar rather than beneath it.
- A disabled caption button would read as enabled in the app's high-contrast variants, where `TextFaint`
  equals `TextPrimary`. None is ever disabled today.
- With the nav bar docked Left, the app mark and name now appear twice, in the title bar and the nav
  brand — a judgment call left open.
- There is no `PART_TitleBar` in the theme, so the "AvaloniaTitleBar" automation element Fluent's theme
  exposes is gone.

## Dashboard

The **CPU, Memory, GPU, Storage and Network surfaces are live and functional**. CPU:
the CPU `StatCard`, the "CPU Utilization" panel, and the System Information **CPU** and **Cores**
rows. Memory: the Memory `StatCard`, the "Memory Utilization" panel, and the System
Information **RAM** row all read the real machine. GPU: one live GPU `StatCard` **per physical
adapter** (utilisation % + sparkline via PDH `\GPU Engine`, attributed by adapter LUID; adapters named
via DXGI in `GpuAdapterProvider`) and the System Information **GPU** row listing every adapter. GPU
**temperature** is now read live, but on the **Performance** tab only — appending it to this card's
caption is unbuilt Dashboard UI work (see *Deferred work* above). The cards carry **no alert bell**, on
purpose: they are entry points into Performance, where the bells are (see *Settings → Alert bells*).
Storage: the Storage `StatCard` shows live disk
**Active time %** (headline value + sparkline, both from PDH `\PhysicalDisk(_Total)\% Idle Time`
as `100 − idle`), with a system-drive capacity caption (`used / total` via `System.IO.DriveInfo`,
no WMI). Each GPU and disk card is built on `Placeholders.NoReading` with no unit and keeps it until
its sampler reports, so an inert or unsupported sampler shows "—" rather than an idle 0; the Performance
tab's disk rows and their Active / Read / Write / Response tiles follow the same rule. Network: the Network `StatCard` and the "Network Throughput" panel show live download/upload
in **Mbps** (dual series on one shared scale + gradient fill, keyed by a `ChartLegend`) with a live
adapter-name caption, via `NetworkUsageSampler` (managed `System.Net.NetworkInformation`, no P/Invoke —
see the sampler note in *Folder Structure*). Every chart on the page states its own scale: the three
panels carry a caption, value labels, the time range and a cold-start line, and each card carries its
axis ends — see *Charting conventions* under *Theming* for which chart gets what, and why. System Information: the whole panel now reads the real machine — **OS** edition +
feature update (WMI `Win32_OperatingSystem.Caption` + registry `DisplayVersion`), **Device**
(`Environment.MachineName`), **BIOS** (`Win32_BIOS`), **Motherboard** (`Win32_BaseBoard`), **Build**
(registry `CurrentBuild` + `UBR`), and a live-updating **Uptime** (`Environment.TickCount64` on a 30 s
timer) — with the static facts loaded once at startup by `SystemInfoProvider` (WMI + registry, async);
the old "Updated N min ago" label was removed. **With this, every surface on the Dashboard page is now
live — nothing on it is static mock** (Settings is now partly live — see the Settings bullet). The shell **toolbar**
(top-right) is also fully wired: a live **clock** (`MainWindowViewModel` `DispatcherTimer`, re-aimed at the next second or minute boundary;
its `TextBlock` has a fixed `Width` + centred text so the proportional-font time string reserves constant
space and ticking never reflows the toolbar),
a **Live** pill that pauses/resumes all sampling (`DashboardViewModel.SetLive`), a **Refresh** button
that now refreshes **whichever page is active** through the `IRefreshablePage` marker interface
(`src/Shared`) — on the Dashboard it forces an immediate re-read of every metric + static provider
(`DashboardViewModel.RefreshNow`), on the File Explorer it reloads the current folder, and pages that
don't implement it (Settings) simply ignore it (`MainWindowViewModel.Refresh` routes via
`CurrentPage as IRefreshablePage`) — and an **Export** button that saves a plain-text diagnostics report via the native file-save dialog
(`DashboardViewModel.BuildDiagnosticsReport`; the dialog is owned by `MainWindow.axaml.cs` since it
needs the window's `TopLevel`). Export uses the in-box `Avalonia.Platform.Storage` picker — no new
package.

**Every graph on the page is a link into Performance.** The three chart widgets and each stat card open
their own device on the Performance tab, so a GPU or a specific disk card lands on that device's row
rather than on whichever row was last selected there. Cards carry the `DeviceIds` id they were built
from, and the page raises it without knowing which tab shows it — the shell wires that, the same way it
does for the jumps in the other direction. The affordance is the chart itself, a `DashboardLink`
(below) that adds a hand cursor, a hover tint and keyboard activation; the **widget header is
untouched**, so the drag and its double-tap fold behave as they did. A card's tooltip leads with its
no-reading note when it has one and keeps the open hint on the line below, since the double click is
not otherwise discoverable.

**Leaving the page takes a double click** (work item 68). A single click on a card or a chart does
nothing; a double click, or Enter/Space on the focused card or chart, opens it. Each is a
`DashboardLink` — a `Button` that styles as one (`StyleKeyOverride`), so `Button.bare`, the hover tint
and the tooltip-to-name rule still apply — whose `OnClick` tells a pointer click from a key press and
routes both, and `DoubleTapped`, through one gate (`Respond`). The pointer state is cleared on release
and on capture loss, so a later keyboard press or UI Automation Invoke is never misread as a pointer
click. Its two pointer clicks never reach the command, so a double click opens exactly once. Tooltips
say so (*Double-click to open … in Performance*); the **accessible names do not** (*Open CPU in
Performance*), because a keyboard or screen-reader user presses Enter, and a card's name is its heading
and reading. A card's drag does not compete with it: the drag starts only once a press moves past the
threshold, and a double click does not move. The charts' drag lives on the widget header, which the gate
does not touch. Nothing else in the app changed:
buttons and links such as *View in Hardware* are explicit controls and keep a single click.

**The stat cards reorder among themselves, and only there** (work item 15). The card row and the charts
below it are two separate flows: a card is dragged along its own row (or its own rows, once it wraps) and
cannot reach the charts, and a chart cannot be dropped into the card row. Four decisions:

- **The row is its own strip, saved under `dashboard.cards`**, beside the board's `dashboard`. Both are
  `SavedOrder`s on the page, so the Settings *Layout* card's reset and `Ctrl+Shift+←/→` reach the cards
  through the existing paths, and the drag's slide and Reduce motion come from `ReorderablePanel` as on
  every other strip.
- **The whole `DashboardLink` is the grip** (`DragGrip="Marked"` with `Reorder.IsGrip` on the link),
  because a card is a button and `ReorderGrip.Item` refuses a press on one. The drag captures only past
  the threshold, which cancels the button's own press, so a still press is the link's as before.
- **The held card is confined to the row** (`ConfineDrag`), so it cannot be drawn over a chart it can
  never land on.
- **The row has no widget id, and a child with none is a fixed point** (`ChildOrder.Move`): a chart dragged
  over it stops below it, and a keyboard move that falls through from the row's last card to the board does
  not carry the whole row in among the charts.

A card's id is its device id, except a GPU's, which goes by its label — "GPU" alone, "GPU 0", "GPU 1" once
there are several — because the device id carries the adapter LUID, which Windows mints again every boot. A
GPU count that changes between runs renames them, so their saved slots are dropped and they return to their
declared place among the cards; nothing else in the order moves.

## Universal search

**Fully live**. The toolbar box (`Ctrl+F`) searches
seven categories at once and navigates to whatever is picked, revealing it in place.
- **Structure** (`src/Shell/Search/`). `SearchRanker` scores a term against text in four tiers kept
  200 apart (exact / prefix / word-start / anywhere) with a closeness bonus capped below 100, so a
  tier can never be crossed. `SearchAggregator` fans one query out to independent `ISearchProvider`s,
  merges and caps what comes back, and discards an answer whose term the user has already typed past.
  A provider that throws costs its own category and nothing else.
- **Providers.** Pages (over the live nav items), Settings (over `SettingCatalog`), Shortcuts (over
  `ShortcutBindings.HelpGroups`, so a result already knows its scope and the keys currently bound), Toolkit (over
  `ToolkitViewModel.AllEntries`, ranking the command text above its description), Help (over
  `HelpContent`'s page tour and tips, so the prose that explains a feature is findable and not just the
  key that fires it), Processes (over the Processes tab's existing snapshot — no extra enumeration —
  folding a multi-process app into one row), and Files.
- **Jumping.** There is **no routing layer**. Each provider takes a "go there" callback built in
  `MainWindowViewModel` (the one class already holding every page), which navigates and then calls a
  small public `Reveal(...)` on the page. Settings rows carry their `SettingId` as their `Tag`, so
  the view finds the row to `BringIntoView()` and flash without a name-to-control switch; Toolkit
  rows do the same with the command string.
- **Revealing onto a page that isn't built yet (gotcha).** The shell navigates and reveals in one
  breath, so a page hosted in the **bounded self-scrolling `ContentControl`** does not exist when
  `Reveal(...)` is called — its child is built on the next layout pass, and an event raised there and
  then reaches no subscriber. Settings is unaffected (it sits in the scrolling host), which is why
  the plain event seam works there. `ToolkitViewModel` therefore **stores the pending reveal** and
  only nudges the event; the view drains it both when it attaches and when the event fires, so
  whichever happens first wins. Copy that shape for any future `ISelfScrollingPage` reveal.
- **File search** (`src/Services/Search/`). Prefers the Windows index (`Search.CollatorDSO` via
  `System.Data.OleDb`), falling back to a capped, cancellable breadth-first scan. `IFileSearch`
  separates *cannot answer* (null) from *found nothing* (empty) — only the former falls back. The
  term is inlined into the SQL because the provider will not bind parameters inside `CONTAINS`, so
  `SearchTermEscaper` owns that escaping alone and is tested apart from the query it feeds.
- **Completion.** `GhostCompletionBox` (`src/Shared/Controls/`) draws the rest of a suggestion after
  the caret for `Tab` to accept, used by the search box, the address bar and the process filter.
  `PrefixCompleter` is the shared rule: one match completes fully, several complete only as far as
  they agree.
- **The box's width.** Bounded 180–400, never sized to its content. `SearchField` takes the room the
  toolbar offers and refuses to measure its own text, so a long term, a ghost completion or the clear
  × appearing cannot reflow the toolbar or move the box's left edge; it still gives ground to 180 on a
  narrow window so the title and actions keep their room. The dropdown's width binding therefore
  follows something stable. The Processes filter is capped at 360 by the same rule.
- **The dropdown.** The results list is a `ListBox`, which template-binds its
  scroller's `AllowAutoHide`, so the app-wide pin never reached it: the bar auto-hid to a line and
  expanded back over the rows on hover. It is pinned beside the `TreeView` in `SharedStyles.axaml`,
  and the rows take `ScrollGutter` as the list's `Padding` — which its template applies as the items
  presenter's `Margin`, inside the scroll extent.
- **The dropdown's size and place.** A solid bar plus that gutter costs about 30px, which leaves a
  result unreadable at the box's own 180px floor, so the popup's `Border` carries a `MinWidth` of 320
  — inside the `ScaleHost`, beside the width binding, because `Bounds` are pre-transform. It is
  placed `BottomEdgeAlignedRight`, so a popup wider than the box grows leftwards instead of laying
  itself over the toolbar actions. The clear ×'s tooltip is switched off while the results are
  showing, since they open directly beneath a pointer the expand button has already left there.
- **Enter during the debounce.** The list on screen still answers the previous term until the debounce
  fires, so Enter in the same burst as the typing must not open its highlighted row (it opened the top
  recent). Enter with a pending term runs the query for the typed text at once and opens that run's top
  result when it lands; a further keystroke, `Close`, `Clear` or a dismissal drops the pending open, and
  a run with no results opens nothing. Enter on a settled list, and a click on a row, are unchanged.
  Esc stops the debounce too, and Enter on a closed dropdown opens nothing; reopening the box (Ctrl+F
  or a click) reruns a term Esc cut short rather than showing the older rows.
- **The dropdown's open state has one source of truth.** `Popup.IsOpen` is bound **TwoWay** because
  Avalonia 12 binds it OneWay by default and the popup can close itself, which a OneWay binding never
  reports: the view model stayed "open" and every later open was a no-op until a restart (work item 66).
  Picking a recent triggered it — focus sat in the popup, was restored to the box during the close, and
  the box's `GotFocus` re-opened the dropdown re-entrantly. `NotifyFocused` therefore ignores focus
  that arrives while `IsOpen` is being written false. Do not make the binding OneWay again or re-open
  from a focus handler without that guard.
- **Focus leaving the box puts the dropdown away** (work item 100). The popup is not light-dismiss and
  the outside-click watcher only hears presses, so tabbing out left it open over every page, with the
  Search scope taking the bare arrow keys app-wide until Esc. When focus lands on anything but the box or
  the popup, `NotifyFocusLeft` closes it as Esc does, keeping the term, and collapses an empty field. A
  press on a result row moves focus into the popup, which is why the popup is excluded.
- **Recents.** The last eight things opened, persisted through `AppSettings.RecentSearches` as one
  opaque string. Opening one re-runs the search and matches by identity, so an entry naming a deleted
  file or an exited process drops itself rather than promising something that no longer works.

## Settings

**Fully live**.
- **Appearance.** The **Theme** segmented control (Dark / Light / System) and the **Graph colors**
  swatches are data-bound to `SettingsViewModel` and applied at runtime through a single
  `ThemeService` (see *Theming* below). The Graph colors row's **first** swatch is a "Default"
  (multi-colour) option — a 2×2 four-colour square that restores the authored per-series palette; the
  four single-hue swatches hand the graphs a palette **derived** from that hue, each metric keeping a hue
  of its own. **Charts only, on purpose:** the row was "Accent color" and recoloured the highlights too,
  which made it a theme rather than an accent. It no longer touches buttons, selection, navigation or the
  logo — that is the **Accent color** row's job, below. The name avoids clashing with **Theme**, and its
  search keywords leave out "accent", which belongs to the accent row. A settings file saved under
  the old `AccentName` key carries over: `AppSettings.EffectiveGraphColorsName` falls back to it, and the
  next save writes `GraphColorsName` only, so choosing Default later cannot resurrect the old choice.
  The **Clock format** segments (24-hour / 12-hour) are a `ClockFormatOption` on the `ThemeOption`
  pattern. The shell pushes the choice to the two places that show a wall-clock time — the toolbar
  clock and the Toolkit Execution Log — through `TimeOfDayFormatter` (`src/Shared`), the same way it
  pushes the NVIDIA opt-in to the GPU pages. **Display only, deliberately:** export file names, the
  report's `Generated:` line, the exported Toolkit transcript and `Log.cs` all stay 24-hour, so files
  remain sortable and machine-parseable. `ToolkitLogEntry` keeps its raw `DateTime` alongside the
  formatted string so rows already on screen re-stamp when the preference changes, and the toolbar
  clock's fixed width is sized for the wider 12-hour string so switching does not reflow the toolbar.
  **Show seconds** (`AppSettings.ClockShowSeconds`, a toggle under Clock format, default on so existing
  installs see no change) applies to both formats but to the **toolbar clock only**: the Toolkit log keeps
  seconds (`TimeOfDayFormatter.Format` defaults the flag on) because they order commands run together.
  The clock timer is not a fixed 1 s tick: `UpdateClock` re-aims it each time at
  `TimeOfDayFormatter.DelayToNextTick`, the next second boundary or, without seconds, the next minute
  boundary, so a minute-only clock flips exactly on the minute and wakes once a minute rather than
  polling every second, with a 5 ms `TickCushion` so a tick that fires early cannot repaint the old
  minute. Keep the re-aim in `UpdateClock` — a fixed interval would put the flip up to a minute late.
  The cost: with seconds off, a manual system-clock change can take up to a minute to show. The `init` default of `true` is load-bearing (see the `SettingsStore.Load` merge rule).
- **Accent color.** The row is one swatch of the accent in force; pressing it opens a **modal picker**
  (`AccentPickerOverlay`): a hue/saturation wheel, a brightness bar, a hex field, a before/after chip, and
  the draft previewed in a **Dark and a Light strip** side by side. Any colour can be picked; blue is the
  default and the only authored one. Decisions inside it:
  - **Preview, then Apply.** Nothing reaches the app until Apply. Cancel, the ×, and Esc discard the draft;
    **Revert to default** only drafts Blue. The backdrop dismisses **only with nothing pending**, so a stray
    click cannot lose a pick, and Open while already open does nothing for the same reason.
  - **Hosted by the shell beside Help**, not inside the page, so its scrim covers the nav bar and the page
    cannot scroll it away. The shortcut chain treats it as modal — every shortcut is swallowed and Esc
    cancels — **except Enter**, which falls through so a focused button still presses. Tab cycles inside
    the card; the wheel takes focus on open and the row's swatch gets it back on close. The body scrolls,
    so the footer stays reachable at 200 % in a short window. **The card fits its window by the shared
    `modalCard` style**, the same one Help uses (see *Help*).
  - **The strips are the real shared styles**, not imitations. `AccentPreviewScope` is a
    `ThemeVariantScope` that writes the draft into its own `Resources` through `AccentResources`, the same
    key list `ThemeService` writes to the application; the accent keys are top-level, so a subtree can
    shadow them. **It re-asserts its variant whenever the app's theme changes**: after a runtime switch,
    inline `{DynamicResource}` theme keys inside the scope resolved against the app's variant while style
    setters did not, and only a screenshot after a toggle caught it.
  - **Lightness is free.** The fill is exactly the chosen colour; on-accent and accent text are corrected
    by `AccentTone` (see *The accent is one colour, and a ladder*); a fill that falls under 1.5:1 on a
    theme's surfaces is **warned about, not corrected** (`AccentGuard`), since correcting it would change
    the colour the user chose.
  - **The wheel and bar are code-only controls** on one `ColorPickSurface` base, with the maths in
    `ColorPickerGeometry`. Hue 0 is at the top running clockwise, because that is how
    `ConicGradientBrush` draws. Every hue is wrapped before it reaches `HsvColor.ToRgb`, **whose own wrap
    loops forever on a huge value**.
  - **Persisted as `AccentColor`** (`#rrggbb`, `null` for Blue) — never under the old `AccentName` key,
    which a pre-Graph-colors file uses for chart colours. It never touches a chart, and Graph colors never
    touch it.
- **Monitoring.** The **Refresh interval** segments (0.5 / 1 / 2 / 5 s) are real `IntervalOption`
  selectable-item VMs (the `ThemeOption` pattern); selecting one calls
  `SystemMetricsService.SetInterval`, which retimes **only** the five 1 Hz metric channels — the
  coarse timers stay coarse (Dashboard uptime 30 s; Network adapters 5 s / connections 2.5 s /
  ping 2 s are NOT retimed). The three toggles are real templated `ToggleButton`s (shared
  `ToggleButton.toggle` style in `SharedStyles.axaml`, pixel-matching the old mock): **Resource
  alerts** (the master switch for the Alerts card below and every alert bell), **Show in system tray**, **Launch at startup**.
  **Launch at startup** writes the HKCU `…\Run` value via `IStartupRegistration`
  (`src/Services/Startup`, soft-failing). It reads **disabled** when Task Manager's `StartupApproved`
  switch (Windows) or GNOME's `X-GNOME-Autostart-enabled=false` (Linux) turned the entry off, and turning
  the toggle on clears that state.
- **Keyboard.** The rebinding list for every shortcut, rendered from the live bindings. Written up
  under *Keyboard shortcuts* below, since the behaviour is the shortcut layer's rather than this
  page's.
- **Alerts.** Six rows — CPU, memory, GPU and disk-activity thresholds, a low-free-space threshold, and
  how long a breach must last — each a **typed whole number with its unit beside it** (`NumericField`).
  **Thresholds only:** whether each resource is watched is switched by an **alert bell on the resource
  itself** (see *Alert bells* below), so turning one off never means leaving what you were looking at, and
  each row's description says where its bell is. Runs of preset segments were tried first and pushed the
  description text into a narrow column that truncated it; a threshold is also a number people want to
  state rather than pick from a shortlist. **The switch and the number are separate values on purpose**:
  the service encodes "not watched" as `0`, and storing only that would forget a threshold the moment it
  was switched off — so GPU ships *off, with 90 already in the box*, and re-enabling restores what was
  chosen. The number stays editable whether or not its bell is on, so it can be tuned before switching
  the alert on. `ResourceAlertOptions.From` folds the pair back into the zero-means-off contract, so the
  watcher never learns that there are two controls. Every row is disabled on the whole `Border` while
  the master toggle is off, the `CanUseTray` idiom. `ResourceAlertWatcher`
  (`src/Services/SystemMetrics`) owns the logic, deliberately **outside** `SystemMetricsService`, which stays
  a pure fan-out of the three shared feeds: GPU and disk have no shared feed there because an aggregate
  across devices would report an average under one device's name. The watcher reads them anyway without
  breaking that rule — it owns its own samplers (their contracts require it) and takes the **worst device,
  named in the banner**. Three decisions worth keeping: the sustain window is **seconds converted against
  the live interval**, not a sample count (the old fixed 10 samples silently meant 5 s at the 0.5 s cadence
  and 50 s at the 5 s one); **GPU and disk activity default off**, because sustained saturation of either is
  what games, renders and large copies look like; and free space **skips unlettered volumes**, because
  Recovery/EFI partitions sit near-full by design and alerting on them is a banner that never clears. The
  shell shows the inline warning below the toolbar, with copy built from the breach (`×` dismisses the
  current one; a different resource taking over clears the dismissal). The message trims with an
  ellipsis and carries its full text on a tooltip, as the confirmation does (work item 148): it names the
  worst device, which can be long, and untrimmed it ran under the `×` on a narrow window or at large text.
- **Alert bells.** The five per-resource on/off flags (`AlertCpuEnabled` … `AlertLowDiskFreeEnabled`, the
  existing keys) are one `AlertSwitches` instance (`src/Services/SystemMetrics`) that the shell builds and
  hands to the pages, so a flip anywhere is the state it persists and re-arms the watcher from — at once,
  with no restart. Drawn by the shared `AlertBell` control (`src/Shared/Controls`): a filled bell when on,
  an outlined bell struck through when off, so the state is in the shape rather than in a color. Placement:
  - **Performance** — in the detail header beside the device's name: CPU, Memory, every GPU (one shared
    GPU flag) and every disk (one shared disk-activity flag). The network adapter has no alert, so no bell.
  - **Storage** — on every drive card's header, beside the health pill: the low-free-space flag, shared
    by every drive, since it sits over the usage bar it is about.
  - **Dashboard — none, deliberately.** Its cards are entry points into Performance, and a bell on each
    would clutter the one page meant to be read at a glance.
  - The **tooltip is the accessible name** and states the state, the live rule (threshold and wait, from
    the current settings) and what a click does; "any GPU" / "any drive" says the one flag covers them all.
    Set on the control itself, because the app's tooltip-as-name style matches the exact type `Button` and
    never reaches a `ToggleButton`.
  - **A flip changes only its own metric.** Every Settings edit and every flip re-applies the whole
    option set, and the watcher used to clear all five streaks on each — so flipping the GPU bell hid a
    low-space banner on screen until the next minute's read, and un-did its dismissal. It now clears only
    the metrics whose threshold changed (every usage streak if the wait did), and switching low space on
    reads the volumes at once instead of on its 60-second timer.
  - **Master switch off** (Resource alerts, under Monitoring) disables every bell, which keeps showing its
    state and says in its tooltip, shown on a disabled control, that alerts are off in Settings.
- **System tray.** A `TrayIcon` declared in `App.axaml` (Show / Exit menu, wired in `App.axaml.cs`);
  with the setting on, closing the window hides to tray (`MainWindow.OnClosing`) instead of exiting.
  Real exit still runs the composition root's disposal.
- **Layout.** One button, **Reset widget placements**, putting every page's dragged widgets and cards
  back in the order its markup declares — Dashboard, Network, Storage, Hardware, the Processes summary
  tiles and both Performance strips. It is **order only**: folded cards and the Processes column order
  are separate preferences with their own controls, and the label says placements for that reason. The
  mechanism is that the shell clears every `SavedOrder`, because an **empty order is what a panel reads
  as a reset** — `ChildOrder.ApplySaved` treats an empty save as "nothing to apply" and deliberately
  leaves the permutation in place, so `ChildOrder.Reset` is the way home and `ReorderablePanel` routes to
  it. Nothing extra persists: the shell already subscribes to every `SavedOrder.Changed`, and
  `EncodeWidgetOrders` drops an empty one, so the stored string collapses to `""`. The button is
  **ungated**, like the Processes tab's "Reset column order" and unlike "Restore default shortcuts": the
  shell cannot cheaply answer "is any page still on its declared order", and a button that vanishes is
  worse than one that does nothing. The reset is the shell's `Action`, handed to `SettingsViewModel` the
  way `buildReport` and `buildMetricsCsv` already are — the orders are the shell's, and Settings is
  deliberately not itself reorderable.
- **Confirmations.** Every action on this page that changes something out of sight now says so, in a
  green banner in the resource alert's slot that takes itself down after five seconds — "Reset widget
  placements", "Restore default shortcuts", a per-row shortcut reset, "Copy diagnostics", and both
  exports, which name the path they wrote. Three decisions: a command that **returns early confirms
  nothing** (restoring shortcuts with none rebound, a copy the clipboard refused), so a banner never
  claims something that did not happen; the copy lives in `Notices` rather than at the call sites,
  because four sites announce a saved export; and the colour is the **fixed status green**, not the
  accent — an accent-following banner turns red for a user who picked red, and a red success message
  reads as an error. The toolbar Export and the Toolkit log export confirm the same way, since all four
  go through the one `FileSave`, which now returns the path it wrote.
- **Folding a card.** Every card on this page carries a header chevron and folds shut, and the state
  **persists with no "remember" toggle** — unlike the Processes tab's folded sections, where folding is
  usually a glance rather than a preference; a settings card that is folded is a layout choice. Written
  up under *Widget system* below, since the affordance is the widget layer's. One decision belongs here
  though: **`Reveal` expands the card before the view looks for the row.** A folded card's body is never
  measured, so its rows are never realized, and `SettingsView.FindRow` walks the visual tree for a `Tag`
  — without the expand, every search jump into a folded card would fail silently, and no code-behind fix
  is possible because there is nothing in the tree to walk up from. `SettingCards` maps a catalog
  **section** (not an id) to the card's `WidgetId`, so there is no third table to keep in step with the
  enum.
- **Export & Data.** **Copy diagnostics** → clipboard (as text); **Export report** → the system
  snapshot as **text, JSON, Markdown, HTML or CSV**, picked in the native dialog's own type list; **Export
  CSV** → the rolling 60-sample metric histories, a different artifact from the report and so still its
  own button. The report is a `DiagnosticsReport` — sections of key/value rows — built by
  `MainWindowViewModel.BuildReportModel` from `DashboardViewModel.GetReportSections` plus the read-only
  accessors on Hardware, Network and Storage; each format is a renderer over that one model. Three
  decisions worth keeping: the **text format is pinned byte for byte by a test**, so an existing saved
  report and a new one still diff cleanly; the format comes from the **chosen filename**, not the picked
  filter, because Avalonia does not report the latter and a typed extension should win; and the HTML is
  **self-contained and exempt from the palette-ownership rule**, since a page opened in a browser has no
  access to the app's theme and must not look right only inside DashDetective. One `FileSave` helper owns
  the dialog for all of it, replacing three near-identical copies (toolbar Export, the two Settings
  buttons, the Toolkit log export).
- **Persistence.** All of the above (plus Appearance and Navigation) persist to
  `%AppData%/DashDetective/settings.json` via `SettingsStore` (`src/Services/Settings`; System.Text.Json
  source-gen, load-on-start with full soft-fail to defaults, debounced atomic save, `schemaVersion`).
  The composition root (`App` → `MainWindowViewModel`) applies a loaded snapshot through the seams and
  observes them to save; `ThemeService` stays the single theming applier — the store only observes.
  Widget order (`widgetOrders`) and folded cards (`collapsedWidgets`) ride along as **opaque encoded
  strings** with codecs of their own — `WidgetOrders` and `CollapsedWidgets` — so the record and the file
  stay free of any knowledge of what a widget is, and both store **ids, never indices**.
  `TrayNoticeShown` rides along but is **not a preference** and has no Settings row: it is the record
  that the app has disclosed, once, that closing the window does not stop it.
  Theme, graph colors and the navigation choices **persist** through this rather than lasting a session.
  **`Load` merges the file over `AppSettings.Defaults` key by key, and that merge is what makes the
  "soft-fail to defaults" above true for a property the file predates.** The source generator treats
  a record's `init` properties as constructor parameters and fills absent slots with `default(T)`, so
  deserializing directly discarded every non-default initializer — `ShowInTray` loaded as false for
  months, and every alert threshold would have loaded as `0`, which is how one is switched off.

## Accessibility

The Settings **Accessibility** card, and the first option on it. **Every feature that lands here is a
setting the user can switch off** — nothing is forced on, and each row has its own `SettingId`,
`SettingCatalog` entry and `AppSettings` property, so each is separately findable through universal
search and revealable on its own row.

- **Interface size** (80–200 % in 5 % steps, default 100). Everything grows together — text,
  controls, charts and icons. A slider for the coarse gesture, a `%` field for the exact number.
- **High contrast** (toggle, default **off**). Flattens every surface to one flat black or white and
  drops the text ramp's opacity steps. A separate axis from Light/Dark, so it composes with whichever
  scheme is chosen rather than replacing it.
- **Distinguish without color** (toggle, default **off**). Dashes the second series on a chart that
  draws two, and turns the legend's swatches into matching line marks.
- **Color vision** (Off / Deuter. / Protan. / Tritan., default **Off**). Swaps the chart series and the
  status colors for a set searched and verified against a simulation of that deficiency.
- **Navigation tooltips** appear only on a collapsed rail. Expanded, the tooltip repeated the label
  sitting next to it; each item is named through `AutomationProperties.Name` directly, so a screen
  reader keeps the name in either state.
- **Reduce motion** (toggle, default **off**). Switches off the sliding and fading transitions and stops
  the loading pulse repeating.
- **Text size** (the same 80–200 %, default **100 %**). Grows type alone, leaving the controls
  around it as they are. Multiplies with the interface size rather than replacing it.
- **Keyboard reordering** (toggle, default **on**). `Ctrl+Shift+←/→` moves the widget or card the
  keyboard is on. On by default because an unused gesture costs nothing.
- **Restore defaults**, ungated like the Layout card's reset, confirmed through `NoticeService`. It
  resets the whole `AccessibilityService`, so a later option is covered by it for free simply by
  becoming a property on that service. **It raises `Changed` itself** so the shell saves the reset: the
  scales and the color-vision segments are reflected back without passing through a change hook, so a
  reset that moved only those was undone on the next launch (work item 107).

**One transform, not a font-size sweep.** `ScaleHost` (`src/Shared/Controls`) is a
`LayoutTransformControl` that measures its content at the reduced size and renders it enlarged, so
the app's authored `FontSize` values needed no change and layout stays correct rather than
merely bigger. `Sparkline` composes its own axis text with `FormattedText` and scales with the
subtree, so charts needed nothing either.

**One `ScaleHost` per visual root.** A popup, a flyout and a second window are each their own tree
and inherit nothing from the shell's, so there are eight: `MainWindow`, `TrayNoticeWindow`, and the
six popups (universal search, the navigation dock flyout and section list, the File Explorer and
Processes options menus, the Storage drive picker). **The two Fluent templates the app cannot wrap** — the tooltip and
the context-menu presenter — follow the scale by type size instead, through the `PopupFontSize`
resource. **The custom title bar sits outside `MainWindow`'s host on purpose**, beside caption buttons
drawn at the OS's scale — see *Window chrome*.

**The search dropdown's width moved inside its scale host.** It matches the search box, and
`Bounds.Width` on a control inside the transform is *pre*-transform; sizing the popup to that content
rather than setting `Popup.Width` makes it exactly as wide as the box renders, at any scale. Setting
the width on the popup instead left the dropdown narrower than the box at every scale above 100 %.

**Two resource keys are rewritten at runtime, and they live in `Dimensions.axaml`** — the only
`{DynamicResource}` entries in a file whose whole point is that it is theme-invariant and static.
`ThemeService.ApplyUiScale` writes them, so **`ThemeService` remains the only code that writes to
`Application.Current`**; `AccessibilityService` owns the state and computes the values but touches
the application not at all. `UiScale.BasePopupFontSize` is a C# mirror of the authored default, as
`SemanticBrushes` mirrors `Palette.axaml`, and a test pins the two together.

### High contrast

**It has to be a `ThemeVariant`, and that is the whole design.** `AppVariants` (`src/Services/Theming`)
declares `HighContrastDark` and `HighContrastLight`, each inheriting from the plain variant it thickens,
and `Palette.axaml` gains a theme dictionary for each. Only the differences are authored — anything a
high-contrast dictionary does not override falls back to Dark or Light.

**A key declared inside `ResourceDictionary.ThemeDictionaries` cannot be shadowed by writing the same
key into `Application.Resources`.** The theme lookup wins and the write is silently ignored — no
exception, no warning, no visible change. That is the difference between the accent and the chart series
(top-level keys, swapped at runtime exactly that way) and the surfaces and text ramp (theme-dictionary
keys, which need a variant). This was measured, not assumed: a probe that set `AppBackground` to magenta
through `Application.Resources` left the app untouched, and the same color reached through a custom
variant changed it.

**What changes, and what deliberately does not:**
- Surfaces collapse to one flat black or white, so a panel is told apart by its border rather than by a
  few percent of lightness, and lines become opaque to carry that structure.
- The text ramp loses its opacity steps — an emphasis ladder built from translucency is exactly what
  costs contrast. Hierarchy survives as weight and size, which the type styles already carry.
- **The chart grid does not strengthen with the rest.** At the other lines' weight it outshouts the
  trace drawn over it, which defeats the chart; the grid is a scale, not the subject. It sits lower in
  the light table than the dark one, because black on white reads heavier than white on black.
- `TextGhost` stays translucent, at 55%. It is the completion suggestion sitting beside what is being
  typed and has to read as a suggestion rather than as input.

**"System" is resolved rather than followed.** High contrast has no follow-the-OS variant of its own, so
under `AppTheme.System` the service asks `PlatformSettings.GetColorValues()` which scheme the OS is
actually showing and picks the matching high-contrast variant. That takes Avalonia's own automatic
switch out of the picture, so the service subscribes to `ColorValuesChanged` to re-apply — without it
the app would pick a variant once and stay on it when the OS flipped.

**Plain System re-applies on an OS flip too, not only high contrast** (AB#85). Avalonia flips the theme
dictionaries by itself, but the per-theme shades `ThemeService` writes at runtime — the accent text pair,
the series trace and text keys, the status brushes — are top-level keys it never touches, so they kept the
previous scheme's shade. The re-apply fires only when the OS scheme actually changed from the one last
installed, since Windows raises the same event for its own accent color.

### Color independence

Two charts draw two series on one axis — the Dashboard's Network Throughput and the Performance detail
chart — and both separated download from upload by hue alone. `Sparkline.PatternSecondSeries` dashes the
second line, and `ChartLegend.Pattern2` turns both swatches into line marks, solid and dashed, so the key
shows the same distinction the chart makes instead of repeating the color twice.

**Decisions inside it that must not be undone:**
- **Only the second series is dashed.** One dashed line against one solid reads as two; dashing both
  would only make each harder to follow.
- **The dashed pen uses flat caps.** A round cap adds half the stroke width to each end of every dash,
  which at this thickness closes the gaps back up and the line reads solid again.
- **The legend's dash array is in multiples of stroke thickness**, so its `1.6,1.33` at 3px is the
  chart's own `3,2.5` at 1.6px. A legend that dashed at a different rhythm from the chart would be worse
  than a plain swatch.

**The audit found nothing else to fix.** Every other status indicator in the app already carries text
beside its color: the Network adapter has a `StatusText` label beside its dot, a connection's state *is*
text that happens to be colored, Processes has a Status column beside its dot, the Storage health pills
are labeled, and the Live pill reads "Live" or "Paused". Color is a second channel there, never the only
one — so this phase reaches the charts and stops.

**What it does not reach**, and Phase 6 will: the chart series colors themselves. High contrast flattens
the surfaces but leaves the pastel traces as they are, so a light-themed chart still draws a pale blue
line on white. Patterns help tell two series apart; they do not make either easier to see.

### Reduce motion

The setting puts a `reduceMotion` class on the window and the motion rules select through it. Two things
about that selector are easy to get wrong, and both were measured rather than assumed:

- **`Window` does not match `MainWindow`.** A bare type selector matches the exact type, so the rule has
  to read `:is(Window).reduceMotion`. The first version silently matched nothing.
- **A rule has to sit beside the transitions it undoes.** A local `UserControl.Styles` rule outranks an
  app-level one whatever the selector says, so the navigation bar's rule lives in `NavigationView.axaml`
  and the loading pulse's in `ProcessesView.axaml`. Only the reveal flash, whose transition is app-level,
  is undone from `SharedStyles.axaml`.

**What it covers:** the navigation rail's width, height and opacity tweens, the reveal flash's fade, the
drag-to-reorder slides (read in code from the window's class, since they are not a style transition), and
the Processes loading pulse — the app's only endlessly repeating animation, which drops from
`IterationCount="INFINITE"` to a single pass that leaves the placeholder at its dim end.

- **The navigation rows' hover lift** (work item 49) is covered too: the tween and the 1.5px lift both go,
  from a rule in `NavigationView.axaml` declared after the hover rule.

**Verified by timing rather than by eye.** Collapsing the navigation bar and sampling the rail's width as
the click returns gives **205px mid-flight, 70px settled** with motion on — caught mid-tween — against
**70px and 70px** with reduce motion on.

A note on probing this one: the first attempt set a magenta `Background` on the rail to prove the
selector reached, saw no change, and looked like a failure. The rail sets `Background` as a local value
in markup, and a local value beats any style setter — so the probe could never have shown anything. Pick
a property the target has no local value for, or measure the real effect.

### Text size

Interface size transforms the whole app; text size grows only the type. They multiply, so 150 % of each
gives text at 2.25x while the chrome grows 1.5x.

**One ladder, swept across every view.** Every authored `FontSize` value is now
`{DynamicResource TextSize*}` against a step ladder in `Dimensions.axaml`, which
`ThemeService.ApplyTextScale` rewrites. `TextScale.BaseSizes` mirrors the XAML defaults and a test pins
them together, as `SemanticBrushes` mirrors Palette.axaml.

**The 100 % baseline was raised once, on purpose.** Measured against File Explorer at the same DPI, the
app's body type matched Explorer's glyph for glyph (Inter 12.5 and Segoe UI 12 both cap 9, x-height 6) —
what read small was everything around it: secondary text a step below Explorer's flat 12, and a line box
of 14.1 px against 16. So each step grew by ~1.12 rounded to 0.5, body 12.5 → 14, which puts Inter's line
box at 15.8. The ladder is **strictly increasing and a test says so**: rounding is exactly how two
neighbouring steps land on one value and flatten the hierarchy. Raising the baseline is a *rebalance of
the default*, not a scale — 100 % is still the default and a saved scale still means what it did.

**This is a deliberate exception to the adopt-by-contact rule** for dimensions. The feature *is* the
sweep: a literal left behind would not grow, and would fail invisibly on one page. A test fails on any
authored `FontSize` literal, so the sweep cannot rot back.

**Two surfaces do not follow it for free**, and both were found by driving the app rather than by
reading:

- **Tooltips and context menus** sit outside every `ScaleHost`, so `PopupFontSize` is the one value
  carrying both scales itself.
- **Fixed containers holding scaled text.** The toolbar was a fixed 54px row and the navigation rail a
  fixed 236px, so at 200 % the page subtitle was cut off and the brand read "DashDetectiv". The toolbar
  row is now `Auto` with a 54px minimum, and a vertical rail's `NavigationViewModel.RailThickness`
  multiplies by the text scale (a horizontal bar sizes to its content instead — see *Navigation bar*) —
  above 100 % only: the rail's icons do not shrink with smaller text, and a collapsed rail
  narrowed to 80 % let its scroll bar cover half of every icon. The toolbar clock's reserved width
  (`MainWindowViewModel.ClockWidth`) scales with the text across the whole range, since it holds
  nothing but text, or at 200 % the time was cut to "11:07:". The nav footer's avatar
  (`NavigationViewModel.AvatarSize`, work item 151) grows with the rail, above 100 % only, since its
  initials sat in a fixed 32px circle that cropped wide pairs from about 150 %. **This is where the feature breaks next:** any new pixel dimension around text needs the
  same treatment.
- **Card text trims, and card minimums follow the text.** A stat card's label, value and caption, and a
  Performance tile's label and value, carry `CharacterEllipsis` and a tooltip of the full text, so a long
  disk model or GPU name cannot overrun a card at 150 px or at large text. The card's value and unit are
  one `TextBlock` of two `Run`s, because a horizontal `StackPanel` measures its children unbounded and
  would never trim. The Dashboard and Performance card grids set `MinItemWidthFollowsText`, so
  `UniformFlowPanel` multiplies the minimum by the text scale above 100 % (the nav rail's rule): at 200 %
  a card is 300 px, or its main value trimmed to "17…". The panel reads the scale from the
  `TextSizeCaption` resource and keeps the arithmetic in `EffectiveMinWidth`.
- **Short charts with end labels.** A stat card's or per-core cell's chart keeps both axis ends, and its
  style `MinHeight` is fixed pixels, so the two labels overlapped from about 150 % on a narrow card.
  `Sparkline` now floors its measured height at `ChartAxis.MinHeightForLabels` (two label heights plus a
  gap, plus the time footer when it has one), so the plot grows with the text instead of dropping an end.
  A chart with fewer than two value labels reserves nothing.

**Verified by measurement.** The height of the same label, in pixels, across both scales:

| | text 100 % | text 150 % | text 200 % |
| --- | --- | --- | --- |
| interface 100 % | 14 | 20 | 27 |
| interface 150 % | 21 | 30 | — |

A note on the startup path: the rail stayed 236px on the first attempt because `ApplySettings` runs
*before* `MainWindowViewModel` subscribes to the accessibility `Changed` event, so a stored scale reached
the service but never the navigation bar. Anything driven off that event needs pushing from the apply
too.

### Keyboard reordering

Dragging a widget was the only way to rearrange a page, which is a WCAG 2.1.1 failure on the mechanism
every page is laid out with. `Ctrl+Shift+←/→` now moves whatever the keyboard is on.

**It reuses the drag's own path rather than adding a second one.** `ReorderablePanel.TryMoveFocused`
calls the same `BeginPreview` / `PreviewMove` / `CommitPreview` sequence a pointer drag does, so the
order it produces, the identity it keys on and the `WidgetOrders` it persists are all the existing ones.
Both panels that implement the seam get it, so it covers `WidgetBoard`'s widgets and `UniformFlowPanel`'s
cards together.

**Every reorderable item is a tab stop**, set by `ReorderablePanel` on the children it lays out rather
than by each view. Most cards are a plain `Border` with no control inside, so before this a page was
reachable only if one of its items happened to contain a button: Hardware, Storage and the Processes
summary tiles were dead zones for Tab, and could not be reordered at all. Avalonia draws its own focus
ring on the focused card, so the target is visible without a style of ours. **The exception is a
generated item whose template root is itself a focusable control** — a Dashboard card's link, a Performance
rail row's button: that control is the stop, and its container is left out, or each item took two Tab
presses, the first landing on a ring that did nothing. The keyboard move still finds the item from the
control, since it walks out from whatever has focus.

Two things about that are worth knowing:

- **`Focusable="True"` in the view does not work.** Setting it on the card's `Border`, with or without
  `IsTabStop`, produced no tab stop; setting it from the panel on the children it actually lays out does.
  The panel's children are the generated containers, not the template roots the view writes.
- **UI Automation cannot see these stops.** A `Border` has no automation peer, so it never appears in
  the UIA tree and `IsKeyboardFocusable` reports nothing — an audit through UIA says the page is still
  unreachable when it is not. Measure this one by what a move persists, not by asking UIA where focus is.

The gesture is answered in `MainWindow` rather than the view model, because it turns on which control has
focus and only the window knows that. Focus lands on something *inside* a widget — a chevron, a button in
its body — so the handler walks out to the nearest `ReorderablePanel` before asking it to move.

**Except from a text box.** Both moves are `AllowInTextInput: false`, because `Ctrl+Shift+←/→` selects by
word in a text field: in the Network tab's Ping or DNS box it moved the widget and persisted the order
instead (work item 98). The guard sits on the action, so a rebind keeps it. To move a widget that holds a
field, Tab off the field to the card or any other control in it first.

**`Ctrl+Shift` rather than `Alt`+arrow**, which Processes already uses to sort and File Explorer to go up
a folder. It is a `ShortcutCatalog` entry like every other gesture, so Help lists it and the Settings
Keyboard card rebinds it.

**A trap worth writing down, because it cost most of this phase.** Verifying it by driving the app with
`keybd_event` showed the shortcut resolving to nothing at all, while `Ctrl+P` in the same run worked.
Arrow keys are *extended* keys: synthesized without `KEYEVENTF_EXTENDEDKEY` they arrive as the numpad
keys, and Windows strips the Shift off a numpad press. The feature was correct the whole time and the
harness was wrong. Pass the flag (`0x0001` down, `0x0003` up) for any arrow, Home/End, Insert/Delete or
Page Up/Down.

**Verified through what it persists.** With the toggle on, one `Ctrl+Shift+→` from the Dashboard's CPU
widget writes `dashboard.memory, dashboard.cpu, dashboard.system, dashboard.network` — the move
committed. With the toggle off, the same keystroke writes nothing.

### Accessible names

**The controls were not unnamed — they were misnamed.** Measured through Windows UI Automation against
the running app, 23 of the Dashboard's 27 interactive elements reported a .NET type name: every nav item
announced "Avalonia.Controls.Border", the stat cards "DashDetective.Shared.Controls.StatCard". A screen
reader read that aloud ten times for the navigation bar, which is worse than silence. An icon-only
button has no text content, so Avalonia's automation peer falls back to the content object's
`ToString()`.

`HelpText` was already right, because Avalonia maps `ToolTip.Tip` onto it. So one style rule in
`SharedStyles.axaml` points `AutomationProperties.Name` at the tooltip — forty attributes' worth of fix
in four lines, and the name cannot drift from the tooltip. A local `AutomationProperties.Name` in markup
still wins where a control needs to say more.

Three places need to say more, and they are the ones a name has to disambiguate rather than describe:

- **The Dashboard's stat cards** all shared the tooltip "Open in Performance", so six cards announced the
  same thing. `DashboardCard.AccessibleName` leads with the heading and the reading instead.
- **The Toolkit's row actions** repeated "Copy command" and "Pin to the top of the list" 31 times each.
  They now name the command they act on, and the row body names its command and its default action
  (`ToolkitEntry.AccessibleName`), since its tooltip leads with the action instead.
- **The widget fold chevron** announced its glyph, "▾". It takes the panel's title, and as a `FoldButton`
  (a Button subclass with an ExpandCollapse automation peer) it reports Expanded or Collapsed. Not a
  ToggleButton, whose checked states Fluent would need undone; it borrows Button's style key so the chevron
  rules still match.
- **The Toolkit pin button** names the action it would take now (`ToolkitEntry.PinName` / `PinTooltip`), so a
  pinned row offers "Unpin". The log Export tooltip lists the five formats the dialog offers, and the nav-bar style
  segments in Settings carry a name and tooltip like their siblings.

**The banners are live regions.** The resource alert is `Assertive` — it reports a condition the user did
not ask about — and the confirmation is `Polite`. Both are gated by **Announce updates** (default on),
which is the one genuinely optional part: announcements can be chatty, whereas a *name* has no
off-switch worth having.

**What is still unnamed, measured across all nine tabs: 360 of 711 interactive elements.** The remainder
have no tooltip for the rule to borrow, and **283 of them are the Processes table** — per-row expanders
and checkboxes, where the fix is table semantics rather than a name per control. The others are Settings
(45), Performance (10), File Explorer (9), Toolkit (9) and Network (4). Dashboard, Storage and Hardware
are at zero.

### The accent is one colour, and a ladder

Every accent scored about **2:1 on the light theme** {EM} Blue 2.01, Green 2.03, Orange 2.32, Purple 2.40 {EM}
against a 4.5:1 bar for text. That matters because the accent *is* text in places: a stat card's figure,
"18.9 / 31 GB". The first fix gave `AccentPreset` a hand-authored `AccentShades` set per theme, and that
turned out to be two bugs stacked.

**The first: the two sets were authored independently and drifted.** Measured in CIE L\*, the light set
had been built by a rule and was uniform across the four accents (fill spread **0.5**, hover 1.7, deep
6.5); the dark set was picked from the comp and was not (fill **5.8**, hover 4.7, deep **12.5**). Purple
and Orange sat visibly darker than Blue and Green, so each accent moved a different distance when the
theme flipped. Hue and saturation drifted with it: Green's deep stop turned **19.0 degrees**, and Blue,
Purple and Orange each lost 33-48 points of saturation.

`AccentTone` replaces both sets with one rule: **an accent is one authored identity colour, which is its
fill, and every other shade is that identity re-lightened to a target CIE L\* from one ladder shared by
all four** (there were four accents then; see the AB#60 note below). Hue and saturation cannot vary. The rungs are Blue's own measured lightness, so the default
accent reproduces byte-identically and `ChartPalette.Default.Cpu`, `AccentPreset.Color` and the Settings
"Default" swatch are all untouched.

**The second, which only a visual check found: uniform variation is not the same as no variation.** Each
accent still dropped 26 L\* between themes, so it still read as a different colour {EM} most obviously on the
app logo and the navigation highlight. The cause was that one `Accent` brush did two jobs. As a graphic
(logo gradient, highlight bar, selected borders, buttons, toggles, the old accent swatches) it should not move
at all; as text on the page it has to darken. The text requirement was dragging the whole brand
appearance dark in light mode.

So the two roles are split. `Accent`, `AccentHover`, `OnAccent`, `AccentSoft`, `AccentColor` and
`AccentDeep` are **theme-invariant**; a new `AccentText`/`AccentTextHover` pair carries the places the
accent is a `Foreground` and is the only accent shade a theme changes. **`Accent` is not a text brush** {EM}
that is the rule to keep, and the ten Foreground call sites are the whole of the other side.

Two things fell out of the split. `AccentOption.Refresh` and `SettingsViewModel.RefreshAccentSwatches`
are **gone**: a swatch no longer depends on the theme, only on the accent applied. And the
earlier note that the swatches "advertised the wrong color" no longer applies, because there is only one
colour to advertise.

**A custom accent (AB#60) keeps its own lightness.** Blue is the only authored accent now, and an identity
within half an L\* of the fill rung still takes every rung exactly, so it is byte-identical. Any other
colour keeps the same L\* *distance* from its own lightness for each shade; hover moves away from the
on-accent text so a label only gains contrast; on-accent text is the 14 L\* rung, else a 98 L\* one, else
black or white (one of which always clears AA); dark-theme text is lifted to at least 58 L\* (4.75:1 on the
lightest dark surface) and light-theme text darkened to at most `Tone.LightText`. A hover that would clamp
past black or white steps the other way instead. `AccentContrastTests` checks a 6-level grid across the
RGB cube plus a gray ramp and Blue itself.

**The cost, recorded rather than fixed.** An accent fill or border on a white surface reads **2.0:1**,
under WCAG's 3:1 for a graphic that carries meaning {EM} the navigation highlight bar and the
selected-widget border. `AccentContrastTests` asserts it as a band, so raising it is a deliberate change
rather than a silent one. It cannot be fixed by choosing a better colour: **no colour clears 4.5:1
against both a near-black and a white page**, since the feasible luminance ranges do not overlap
(L\* [52.6, 49.9] is empty). A single colour *can* clear 3:1 on both, over L\* [41.4, 61.7] {EM} that is the
option if the graphic bar is later judged to outrank keeping today's brightness, and it would mean
darkening the accent in dark mode too, plus moving on-accent text to white and darkening on hover instead
of lightening.

**Also still open: the accent does not follow a color-vision mode.** Measured against the mode palettes, a
blue accent lands 6.7 dE from the GPU series under tritanopia and purple lands 10.2 from status Good under
deuteranopia {EM} close enough to be confusable where an accent fill and a status mark are read together.
Fixing it means a CVD-safe accent set per mode, verified the same way the other tables are.

One thing the earlier visual check caught that the numbers did not, and which still holds: **the pill
toggle's thumb was `TextStrong`**, which only worked while the checked track was a light tint. It is
`OnAccent` now, which also fixes the dark theme, where a white thumb on a bright accent had been about
1.9:1.

### Color-vision modes

**Mutating the brush is the whole mechanism.** The five status colors are read by code, not by
`{DynamicResource}` — `MainWindowViewModel`'s Live dot, `AdapterInfo`, `ConnectionRow`, `ProcessRow` and
`StorageViewModel` each hold an `IBrush` from `SemanticBrushes`. `SolidColorBrush.Color` is a styled
property, so re-pointing the shared instance repaints every one of them with no event to subscribe to
and no service threaded through four view-models. The plan called for a `SemanticColor` identity, a
`StatusBrushFor` seam and a `StatusChanged` event across five tabs; a probe showed none of it was needed.

**The one string attached: a brush has UI-thread affinity.** `SolidColorBrush.Color` is a styled
property, so setting it off the owning thread throws. The app only ever applies from the UI thread, but
the test suite runs classes on whichever thread it likes and the first to touch a brush claims it — which
is exactly how this surfaced, as four unrelated service tests passing alone and failing together.
`SemanticBrushes.Apply` hops to the UI thread when it is not already on it.

**The status brushes therefore have their own instances**, which is load-bearing rather than tidiness:
they used to alias the fixed hues (`StatusGood` *was* `SemanticBrushes.Green`), and mutating an alias
would drag every decorative use of that hue with it — the file-type glyphs, the hardware and toolkit
icon tints. Those stay fixed on purpose: each is paired with a shape and a label, so hue is not the only
channel there.

**The palettes are per-theme, and that was forced by measurement.** A color has to clear 3:1 against the
surface it is drawn on before its hue matters, and the colors that manage that on near-black are light
while the ones that manage it on white are dark. One set for both leaves a lightness band too narrow for
a dichromat to spread five categories across: the best such set separates by **11–16**, against a bar of
20. Split by theme, dark reaches **35–50** and light **21.5** — which is also why the bar is 20 rather
than the 25 first written down. That number is the light theme's measured ceiling, not a comfortable
choice.

**And the assignments are searched, not chosen.** Every hand-picked palette tried for this phase failed
the simulation — warm-against-warm (`Warn`/`Bad`, `Gpu`/`Storage`) and cool-against-cool (`Good`/`Info`)
collapse in ways that are invisible on trichromatic vision. What ships came out of a constrained search:
Okabe-Ito hues, lightened or darkened per theme, with each role restricted to a family that reads
correctly (nothing warm becomes "good", nothing green becomes "bad") and the grays kept muted so "off"
is not the brightest mark on the page.

**Red-green modes move "good" off green and onto blue**, because green beside red is the pair those
deficiencies lose. Tritanopia keeps green and red, which it sees, and moves the middle step to amber
instead.

**A color-vision mode overrides the graph colors.** `ChartPalette.Derive` rotates every hue by the chosen
hue's offset, and a rotation applied to a color-blind-safe set is no longer safe. Switching the mode off
returns the series to the graph colors choice.

### What the color-vision test found

`ColorVisionTests` simulates each deficiency (Viénot 1999) over every table and measures CIE76 ΔE. Four
checks: every pair separates, download and upload separate on their shared axis, every color clears 3:1
on its own theme, and — the one that keeps the feature honest — the **authored** palette is measured
under each deficiency so the modes cannot quietly become pointless.

That last check found something worth recording. Under deuteranopia the authored green "good" and red
"bad" come out **1.7** apart: the same color, on the single pair a user most needs to distinguish.
Tritanopia lands at 19.1, just under the bar. **Protanopia scrapes over at 20.9**, because protanopia
darkens red enough that green and red separate by lightness where deuteranopia leaves them identical. It
keeps a mode regardless — a 0.9 margin is inside the error of any simulation, and it shares
deuteranopia's confusion axis — but the number is asserted so nobody has to guess whether it was
measured or assumed.

**What this does not reach:** the two banners. The resource alert is amber and the notice green, and
neither follows a mode. Both carry an icon and a sentence, so color is not their only channel. The
light-mode contrast work below moved their marks to `{DynamicResource YellowGraphic}` /
`{DynamicResource GreenGraphic}` so they follow the **theme** — which is the binding a future phase
wanting them to follow a mode would have needed, but those two keys are authored per theme rather than
swapped, so a mode still passes them by.

### What the contrast test found

`PaletteContrastTests` measures the text ramp against every surface it is drawn on, in all four
variants, parsing the authored `Palette.axaml` rather than a copy of its numbers. `ContrastRatio`
composites opacity over the surface first — read as plain white, every ramp entry would score 21:1 and
the test would pass while proving nothing.

High contrast clears **AAA (7:1)** for all body text in both variants, and lifts even `TextFaint` and
`TextGhost` past AA. A fourth test pins that it is never *worse* than the plain variant on any pair, so
a table that raised one entry and lowered another could not slip through.

It also found two things in the **shipped** themes. **Light has since been fixed** — see *Light-mode
contrast* below — and dark is still recorded rather than changed:
- **Dark**: `TextSubtle` misses AA on the three raised surfaces, at 4.36–4.48 against a 4.5 bar. Asserted
  **exactly**, so a new failure fails the build and so does fixing this one, with a message saying so.
- **Light** used to miss on `TextMuted` and `TextSubtle` across every surface. It now clears AA outright,
  and the assertion is a positive one.

### Light-mode contrast

The light theme was under-contrasted for anything drawn thin or pale, and it went wider than the ramp.
Three families were wrong for three different reasons, and the fix is one rule in three places.

**The ramp was spaced on the wrong scale.** It was authored as equal *opacity* steps, and equal alpha is
not equal perceptual weight: `TextMuted` sat at 3.86:1 and `TextSubtle` at 3.26:1, with `TextTertiary`
already at 0.60 and AA needing 0.545 — two rungs to fit in a five-point band. That is why the earlier
note called rebalancing a design decision rather than a test fix. Respaced on **CIE L\***, now about 6.5 apart,
all six rungs clear AA with room to tell them apart. `PaletteRampTests` pins the spacing, the pairwise
separation and the direction, so a later nudge cannot quietly re-flatten it.

**A colour was doing two jobs.** A chart series or a status hue is authored for a near-black page — warn
reads **1.47:1** on white, the lowest number in the app — and the same brush drew both a trace and the
figure beside it. This is the `Accent` / `AccentText` split the accent already has, applied to the graphs
and the status set: `Chart*Text`, `SemanticBrushes.Status*Text`, and a `*Text` / `*Graphic` pair for each
fixed hue — in `Palette.axaml` for the views that bind a key, and mirrored on `SemanticBrushes` for the
catalogues that hand a brush straight to a view. `ResourceRow` gained `TraceBrush` beside `ValueBrush`,
and `ToolkitIcons` a `LabelForegroundFor` beside `ForegroundFor`, for the same reason.

**The sweep found four more of it after the obvious ones.** A grep for `Foreground=` cannot see a brush
that reaches the screen through a C# property, and that is where the worst numbers were hiding: the
Processes Status column, the network adapter state, the connections table and the drive health pill all
read `SemanticBrushes.Status*` directly (warn at 1.47:1). A second pass found three more — the Toolkit
kind label at 1.38–2.11:1 on its own tile, Storage's usage bar at 1.8:1 against its track, and the two
shell banner marks, the alert triangle at 1.38:1 and the notice checkmark at 1.82:1. **Audit the
consumers, not the markup**: every one of these was a property, a catalogue lookup or a `<Setter>`.

**Two rungs, because a trace and a figure are not the same thing.** Contrast against white depends only on
luminance and L\* is a function of luminance, so **any hue at a given rung reads the same ratio** — one
number serves every colour. Text sits at `Tone.LightText` (48 L\*, 4.82:1, WCAG's 4.5 bar) and a trace at
`Tone.LightGraphic` (61 L\*, 3.07:1, WCAG's 3:1 for a graphic), so a trace stays a step lighter than the
figure that names it.

**The rung is darken-only, and that is load-bearing.** `Tone.TextOnLight` never *lightens* a colour to its
rung, and a colour-vision mode is skipped entirely. Those tables were searched against a light background
and several entries already sit below the rung; re-lightening them would undo the separation the search
bought, and light's measured margin is only 21.5 against a bar of 20.

**The lines split three ways by what they carry.** `TrackOff` is the one that encodes a *state* — it is how
an off toggle is told from an on one — so it goes to 3:1. The chart traces carry the content, so they do
too. `Hairline` and `RowLine` were lifted to a stated floor (both 1.52:1) but deliberately **not** to 3:1:
they repeat what the surfaces and the spacing already say, and at 3:1 a card edge reads as a rule rather
than a hairline. `ChartGrid` rose to 1.46:1 so the lattice is visible on a white card, but stays a step
lighter than the dividers, for the reason the high-contrast tables hold it back — it is a scale, and at
the other lines' weight it outshouts the trace drawn over it. `PaletteLineTests` pins the floor, the
ceiling and that ordering, so lifting a line further is a decision somebody makes on purpose.

**The first pass measured right and still looked wrong.** Every rung cleared AA, yet supporting text read
as washed out. Sampling the rendered pixels explained it: small antialiased text renders roughly **twice as
light as its nominal colour** — `TextSubtle` at `#707070` averaged `#B5` of ink, and chart axis labels
never reached their nominal colour at all. A second pass respaced the ramp darker (`TextSubtle` `#545454`,
`TextMuted` `#454545`) and gave axis text its own `ChartAxisText` key a rung heavier on light, since at
`TextSizeMicro` it is the smallest text in the app. The active nav item did not move, so the hierarchy held.
What colour cannot fix is the remaining lightness from glyph thinness; a Medium weight on the descriptive
styles measured a further ~15% darker, but it changes both themes and text widths, so it is not applied.

**What the numbers could not have told us.** Darkening `TrackOff` far enough to be found on a white page
left the off toggle's near-black `TextStrong` knob reading as a *filled* dot rather than an off one — both
contrast checks passed while the control lied about its state. This is the same trap the checked state fell
into once before, and it is why the knob now has its own token (`ThumbOff`) and its own assertion, in all four
variants. It is not simply "light" — high-contrast dark draws a near-white track, so its knob is black;
what is pinned is that the knob clears 3:1 **against its own track**, whichever way round that falls.
**A toggle's track and its knob move together or not at all.**

**Dark is untouched**, which is the point: every identity hue already clears AA on the lightest dark
surface, so the model returns them unchanged and the recorded dark miss above still stands.

**The window's minimum size scales with it.** At 200 % the same page needs twice the room, and a
window draggable below that would clip rather than reflow — so `MainWindowViewModel` exposes
`MinWindowWidth`/`MinWindowHeight` off the base 640×480 and re-raises them when the scale changes.

**One range, shared by both scales.** `ScaleRange` (`src/Services/Accessibility`) owns 80–200 % in
5 % steps and the arithmetic over it, so the two rows cannot drift into offering different things.
`UiScale` keeps only the popup type size and `TextScale` only its authored table — the parts that
were never shared.

**Decisions inside it that must not be undone:**
- **`ScaleRange.Normalize` clamps, and that is load-bearing.** `settings.json` is hand-editable; `0`
  would collapse the window to nothing rather than degrade to something usable.
- **`Normalize` clamps AND rounds onto a step**, which replaced snapping onto one of five offered
  sizes. The controls read the service's value back, and what they now need of it is that a slider
  and a `%` field can both show it exactly — not that it name an offered size. `Factor` is taken from
  the normalized value for the same reason: what is in force and what is on screen cannot disagree.
- **The value is applied when the gesture ends, not on every tick.** Settings sits inside the
  window's `ScaleHost`, so applying mid-drag rescales the slider out from under the pointer. The
  drag's end is read off the thumb's `DragCompleted`, which bubbles — `PointerCaptureLost` is a
  *direct* event raised on the element holding the capture, so the `Slider` never sees it. A click on
  the track jumps the value through a `RepeatButton` that marks the release handled, so that handler
  takes handled events too.
- **Both pending values are read before either is applied.** Applying one raises the service's
  `Changed`, and the reflect that follows would put the other row's old value back before it was
  ever pushed.
- **`SetScalePercent` re-applies an unchanged value but announces only a real change.** Startup has
  to push the value through either way; raising `Changed` unconditionally would report a change on
  every launch and persist for nothing.
- **The two scale rows' grid columns are both star.** They are the only rows their own setting
  narrows: at 200 % the page measures at half its width, and the fixed strip every other row uses
  would starve the label column to nothing. Inside the right column the slider sits in a weighted star
  column capped at 180: a fixed width overran the card at 200 %, and a right-aligned `Slider` sizes
  to its thumb.
- **The slider's parts are colored directly** (`/template/` selectors on the track buttons and the
  thumb, in every state). Fluent's hover and pressed states put its own accent on them, which
  outranks `Foreground`/`Background`, and aliasing its resource keys would not follow an accent picked
  at runtime — the accent brushes are replaced, not mutated.
- **The rail's auto-collapse threshold is multiplied by the interface scale** (and, since work item 48,
  counts the rail at its text-scaled width — see *Navigation bar*). The width is reported
  from the `Window`, which sits outside the `ScaleHost`, while the rail it protects is drawn inside
  it. Compared raw, a 900px window at 200 % kept an expanded rail that left the page 214 logical
  pixels, and the 80 % floor folded a rail that would have fitted.

### Console insets

The Network ping/DNS output and the Toolkit execution log used to stay dark in every theme: the
`Console*` brushes were top-level and bound with `{StaticResource}`, so nothing could flip them. They now
live in the theme dictionaries and every call site binds them dynamically.

- **Dark keeps its old values.** Light draws a `FieldBackground` gray inset, matching the target field
  above it.
- **The light hues sit at 42 L\*, not `Tone.LightText`.** That rung is measured on white and reads 4.18:1
  on the gray inset, so the console's shades are measured against the inset itself.
- **High contrast holds console text to AAA**, like its body text; `PaletteConsoleTests` pins every bar.
- **A theme-dictionary key is never `{StaticResource}`.** It resolves once and ignores a theme switch.
  `ThemeResourceBindingTests` fails on any such binding in any view.

## File Explorer

**Live and functional** (built in phases). A **read-only** three-pane
browser matching the design comp: a folder **tree** (left, drives-as-roots + lazily-loaded
subfolders), a **file list** (centre) with a clickable **breadcrumb**, **filter chips**
(All / Documents / Images / Archives), **sortable column headers**, and a **Show hidden** checkbox,
and a **details/preview** pane (right) showing Type / Size /
Modified / Created / Attributes / Location with **Open** and **Properties** actions. Data comes from
`System.IO` (`DriveInfo`/`DirectoryInfo`/`FileInfo`, lazy `Enumerate*` with
`EnumerationOptions{IgnoreInaccessible, AttributesToSkip=…}` — hidden/system entries are skipped by
default but shown when **Show hidden** is on, see below — per-entry soft-fail off
the UI thread); friendly type names via `SHGetFileInfo` (`SHGFI_TYPENAME | SHGFI_USEFILEATTRIBUTES`);
icons are **themed vector glyphs** with fixed per-type colours (no `HICON`→bitmap); Open via
`Process.Start(UseShellExecute)` (also on double-click); Properties via `SHObjectProperties` invoked
from the view code-behind (needs the window `TopLevel` handle, like Export). **No new dependencies**
(Owner/ACL field intentionally omitted). Tree selection uses a per-item `IsSelected` +
callback (the NavItem pattern), with the VM enforcing single selection. The file list's one source of
truth is `SelectedEntry`, bound two-way to the `ListBox`, and each row's `IsSelected` follows it.

Notable choices / deferred bits: this tab introduces the app's **first hierarchical control**
(`TreeView`) — an intentional, signed-off architecture addition. Tree roots are **drives**, not a
synthetic "This PC" node. Navigating via Back, Up, the list or the breadcrumb selects the folder's
tree node when its branch is loaded (`SyncTreeSelection`), and clears the old highlight otherwise.
That selection re-enters `OnNodeSelected`, which therefore **skips the folder already open**: reading
it again dropped the file a search jump had selected. Filter chips reuse the shared **segmented control** (`Border.seg`), not the
comp's softer chip; the details **preview** is a solid themed swatch, not the comp's literal
diagonal hatch. `TreeView` selection/hover colours are overridden to `AccentSoft`/`HoverOverlay`,
and the Fluent default hover is suppressed (it otherwise greys the whole ancestor chain, since a
`TreeViewItem`'s `:pointerover` is true when the pointer is over any descendant).

**The file list is a `ListBox` for keyboard selection**, painted by the rows' own `Border.fileRow`.
- The container theme is a bare `ContentPresenter`, not based on Fluent's, so no second fill or inset
  applies. Each container is named after its entry for UI Automation.
- `Border.fileRow` takes its resting `Background` from a style. A local value outranks the hover and
  selection styles, and the rows then never tint.
- Up, Down, Home, End, Page Up and Page Down are answered by the view (`FileListKeys`), so they work the
  same whether a row or the list itself has focus. With nothing selected, Down selects the focused row,
  or the first if none is.
- **Focus and selection stay on one row**, because Enter opens the selected one. Ctrl and Shift are ignored
  on those keys (natively Ctrl moves focus alone), and tabbing in goes to the selected row, scrolling to it.
- Enter is the shell's Activate shortcut, not the list's, so it runs once. A newly opened folder has
  **nothing selected** and focus on the list itself: auto-selecting the first row would let a held Enter
  dive through folders and launch a file.
- A refill destroys the focused row, so `EntriesResetting` parks focus on the list first, then returns it
  to the selected row if that row is wholly on screen. A list without focus never takes it.
- `AutoScrollToSelectedItem` is **off**, so a sort or refresh never jumps to an off-screen selection.
- A `ListBox` writes null back on a `Reset`, so `RebuildVisibleEntries` holds the selection across it.
- One Tab stop: the `ListBox` is focusable but not a tab stop; its rows are.

**The file list's column drops follow text scale.** `FileExplorerTableLayout` still measures the header grid's
own width, but multiplies each column minimum by the text scale (`TextScaleWatch`, via the view), so at 150 %
Modified and then Type drop at a width where 100 % kept them, and Name and Size always stay. The Size cell
ellipsizes like the others instead of being cut at its column edge.

**Sorting, hidden files & contextual refresh (enhancement).** Three follow-on features, all kept
tab-local except the shared refresh seam:
- **Column sorting.** The `NAME / TYPE / MODIFIED / SIZE` headers are clickable (`Button.pick`
  cells bound to per-column `SortColumn` VMs — same selectable-item shape as `FilterOption`); the
  active column tints to `Accent` and shows a `↑`/`↓` arrow. Sorting lives in the **view model**, not
  the service: `FileItem`/`FileEntry` now carry the **raw** `long Size` (-1 for folders) and
  `DateTime Modified` keys alongside the display strings (the pre-formatted strings can't be ordered).
  `FileExplorerViewModel.RebuildVisibleEntries` (renamed from `ApplyFilter`) filters then `Compare`-sorts;
  `Compare` keeps **folders grouped above files** (grouping never inverts with direction), orders by the
  active `FileSortKey`, and breaks ties by name. Clicking a column flips its direction; a new column
  adopts an **Explorer-style default** (Name/Type ascending, Modified/Size descending).
- **Row pitch is set against File Explorer's, not by eye.** The list runs `fileRow` padding 14,6 around
  an 18px glyph — about 32px a row, where Explorer is 28 around a 16px icon, so the same share of the row
  is ink. The tree was the worst of it at 20px a row against Explorer's 32: it is `TreeViewItem` padding
  4,5 now, near 30, and its caret is 11 rather than 8.
- **Show hidden.** A themed `CheckBox` (in the **Options** flyout) bound to
  `FileExplorerViewModel.ShowHidden`. `DirectoryService` takes a `bool includeHidden` (picking
  between two `EnumerationOptions`); the tree threads it as a `Func<bool>` into each `FileSystemNode`
  so lazy expands honor the live setting. Toggling reloads the list **and** reconciles each loaded tree
  branch **in place** via `FileSystemNode.SyncChildrenAsync` — surviving folders keep their instance
  (so expansion and selection are preserved), newly-visible hidden folders are inserted and vanished
  ones removed, and an unexpanded node's chevron is kept honest without loading its subtree. (This
  replaced the earlier full `RootNodes.Clear()` rebuild that collapsed the whole tree on every toggle.)
  The checkbox style recolours the Fluent template parts (`Border#NormalRectangle`, `Path#CheckGlyph`)
  and is local to the view (the app's only checkbox — promote to `SharedStyles` if reused).
- **Contextual Refresh.** `FileExplorerViewModel` implements `IRefreshablePage` (`src/Shared`, the same
  marker-interface idea as `ISelfScrollingPage`); `Refresh()` re-reads the current folder via the
  existing `SetCurrentFolder`/`LoadEntriesAsync` path so the toolbar button picks up files added/removed
  on disk. See the toolbar note in the Dashboard bullet for the shell-side routing.
- **Live auto-refresh.** Since the app is read-only, changes come from the user's own filesystem, so the
  open folder updates itself without a manual refresh. `DirectoryWatcher` wraps a single
  `FileSystemWatcher` (one directory, non-recursive), coalesces the OS's event bursts with a ~300 ms
  debounce timer, and raises a UI-framework-agnostic `Changed` event; the VM holds one watcher,
  **re-points** it at the open folder in `SetCurrentFolder`, and on `Changed` hops to the UI thread
  (`Dispatcher.UIThread.Post`) into `ReloadCurrentFolderPreservingState`. Like every same-folder reload
  (toolbar Refresh and Show hidden too), it **keeps the selection by path** (`LoadEntriesAsync`, cleared
  only if the item is gone) and reconciles the matching tree node through the same `SyncChildrenAsync`, so new/removed
  subfolders (and their chevrons) show in the left tree too. It's a same-path reload, so the scroll
  position is kept (see below). The watcher is Windows-guarded and soft-failing (a vanished/denied path
  stays idle); the page is a never-disposed singleton, so the one watcher lives for the app's lifetime.
- **Scroll-to-top on navigation.** Navigating to a *different* folder resets the file list to the top;
  sort/filter/Refresh and auto-refresh of the *same* folder do not. The VM raises a `ScrollToTopRequested`
  event from `SetCurrentFolder` **only when the target path differs** from the current one; the view
  (which owns the `FileList` `ListBox`) subscribes in `OnDataContextChanged` and zeroes the offset of
  the list's template scroller.
- **Empty and error states.** Six situations used to render as the same blank pane, three of them as
  the literal words "This folder is empty": a protected folder, one that has vanished, a filter that
  hid everything, a folder holding only hidden entries, a genuinely empty folder, and the launch state
  before anything is open. `FolderMessages.Resolve` decides between them and returns a title + hint;
  the VM pushes the pair and the overlay renders it in the Toolkit empty state's shape. It is a
  **pure, render-free static** for the usual reason — `FileExplorerViewModel` reaches `FileTypeCatalog`
  and cannot be tested at all — so it follows `FileExplorerPanes` / `FileExplorerTableLayout`.
  Two things not to undo: the message is suppressed while a read is **in flight** (`_activeLoadId != 0`),
  not merely while `IsLoading` is set — that flag only rises after the 150 ms grace period, so gating on
  it flashes the wrong wording on every navigation; and `EndLoad` calls `UpdateFolderMessage()`
  explicitly, because a read fast enough never to raise `IsLoading` leaves that setter silent.
- **A bad typed path stays fixable.** `CommitPath` used to set `IsPathEditing = false` *before*
  validating, so a typo silently reverted and cost a full retype. The box now closes **only on success**;
  a file, a path that does not exist and one that will not resolve each set `PathError`, shown on a
  second row under the address field (orange, the `ActionMessage` / `formError` convention). Cleared by
  the next navigation and by the next keystroke. `Reveal` sets the same message rather than returning
  silently, so a stale universal-search hit is not a dead button. The error row uses a `Margin`, **not**
  the grid's `RowSpacing` — Avalonia applies row spacing even to a zero-height row, which would cost the
  bar 4 px permanently.
- **A typed path is absolute or refused.** `Path.GetFullPath` resolves a relative name (and `"C:"`, which is
  drive-relative) against the process working directory, so `RootTypedPath` runs first: a bare drive letter
  becomes that drive's root, `C:foo` and any other relative name get the "Can't find" error.

**Layout & scrolling (design rework).** The three panes are now **independently scrollable** and
**user-resizable**. Independent scrolling required a shell change: the page-host `ScrollViewer` in
`MainWindow.axaml` used to wrap *every* page, which left the panes unbounded in height so their own
scrollers never engaged (the whole tab scrolled as one). Pages that fill the viewport and manage
their own internal scrolling now implement the marker interface **`ISelfScrollingPage`**
(`src/Shared`); the shell hosts them **outside** the page-scrolling `ScrollViewer`, in a plain
`ContentControl` that the `*` grid row bounds to the viewport height (so the child is bounded and
each pane scrolls on its own). The page-host is a `Panel` with two mutually-exclusive
`ContentControl`s: the current page is routed to the scrolling host via
**`MainWindowViewModel.ScrollingPage`** or the bounded host via **`SelfScrollingPage`** (the other
is fed `null` so the view is only ever built once), toggled by **`CurrentPageSelfScrolls`**.
Every scrolling page shares that one `ScrollViewer`, so `MainWindow` code-behind **resets it to the top
on each `CurrentPage` change**; otherwise a page opened at the previous page's offset. The reset runs
synchronously, ahead of a reveal's posted `BringIntoView`.
Dashboard/Settings scroll as a whole page (unchanged); `FileExplorerViewModel` is the only
self-scrolling implementer so far. (A `Disabled` `ScrollViewer` was tried first but does not
reliably bound its child, which clipped the bottom of long trees.) Resizing: the pane grid is *fixed · splitter · star · splitter · fixed* with two
`GridSplitter`s (shared style **`GridSplitter.paneSplitter`** in `SharedStyles.axaml`); side panels
default to **240** (left) / **300** (right) with the middle list as `*`, and each side column carries
`MinWidth`/`MaxWidth` (plus `MinWidth="320"` on the list) so drags clamp sanely and the list never
collapses at the window's 920 px minimum. Widths are **session-only — they reset to the defaults each
launch** (no persistence, by choice, like Theming). This tab deliberately touched the shell + shared
styles for the scroll seam; that's a cross-cutting concern (as Theming is), not a tab-local change.

**Large-folder responsiveness.** Opening `C:\Windows\System32` (5,033 entries) used to freeze the whole
app for **5.2 s**, and every sort click and filter chip paid it again. Two causes in the list itself and
two contributors found beside them, all fixed; the page now reports **zero** unresponsive samples through
a `System32` load, sort, filter or full-list scroll (measured with a `WM_NULL` `SendMessageTimeout`
round-trip, which fails only while the UI thread stops pumping).
- **The rows list virtualizes.** The rows `ListBox` carries a `VirtualizingStackPanel` items panel;
  without it every row realized a `Border`, a nested `Grid` (whose `GridColumns.Definitions` binding runs
  `ColumnDefinitions.Parse`), a `Path` and four `TextBlock`s up front. The `ListBox`'s template scroller
  supplies the viewport.
- **`BulkObservableCollection<T>`** (tab-local) adds one `Reset(items)` that refills `Items` and raises a
  single `Reset` notification; a `Clear()` plus a per-item `Add()` was ~10,000 notifications on the UI
  thread for that folder. It backs **both** `VisibleEntries` and `FileSystemNode.Children`. Chosen over
  reassigning an `IReadOnlyList` property for two reasons: the tree still needs in-place
  `Insert`/`RemoveAt`, and a `Reset` clamps the `ScrollViewer` exactly as the old `Clear()` did, so scroll
  behavior is unchanged. **`SyncChildrenAsync` still merges and must never be turned into a reset** —
  it is what preserves node instances, expansion and selection across a "Show hidden" toggle or an
  auto-refresh.
- **Loading and empty states.** A navigation **clears the list up front** (the previous folder's rows
  outlived the breadcrumb by seconds, looking authoritative and staying clickable), then `IsLoading`
  drives a centered "Loading…" placeholder plus an indeterminate `ProgressBar.loadStrip` on the header
  hairline; `IsEmpty` says "This folder is empty" so a folder with nothing in it no longer looks like one
  still being read. The busy flag is **grace-gated at 150 ms** so ordinary folders never flash it, and
  `_activeLoadId` pairs with the existing `_pendingPath` guard: without it a load that finishes *before*
  the grace timer fires would have the timer latch busy back on with nothing left to clear it.
  `LoadEntriesAsync` takes `clearFirst` and `showBusy` so each caller says what it is — navigation clears
  and reports, the "Show hidden" toggle reports without clearing, and the watcher's auto-refresh does
  neither (nobody asked for it, and nothing is stale).
- **`ShellTypeNameCache`** memoizes the friendly type name **by extension** for one folder read. Both
  shells derive that name from the extension and attributes alone — Windows asks with
  `SHGFI_USEFILEATTRIBUTES`, which never opens the file — so one lookup answers every entry sharing an
  extension, and directories share a single answer. Measured on `System32`: the per-entry calls were
  **481 ms** of the read, which now completes in **30 ms**. Deliberately **per-read and unshared**:
  nothing to invalidate, nothing to synchronize.

## Network

**Live and functional** (built in phases). Matches the design comp's
Network page: six panels in two rows. The VM is constructed once in `MainWindowViewModel` and follows
the shared page lifecycle (it samples only while it is the visible tab — see *Lifecycle* below), reuses
the shared `Sparkline`, and adds **no new NuGet packages** (all
in-box: `System.Net.NetworkInformation`, `System.Net.NetworkInformation.Ping`, `System.Net.Dns`,
and `iphlpapi` P/Invoke). The `Network` `NavItem` (globe icon) sits between File Explorer and
Settings. Panels:
- **Adapters** — every adapter except loopback (physical + virtual), with a fixed-colour status dot
  (green connected / blue virtual / grey disconnected), status and link speed, via
  `AdapterInfoProvider` (managed `NetworkInterface`, async snapshot on a 5 s timer). The list
  asks for a capped height (`MeasureCap`) and scrolls, so many adapters don't push the page down,
  then fills the card the row gives it. A `MaxHeight` on the scroller would center it in the card with a gap above and below.
- **IP Configuration** — the primary adapter's IPv4 / mask / gateway / DNS / MAC / DHCP (monospace),
  from the same provider. Primary is chosen by `NetworkUsageSampler.SelectPrimary` (one source of truth).
  Two more rows, **Public IPv4 / Public IPv6**, show the address the internet sees. Like the Ping and
  DNS panels they send something off the machine, so they are **opt-in**: each shows a small Look up
  button whose tooltip names both `api.ipify.org` and `api6.ipify.org` and says it runs on Look up and
  again on Refresh (each button has its own accessible name). Nothing is requested at startup, on the
  sampling timers or on a Refresh that precedes the first ask; after the first Look up, toolbar Refresh
  repeats it (`PublicLookedUp`, the `_dnsResolved` shape). Both families are read concurrently over
  **https only**, off the UI thread (`Task.Run` inside `PublicAddressProvider`, so first-send proxy
  detection cannot stall the page), with a 4 s bound each. The shared `HttpClient` sends
  `Connection: close` and pools for 10 s at most, so a VPN or Wi-Fi switch shows on the next lookup, and
  the body is read through a 64-byte cap rather than buffered whole. A body counts only if it is a
  canonical address of the family asked for (IPv4: exactly four 1-3 digit octets, since
  `IPAddress.TryParse` accepts "12345" and "1.2"; IPv6: contains `:`), so a captive portal's HTML page
  or a v4 answer on the v6 endpoint reads "Unavailable". Each family fails independently — IPv6 missing
  on a v4-only network is a normal outcome (logged at Info), not an error banner. A generation counter
  lets only the newest lookup publish. **The public addresses are deliberately not in the diagnostics
  export** (`GetPrimaryConfigRows`): an export is shared, and it would carry the one address the user
  has not otherwise given anyone. The Network Help topic discloses the call as well.
- **Throughput** — live down/up **Mbps** as TWO stacked sparklines with **independent** dynamic
  scales (the comp's layout — unlike the Dashboard's single shared scale), via a second
  `NetworkUsageSampler` instance on a 1 Hz timer.
- **Active Connections** — netstat-style TCP+UDP table (Process · Remote · State · Protocol) with
  owning process names, on a 2.5 s timer. Windows reads the IPv4 `OWNER_PID` tables via feature-local
  `iphlpapi` P/Invoke (`GetExtendedTcpTable`/`GetExtendedUdpTable`); **Linux reads
  `/proc/net/{tcp,tcp6,udp,udp6}` and so includes IPv6**, attributing each socket by walking
  `/proc/[pid]/fd` for its inode. Rows are **keyed-diffed** in place (no flicker); de-duplicated by
  identity key in `ConnectionsProvider` (two UDP sockets can share PID+local endpoint, which would
  otherwise break the diff), sorted, **capped at 100** with an honest "N active · showing 100" caption.
  IPv6 endpoints are bracketed so the port is not mistaken for a hextet. PID→name is cached with
  stale-PID eviction and resolved per platform: Windows appends `.exe` and names 0/4 "System
  Idle"/"System"; Linux does neither (PID 4 there is a kernel thread) and shows "—" for a socket whose
  owner an unprivileged reader cannot see. Either way an unnameable process falls back to "PID n".
- **Ping** — **opt-in**, and the target defaults to **the machine's own gateway** (`NetworkGateway`,
  seeded off the UI thread and never over a value already typed; empty when there is no gateway).
  The panel's button is **Start/Stop**; Enter in the field applies the target and starts, because a
  text box that stops the monitor would surprise. Nothing sends until Start is pressed: this used to
  be a continuous 2 s ping to a hard-coded `8.8.8.8` begun in the **constructor**, so the app pinged a
  public resolver from launch — around 43,000 ICMP a day — whether or not the tab was ever opened,
  with nothing in the UI disclosing it. Still in-box `Ping`, 2 s timer, 1.5 s timeout, in-flight
  guarded; console-style last-3 replies + rolling avg-RTT / loss (`PingMonitor`). `ToolkitHostValidator`
  is deliberately **not** reused here — the value reaches managed `Ping.SendPingAsync` as a host
  string, with no process and no argument list, so there is no flag for it to become.
- **DNS Lookup** — **user-initiated**: one-shot resolve via in-box `Dns.GetHostEntryAsync` (3 s
  `CancellationTokenSource`), console-style output with record type (`DnsLookupProvider`). The field is
  seeded with `example.com` but **nothing resolves until Look up is pressed**, and Refresh re-resolves
  only once a lookup has been run — a manual refresh must not become the first packet the panel ever
  sent. It, too, used to fire from the constructor. **The latest submit wins:** each lookup takes a
  generation number and publishes only while it is still current, because a single-label name can take
  seconds to fail and used to land after, and overwrite, a newer lookup. Look up shows a `Resolving
  <host>…` footer at once so a slow answer does not read as an ignored Enter; Refresh re-resolves
  without it.
- **Open in browser** — both probe panels' fields carry a small link icon that opens the typed host in
  the default browser (`HostLink` composes the URL, `IWebLinkOpener` launches it). **https only**, the
  rule `ToolkitRunner` already enforces on every URL the app opens: a router's admin page reached from
  the Ping field is often http-only and will fail in the browser, which the user fixes in the address
  bar — the app never hands the shell another scheme. The icon is **disabled rather than hidden** on an
  empty or unusable host, so the affordance is discoverable before anything is typed, and only a failed
  launch raises a notice: a browser that opens is its own confirmation.
- **Lifecycle** — the tab is **no longer always-on**. `IActivatablePage` + `SamplingGate` start its
  timers when it becomes the visible tab and stop them when it stops being one; the ping monitor
  additionally waits for the user, and its on/off survives leaving the tab, so returning finds it as
  it was left. Measured: ~3 % of one core with the tab visible and pinging, ~0.2 % once another tab
  is selected.

Cross-cutting seams this tab added (both signed-off): the throughput sampler was **moved** from
`src/Tabs/Dashboard` to **`src/Services/Network`** (see *Folder Structure*) so Dashboard and Network
share it, and a new marker interface **`ILiveSamplingPage`** (`src/Shared`) lets the toolbar **Live**
pill pause/resume every sampling page — `MainWindowViewModel.ToggleLive` now routes through it over
`Nav.NavItems` (Dashboard + Network) instead of calling the Dashboard directly. Toolbar **Refresh**
routes through the existing `IRefreshablePage` (re-samples throughput, re-reads adapters/connections,
re-pings, re-resolves DNS). The ping/DNS console insets **follow the theme** through the per-theme
`Console*` brushes — see *Console insets* under *Accessibility*. **Deferred:**
IPv6 connections (the OWNER_PID tables use different 16-byte-address structs).

## Processes

**Live and functional** (built in phases). A Task-Manager-style live process view: the
list **split three ways — Apps / Background processes / Windows processes** (per `ProcessClassifier`
+ `ProcessCategory`), per-process **PID / status / CPU % / Memory / Disk / GPU %**, **sortable
column headers**, a summary strip (**process counts per group**, **total CPU %**, **total
Memory %**, **total thread count**), **End task** (behind a confirmation overlay — killing a
process is destructive) acting on the whole selection, and native **Properties** (the exe's shell
property sheet) acting on the primary row. Multi-process apps **collapse into a single entry** with aggregate metrics,
expandable via a chevron: `ProcessTreeBuilder` nests a
process under its parent only when the parent is in the snapshot **and shares the same image name**,
so Edge's ~27 `msedge.exe` helpers fold into one Edge row while unrelated apps aren't swallowed under
`explorer.exe`. Data is **in-box, no new dependencies, no admin**: `System.Diagnostics.Process`
(CPU % via `TotalProcessorTime` diff, memory, threads, status, exe path), a feature-local
`GetProcessIoCounters` P/Invoke for Disk MB/s, PDH `\GPU Engine(*)` for GPU % (see the note below), and `ProcessClassifier`'s kernel32/user32/dwmapi P/Invoke for the two things managed
enumeration can't report: **parent PIDs** (a Toolhelp32 snapshot) and the **category** — the classic
"alt-tab window" test via `EnumWindows` marks an **App** (UWP frames re-attributed from
`ApplicationFrameHost.exe` to the hosted process), Session 0 isolation via `ProcessIdToSessionId`
marks a **Windows** process, and everything else is **Background**. Task Manager's own rules are
undocumented heuristics, so this is "close and correct", not byte-exact on every edge case.
**Live on Linux too (M9).** `LinuxProcessSnapshotProvider` walks `/proc` and reads five small files per
process — `stat`, `status`, `cmdline`, `cgroup`, `io` — of which **only `stat` is required**: a PID whose
`stat` has gone is a process that exited mid-walk and is skipped, which is the normal case rather than the
exceptional one. `ProcessGpuSampler`, `ProcessMemorySampler` and `ProcessClassifier` are reached only from
the Windows provider, so the Linux one replaces all three rather than seaming them. Names come from
`cmdline`'s first **NUL-separated** argument (basename, **no `.exe`** — that suffix is the Windows
provider's), falling back to `comm`, which truncates at 15 characters. A process that **rewrites its
title** over its arguments (sshd's `sshd: user@pts/0`, a Chromium renderer) also falls back to `comm`,
since its argv[0] is not a path. CPU% is the `utime + stime` delta
over `USER_HZ` (hardcoded 100 — there is no rootless `sysconf(_SC_CLK_TCK)`), wall clock and core count.
`LinuxProcessClassifier` replaces the window test with `/proc/[pid]/cgroup`, because **the X11 route is a
dead end**: the target desktop is GNOME on Wayland, where no client may enumerate another's windows by
design. Its rules run in order — kernel thread → System; root-owned or `system.slice` → System;
a `.service` leaf → Background; `app.slice` or an `app-*.scope` leaf → App; else Background. **The
`.service` test must precede the `app.slice` test**, because modern systemd puts user *units* inside
`app.slice` alongside launched app scopes, and the other order files every user daemon as a foreground app.
The kernel-thread rule keys on an empty `cmdline`, so it **exempts zombies** — a zombie has lost its
address space too, but it is the corpse of a user process and its cgroup still places it.
`ProcessGroupNames` captions the third group **"System processes" on Linux**, since
`ProcessCategory.Windows` means "Windows process" on one platform and "system process" on the other; the
enum member keeps its name because only the display strings differ. **Permanent gap:** per-process GPU has
no rootless Linux source, so that column is always 0 — not a TODO.
**The GPU column follows Task Manager's per-engine rule**, the same `GpuEngineLoad` the adapter totals use
(see *Multi-GPU*): a process's figure is its busiest physical engine across every adapter, its instances on
one engine summed. It used to sum by (PID, engine type) with no adapter, so a process on both GPUs, or on
several Copy engines, read their total.
**The per-process Network ("NET") column was REMOVED BY DESIGN** (2026-07, branch
`processesRemoveNET`) — there is no in-box, non-admin per-process network-rate API on Windows (Task
Manager uses ETW kernel providers, needing the `TraceEvent` package + admin), so rather than ship a
permanent "—" the column was deleted outright: header, data cell, sort key and all. This is **not
deferred work** — do not re-add the column or build toward it without an explicit task. The table is
7 columns.
**Reworked on branch `performanceTabUpdates` (2026-08)** — nine gaps closed in eight phases. What changed, and the decisions
behind it that must not be quietly undone:
- **Columns never drop; the table scrolls.** `ProcessTableLayout` lost its four drop-tier definition
  strings and its `ShowStatus`/`ShowDisk`/`ShowGpu` flags. The header and the rows now share one
  horizontal `ScrollViewer` whose content is floored by `MinTableWidth` (from the shared
  `WeightedRowLayout.RequiredWidth`, so one piece of arithmetic answers "does this weighted row still
  fit" for the widget board and this table alike). **The scrolled content's Width is pinned to the
  viewport on purpose:** a horizontal scroller measures its child with infinite width, where a
  `TextTrimming` cell reports its FULL text width — without the pin, one long process name widens the
  table past the window and leaves the scrollbar up for good. *Known cosmetic cost:* in a narrow window
  the row list's vertical scrollbar is inside the scrolled content, so it sits off screen until you
  scroll right (the wheel still works). Pinning it to the viewport means taking it out of the
  shared-width content, which is exactly what the header's 30px gutter exists to keep aligned.
- **The table follows text scale.** The column minimums are widths of text, so `MinTableWidthAt` multiplies
  them by the scale (the gaps stay put) and the grid's `MinWidth` binds to `ProcessesViewModel.MinTableWidth`;
  the view feeds the scale from `TextScaleWatch`, which reads the Caption rung. Columns still never drop —
  a 150 % table scrolls sideways sooner. The filter box has a `MinHeight` of 30 rather than a `Height`, and
  the row checkbox is the Subhead rung square (15px at 100 %), so both grow with the text beside them; the
  chevron slot widens past 16px only once its glyph needs it. STATUS is sized for "Not responding", and
  still ellipsizes with a tooltip as a backstop.
- **Columns are drag-reorderable and persisted.** `ProcessColumnId` + `ProcessColumns` (one table of
  per-column minimum width and weight) + `ProcessColumnOrder` (the codec). Each cell binds its
  `Grid.Column` to a view-model index, so a reorder moves cells rather than rebuilding the table.
  **Name is pinned leftmost and is not draggable** — it owns the tree indent, the expand chevron and the
  selection box, and a hierarchy indented from the middle of the table is unreadable.
  **The header drag takes its pointer capture on the first move past the threshold, NOT on the press.**
  Header cells are buttons; capturing on the press strips the capture the button takes for its own
  click and every column stops sorting. `MoveColumn` is silent so the drag can preview live; only the
  release calls `CommitColumnOrder`, or one gesture rewrites `settings.json` dozens of times.
- **Multi-select.** A `HashSet<int>` of selected PIDs is authoritative — rows are transient, so like
  `_expandedPids` the set is what survives a poll, a re-sort and a filter. A box per row, Ctrl-click,
  Shift-range and a drag down the list all feed it, and a box on each group header takes the group.
  Ranges read straight down the screen, through the group headings, not per group. **Selection is
  pruned against the LIVE processes, not the visible rows:** a row the filter is hiding is still a
  process the user picked, and only exiting drops it. `SelectedRow` survives as the *primary* row, for
  the things that can only act on one (Properties' shell dialog).
- **The selection boxes are hand-drawn on `Button.bare`, not Fluent `CheckBox`es.** That template
  carries a fixed 20px box and its own minimum height, which between them added 16px to every row;
  constraining it clipped the box into a lozenge with no tick rather than scaling it. Do not "simplify"
  them back to a `CheckBox`. (`CheckBox.optionCheck` is still the right control in the options popup,
  where the row height does not matter.)
- **End task ends what the selected rows stand for, not the PIDs they carry.** A collapsed row shows its
  whole subtree's aggregate CPU and memory but carries only the root's PID, so ending the selection alone
  killed the root and left a multi-process app's helpers running — and because the row was dropped
  optimistically, it looked like it had worked until the next poll re-listed the orphans. `ProcessEndScope`
  resolves the selection against the tree, taking descendants **only for a collapsed node**: an expanded
  one's children are rows of their own, which the user selects or does not. The confirmation prompt counts
  the resolved processes, so it cannot promise one and end twenty-seven. This is deliberately **not**
  `Kill(entireProcessTree: true)` — nesting here needs a matching image name, so the OS tree is not this
  tree, and that call would end processes the row never claimed and give one boolean for all of them.
- **A kill is confirmed, not assumed.** `Process.Kill` only *requests* termination, so `ProcessEndBatch`
  issues every kill first and then watches the survivors against **one budget shared by the whole batch**
  (waiting per process would cost thirty budgets for thirty rows). Anything still alive at the deadline is
  a failure and **keeps its row and its place in the selection** — a survivor has to be visible, which is
  the whole point. Only confirmed exits are removed.
- **A failure says why.** `ProcessEndOutcome` separates denied (needs elevation — actionable) from
  unresponsive (not), and an already-exited process is a removed row with nothing said about it rather
  than a failure the user can do nothing about. The message stays the page-local orange `ActionMessage`,
  **not** `NoticeService`: that banner is green, success-only and expires after five seconds.
- End task works over **PIDs**, not the visible rows, for the same reason the pruning does, and the scope
  is re-derived on confirm because a poll can retire a PID while the overlay is up. The command is async
  and non-reentrant, so the kills and the wait leave the UI thread and the button disables itself while it
  runs. The kill sits behind `IProcessTerminator` purely so it is testable — it used to be a bare
  `Process.Kill()` no test could reach without killing something on the machine running the suite.
- **The actions live on the table's filter row**, not the summary strip, beside the rows they act on and
  next to a selection count. Below `560px × text scale` of page width the row stacks
  (`ProcessTableLayout.StacksFilterRow`): the filter takes a full line and the actions wrap under it. A
  failure message sits under the table, and the selection count's room is reserved, so selecting never
  moves the rows. Rows also carry a context menu (End task / Properties / Expand-collapse / Copy PID)
  **declared once and shared**, never per row — a per-row `MenuFlyout` would build a few thousand controls
  for a list this long. Nothing in it binds to a row: the right-click puts the row into the selection
  first (`PrepareContextMenu`: outside it replaces the selection, inside a multi-selection the row becomes
  the primary one and the rest stay), **on the tunneling press**, so it lands before the flyout opens.
  `ContextRequested` was tried for that and silently never fired.
- **A plain click on the row that is the whole selection deselects it** (`ProcessRowClick`). It is
  decided on the tunneling press (click count 1, no modifier, left button) and carried out by the row's
  tap, since by the tap a double-click's first click has already changed the state; a drag cancels the
  tap, so it never clears. A row inside a multi-selection still collapses to itself.
- **Group sections fold**, and double-clicking a row does what its chevron does. Folding hides the list
  and nothing else — the count, the filter and the selection keep meaning the same thing.
  `Reveal` (a universal-search jump) unfolds the target's group first, so the row it selects is visible.
- **Placeholder rows until the first enumeration lands**, because an empty list reads as "no processes
  running". `HasLoaded` is set on success AND on failure, never on cancellation: a page that failed has
  an answer, whereas a cancelled read means the user left and nothing was learned. The summary reads
  `Placeholders.NoReading` rather than `0` until then, and on failure, since the count is unknown, not
  zero. There is deliberately **no grace period** (unlike File Explorer's load strip): that exists to
  stop a spinner flashing on a fast transition, and this is the page's initial state.
- **What is remembered, and what is not.** Column order is persisted by default, with a Reset in the
  Options popup. Folding and sorting are **opt-in** (`RememberCollapsedGroups` / `RememberSort`), since
  both are usually a glance rather than a preference. Each reports a change only while its toggle is on,
  nothing is written for a toggle that is off, and seeding a saved value on startup is quiet so it does
  not write straight back. `PreferencesChanged` is the one event the shell hooks to `Persist`.
- **Row density** is `procRow` padding 16,7. It was tightened to 16,5 once and that read squished beside
  the app's own file rows, so the rebalance against File Explorer put it back: the row now sits at about
  33px against the file list's 32. `Button.chev`'s negative margin must stay in step with it, as its own
  comment says. `SortableColumnHeader` gained `ContentAlignment`: both call
  sites used to align the *control*, which shrank it to its label and left the rest of the column dead
  to a click.
- **Alignment rule: text columns left, numeric columns right, each header aligned with its values; the
  toolbar filter left and its actions right.** Numeric means a measure (CPU, Memory, Disk, GPU) or an
  identifier (PID), so PID is right-aligned like the rest and its header leads with the sort arrow
  (`ArrowFirst`) so the label sits flush with the digits. PID alone carries a small right inset (`PidInset`)
  on header, cells and placeholder bar, because the column gap is 4px and STATUS, its default neighbor, is
  left-aligned text. The header takes it through `SortableColumnHeader.ContentInset` (button padding), never
  a Margin, so the whole cell stays clickable and the drag drop-targets keep their full bounds. PID's
  minimum width is 59px, the most that leaves CPU (72 / 0.85) as the column that sets `MinTableWidth`; a
  seven-digit PID can still clip at that floor. Keep any new column to the same rule.
Shared code this produced: `OrderResolver` (`WidgetOrders.Resolve`'s body, now reached by columns too),
`EnumListCodec`, and the promotion of `CheckBox.optionCheck` and `ToggleButton.optionsToggle` to
`SharedStyles` (their File Explorer copies deleted — a local style silently outranks the shared one).
Follows the shared page-lifecycle pattern (constructed once in the shell; `IRefreshablePage` +
`ILiveSamplingPage` + `IActivatablePage` + `IDisposable` + `ISelfScrollingPage`), the Network tab's keyed-diff live table
(via the shared `CollectionReconciler`, so rows are reused and the list doesn't flicker), and the
File Explorer sortable-header + Properties patterns. The list polls on its own 2 s timer
(enumerating every process is heavier than a single counter); the summary strip's system-wide
CPU %/Memory % come from the shared `SystemMetricsService`.

## Performance

**Live and functional** (built in phases). A Task-Manager-style resource
drill-down per the design comp: a left **resource-selector** rail (CPU · Memory · Disk 0 (C:) · GPU ·
Ethernet) of `ResourceRow` item VMs swaps a right **detail pane** — one large utilization chart
(reuses the shared `Sparkline`, fixed 0–100 axis + gradient fill + background grid) plus a 4-tile stat
strip (`StatTile` item VMs). The rail **always lists every detected device**: a Primary / All devices
toggle (and the persisted `PerformanceShowAllDevices` setting behind it) was removed because "All devices"
is the only view worth having, and hiding a second disk or GPU behind a switch made the page look as if it
were missing hardware. An old `settings.json` still carrying that key loads fine, since the store ignores
members `AppSettings` no longer has (`SchemaVersion` stays 1). The **adapter row** shows both directions,
"↓ receive" over "↑ send", each in its own series tint — under the adapter's name a receive-only figure described half its
traffic. **Above about 120 % text the reading moves under the name**, on every card alike
(`PerformanceRailLayout`): beside it, the name was trimmed to nothing in the rail's width. The column is not
widened, since the detail pane needs the room. An adapter's pair shares one line there only if it fits, and a
trimmed name or sub-label shows its full text as a tooltip (the card's note shows elsewhere on the card).
The rail's minimum also rises from 180 to 210 while stacked, or a long rate ran past its card. This is the
one chart on which every grid line is labelled both ways, both axes are named, and the per-core / per-engine
cells carry their two ends; see the charting grades in AGENTS.md.
Self-contained tab under `src/Tabs/Performance/` (`PerformanceView` +
`PerformanceViewModel`), master-detail like File Explorer via **`ISelfScrollingPage`**, reusing the
selectable-item pattern (`NavItem` / `FilterOption`) and shared styles. Series colours come from
`ChartPalette` through `ThemeService.BrushFor`, keyed by each row's `ChartSeries` identity — this tab
parsed its own hex literals until that changed, so CPU read one colour here and another on the
Dashboard. **All five resources are wired live**: each subscribes to the shared `SystemMetricsService`
(CPU / Memory / Storage / GPU / Network), keeps its own 60-sample `MetricHistory`, and pushes into the
selected row; static hardware labels load once via the
`*InfoProvider` async-WMI providers. Implements `IRefreshablePage` (toolbar Refresh re-samples every
metric), `ILiveSamplingPage` (Live/Pause is the shared service's), `IActivatablePage` (it samples only
while it is the visible tab) and `IDisposable`. No new packages,
no new shared controls. The CPU **Speed** tile is live: a page-local `IProcessorFrequencySampler`
(`src/Services/SystemMetrics`, chosen by `ForCurrentPlatform()`). The Windows arm reads the PDH
`\Processor Information(_Total)\% Processor Performance` ratio and `CpuSpeedFormatter` scales the WMI
base clock (`CpuStaticInfo.MaxClockMhz`) by it — exactly Task Manager's Speed figure, so it rises above
the base clock under Turbo (deliberately uncapped) and falls at idle. The Linux arm instead reports an
absolute MHz reading, which the formatter uses as-is; that is why `ProcessorClockSample` carries both
shapes rather than one number. Pumped on the page-local throughput timer (fixed 1 Hz, not retimed by the
Settings refresh interval) and on Refresh; degrades to "—" if no source is readable. This is
page-local, like the disk/GPU/per-core samplers — the shared CPU feed carries only the clamped
utilisation figure, and this reads a *different* counter, so `ProcessorUtilityCpuSampler` /
`SystemMetricsService` were untouched. The Memory **Cached** tile is live too:
`WindowsSystemPerformanceProvider` (in `Services/SystemMetrics`, behind `ISystemPerformanceProvider`;
it was page-local as `SystemCacheProvider` when first built) calls the in-box psapi
`GetPerformanceInfo` and scales its
`PERFORMANCE_INFORMATION.SystemCache` (pages) by the struct's own `PageSize`, which `MemoryCacheFormatter`
renders as binary GB — Task Manager's own "Cached" figure (verified against it: 15.3 GB on the tile vs
15.42 GB summed from the standby + modified page-list counters). **This corrects the old rationale**,
which claimed there was no source short of "adding a PDH counter to the pure-Win32 memory sampler": it
is *not* a PDH counter, needs no admin and no package, and — like `GlobalMemoryStatusEx` — is an
absolute one-shot reading, so it needs no rate-style sampler. (Do **not** reach for the PDH
`\Memory\Cache Bytes` counter instead: that reports the system *working set*, a different and far
smaller number — 0.5 GB where Cached was 15 GB.) Deliberately a **page-local** P/Invoke under
`src/Tabs/Performance/` (the `ShellInterop` / `ConnectionsInterop` precedent), so the shared
`MemoryUsageSampler` and the `MemorySample` record — consumed by Dashboard and Processes too — were
**left untouched**. (Both have since moved and been seamed: the reader is
`WindowsSystemPerformanceProvider` behind `ISystemPerformanceProvider` in `Services/SystemMetrics`, and
the sampler is `WindowsMemoryUsageSampler` behind `IMemoryUsageSampler` — M6. The rationale above still
holds; only the names and the folder changed.) Unlike the Speed tile it is read inside `UpdateMemory` on the shared memory tick,
so it re-times with the Settings refresh interval, pauses with the Live pill, updates on Refresh, and
blanks to "—" alongside its neighbours if that feed faults. The GPU **VRAM in use** tile reads
**"used / total"**, the same convention as the Memory rail caption ("19.5 / 32 GB": used to one decimal,
total whole from 10 GB up and to one decimal below, so a small total never reads under its usage), so the label states which quantity it shows and both numbers appear. The total is static
(DXGI's dedicated video memory, carried on `DeviceInstance.VramBytes` from the inventory); the usage is
sampled per tick (`GpuAdapterSample.DedicatedUsedBytes`: PDH `\GPU Adapter Memory(*)\Dedicated Usage` on
Windows, amdgpu's `mem_info_vram_used` on Linux). An adapter whose total is under 1 GiB reads MB for both
("0 / 460 MB"); an unknown usage reads "— / 12 GB", never a fake 0; an unknown total is a bare "—"
(`GpuMemoryFormatter`). **Shared GPU memory has its own tile, "Shared memory in use"**, right after the
VRAM one and on the same convention: each tile is "usage / total" under a label naming its pool. The total is
DXGI's `SharedSystemMemory` (`DeviceInstance.SharedBytes`) and the usage is PDH
`\GPU Adapter Memory(*)\Shared Usage` summed across `_phys_N` — the third counter on the sampler's one query,
and exactly the pair Task Manager's "Shared GPU memory" reads, with no other arithmetic. On Linux it is
amdgpu's GTT (`mem_info_gtt_total` / `mem_info_gtt_used`), the system memory the card can map; other drivers
publish none. **An adapter whose shared total is unknown or 0 gets no tile at all** rather than a dash or a
zero, so a GPU row has four tiles or five. An integrated GPU shows both: a small dedicated carve-out and a
large shared pool. A saved tile order from before the tile existed places it beside "VRAM in use", its
declared neighbor. **One saved tile order covers every GPU** (`performance.stats.gpu`), so reordering tiles
on a GPU with no shared pool saves an order without the shared tile; on a GPU that has one, the tile then
returns beside "VRAM in use" rather than where it was last dragged. On Windows every real adapter reports a
shared total, so in practice this arises only on Linux with a non-AMD card beside an AMD one.

**Copy, Video Encode and Video Decode have tiles too**, after 3D and in Task Manager's order — its other
three default graphs, so they read without switching to Per engine. Each is the busiest engine under that
label, the same per-type rule as 3D (`GpuEngineTiles`). Two decisions: **a tile exists only for an engine
the adapter publishes** — it is added the first tick that engine reports, and an adapter without one (or
Linux, which has no engine map) has no tile rather than a 0 %; and **only unambiguous names map**. AMD
publishes its encoder as "Video Codec", which serves decoding too on some parts, so the Radeon iGPU has Copy
and Video Decode tiles and keeps Video Codec in the Per engine grid under its own name. A GPU row therefore
has four to eight tiles. **"Reports" means a process has used that engine**: PDH's `\GPU Engine(*)` counters
are per process, so an engine no process has opened has no instance yet, and its tile appears the first time
one does (a video starting, say), not when the page opens. Once a tile exists, a tick that names the engine
reads its load, one that names other engines but not this one reads 0 %, and a tick with no engine map or no
reading at all shows "—" rather than keeping the last figure.

**One saved tile order covers every GPU**, and its re-application is keyed by tile id: two GPUs with the same
number of tiles under different labels (say Video Encode on one, Video Decode on the other) used to keep the
first one's permutation, because `ChildOrder` only rebuilt on a change of count. It now also rebuilds when the
ids change (`ChildOrder.Sync(ids)`, called from `ReorderablePanel.CollectVisible`). The shared tile's caveat
above still applies to a tile one GPU has and the other lacks.

**Below the tiles, a GPU lists its details** with `InfoRow`, as Task Manager does beside its graphs: Driver
version, DirectX version and Physical location (`GpuDetailRows`). **A fact the adapter does not publish has
no row** — no dash — and an adapter with none has no list. **They are a separate read, not part of the
inventory** (`IGpuDetailsProvider`): on Windows the DirectX probe loads `d3d12.dll`, `D3D12Core.dll` and the
vendor's user-mode driver into the process, can wake a sleeping discrete GPU on a hybrid laptop, and a
driver crash there cannot be caught. Every page loads the inventory, so carrying them there cost the
Dashboard, Storage and every Refresh that work; now only the Performance tab asks, once its GPU rows exist,
off the UI thread. `ForCurrentPlatform()` is one process-wide `GpuDetailsCache`, so each adapter is read once
per run (about 0.5 s on the dev box) and a Refresh is served from memory. A rebuilt row keeps its list until
the read returns.
- **Driver version** is `Win32_VideoController.DriverVersion` through the shared `VideoControllers`, the same
  rows the Hardware tab's Graphics card now reads, so the two tabs cannot disagree. Those rows have no LUID,
  so they join to DXGI by PCI identity (`GpuDriverRows`, the sensor readers' join). On Linux it is the
  module's own version (`DrmCardFacts.DriverVersion`); in-tree amdgpu has none, so its row is omitted.
- **Physical location** is the device's `LocationInformation` registry value. pci.sys stores it as a resource
  reference with the arguments appended (`…;PCI bus %1, device %2, function %3;(1,0,0)`), so the tuple is
  parsed and re-worded rather than shown raw (`PciLocation`). A card in a numbered slot carries the slot first
  (`…;PCI Slot %1 (PCI bus %2, …);(3,1,0,0)`), and the last three values are taken; the plain-text forms of
  both are read too. On Linux it is the card's PCI address, which is
  **hex** — bus `0f` is "PCI bus 15", matching Windows. Two cards of one model match the same device rows and
  cannot be told apart by PCI ids, so each gets the shared driver version but **no location** rather than a
  guessed one.
- **DirectX version** is "12 (FL x.y)" from `D3D12CreateDevice`'s documented capability test: with a null
  `ppDevice` it returns a success code for a supported feature level (S_FALSE is the documented one; any
  success counts) and hands back no device — but it still loads `d3d12.dll`, `D3D12Core.dll` and the vendor's
  user-mode driver, which is why this read is kept off the inventory. Levels are tried from 12_2 down to 11_0
  on the live DXGI adapter; no admin is needed. **It reports the real Direct3D 12 maximum, which can differ
  from Task Manager**: the RTX 3060 reads "12 (FL 12.2)" here where Task Manager may show "12 (FL 12.1)".
  The higher figure is kept because it is what the hardware supports. A machine with no Direct3D 12 is
  noticed once, logged once, and not probed again that run. Linux has no DirectX and omits the row. The
  probe and the driver read soft-fail independently.

The detail pane now scrolls on its own: at a large interface or text size the details would otherwise sit
past the window's foot on a self-scrolling page.

**GPU Temp and Power are live too** (2026-07). This **supersedes the old claim that
there was no source** — there is none *in-box*, but every display driver installs its vendor's own SDK, so
no package, no redistributable and **no admin** are needed. Support by vendor:
- **NVIDIA — temperature and power.** Temperature from NVAPI's `NvAPI_GPU_GetThermalSettings`, power from
  NVML's `nvmlDeviceGetPowerUsage`. Power deliberately does **not** go through NVAPI: its power call
  (`ClientPowerTopologyGetStatus`, `0xEDCF624E`) is **absent from NVIDIA's published `nvapi_interface.h`**
  and known only from reverse-engineered sources, whereas the NVML one is documented and supported.
  Verified on a GeForce RTX 3060 against `nvidia-smi` — power agreeing to the watt over consecutive samples.
- **AMD — temperature (verified), power (written but unverified).** Temperature from ADL's PMLOG snapshot,
  preferring `TEMPERATURE_EDGE` and falling back to `TEMPERATURE_GFX` (integrated parts report no edge
  sensor) — verified on a Radeon(TM) Graphics iGPU. Power reads `BOARD_POWER` on **discrete boards only**
  and has never produced a reading on real hardware; see *Deferred work* before trusting it. **ADL, not
  ADLX**: ADL's exports are flat C functions needing only `[DllImport]`, where ADLX's C API is
  interface/vtable-based.
- **Intel — neither** (no reader written; see *Deferred work*).

Design notes worth keeping: each vendor is one `IGpuSensorReader` behind `GpuSensorProvider`, so vendors
are swappable and never entangled; readers are contracted **never to throw**, and one that does is logged
once and dropped for the session. Every vendor **and every metric** degrades independently — a board that
reports temperature but not power shows one and blanks the other. Attribution is by **PCI identity, not
LUID** (no vendor SDK exposes a LUID): `GpuAdapter`/`DeviceInstance` now carry a `GpuPciId` read from the
`DXGI_ADAPTER_DESC1` fields that were already being fetched and discarded, and NVAPI/NVML/ADL all report the
same ids — so the join is exact, not positional. Each vendor's libraries initialize **lazily** on the first
adapter that reader is asked about (measured ~37 ms for NVIDIA, ~26 ms for AMD, once each), and cost
~0.6–1.0 ms per 1 Hz tick for both GPUs thereafter. Two ADL traps are handled and must not be "fixed": its
`AdapterInfo.iVendorID` is **unusable** (reports `0x03EA` for AMD, `0x000A` for NVIDIA), and it enumerates
other vendors' adapters, listing each GPU once per display output — hence `PnpPciParser`. This reached
outside `src/Tabs/Performance/` only to add `GpuPciId` to `GpuAdapterProvider` and thread it through
`DeviceInventory`, both under explicit sign-off.

**`Reveal(deviceId)` is the jump in**, the counterpart to the detail header's jumps out, and the Dashboard
is its first caller. Rows carry the `DeviceInstance` id they were built from, so an id names one device
rather than a kind. Two decisions inside it. Every device is always in the rail, so a reveal never has
anything to un-hide. And a reveal that arrives **before its row exists** is held until the async inventory
load builds it, the arrangement the Network tab already uses for an early adapter reveal. That second one
needed a fix to hold: the rail
matched its surviving selection **by reference**, and a rebuilt disk or GPU row is a new object, so the
toolbar Refresh dropped the selection back to the CPU. It matches by device id now.

**The detail header carries the resource's alert bell**, beside its name and before the jump link: each
`ResourceRow` holds the shared `AlertSwitch` for its kind (`Alert`), so every disk shows the one
disk-activity switch and every GPU the one GPU switch, exactly as the watcher reads them; the adapter row
holds none and the bell hides itself, so the link sits where it always did. Written up under *Settings → Alert bells*.

**The detail pane fits the page at the 640 window minimum.** Its column's `MinWidth` is 220, so nothing
inside it may insist on more: the jump link's label trims (the lead is built from `DockPanel`s, since a
horizontal `StackPanel` measures unbounded), the Overall / Per core toggle drops under the chart caption
when the two do not fit and stacks its segments when they cannot sit side by side, and the GPU details card
gets its 320 width from a spacer inside it rather than a `MinWidth`, which would hold in a narrower pane and
cut the values off.

## Toolkit (shown as Utilities)

Designed as a **"Commands"** tab, built as **Toolkit**, and renamed **Utilities** in the UI (work item
33): Toolkit sat badly beside the plain-noun page names. **The UI name is Utilities** — nav label, page
header, Help copy and the Help shortcuts group — while code, folders, namespaces, type names,
`ShortcutScope.Toolkit`, widget ids (`toolkit.form`, `toolkit.log`) and the persisted settings
(`PinnedCommands`, `CustomCommands`) all keep **Toolkit**, so no saved state moves. Write "Utilities"
in anything a user reads and "Toolkit" for the code.
- **The old name still finds the page.** `NavItem.Keywords` carries aliases (`Toolkit`, `Tools`,
  `Commands`) and `PageSearchProvider` scores them after the subtitle, so a current name always outranks
  an alias. Because the page results are read from the nav list, a future rename needs only a keyword.
- **Stored recents heal on load.** `RecentSearches.TryDecode` maps a persisted Page recent keyed
  `Toolkit` to `Utilities` (key and, when it is the old name, the title), so an existing install lists the
  new name and reopening finds the page. Narrow on purpose: Page category and that one key only.
- The Execution Log export suggests `DashDetective-utilities-log-…`, and its text header reads
  "Utilities execution log". The Help topic key `page.toolkit` is an internal identity and stays.

It is the **ninth** tab, sitting between Hardware and Settings, which is why the
Ctrl+digit tab jumps run **Ctrl+1 … Ctrl+9**.
- **What is built:** a filter bar (search box + category chips + result count) over a grouped command
  list, beside a pinned 340px **Execution Log** panel. The taxonomy is treated as *format*, not data:
  four categories (`ToolkitCategory` — Folders / System Tools / Diagnostics / Docs & Links) and five
  entry kinds (`ToolkitEntryKind`, each with a badge label, colour and glyph) exist and are tested.
- **Execution is live.** Activating a row runs its `ToolkitAction` through `ToolkitRunner` and prepends a
  stanza to the Execution Log. A row that names a place on disk is the exception: it opens the in-app File
  Explorer instead (`ToolkitViewModel.Run` → `FileExplorerRevealRequested` → the shell's existing
  `RevealFile`), with Windows Explorer on the row's one secondary icon.
- **The activation model** (work item 35). Every row has **one default action**, and it is stated
  before activation: the row body's tooltip reads *Double-click or press Enter:* followed by
  `ToolkitEntry.DefaultActionText`, then the description on a second line. Per action kind: a folder
  the app can open → *Open in DashDetective's File Explorer*; a folder it cannot (a `shell:` location)
  → *Open in Windows Explorer* (*your file manager* off Windows); `Launch` → *Launch in its own
  window*; `Capture` → *Run — output goes to the Execution Log*; `Elevated` → *Run as administrator*;
  `OpenUrl` → *Open in your browser*. **Secondary actions are explicit icons**, each doing something
  the body does not: Windows Explorer on a location row, edit/delete on the user's own, pin and copy on
  every row. The in-app File Explorer icon was removed because it repeated the body, and the Explorer
  icon is hidden on a `shell:` row for the same reason — its slot still holds, so the badges stay
  aligned. **Nothing runs without a deliberate action on the row.** The body's screen-reader name is
  `AccessibleName` (command, then default action), since the tooltip does not carry the command. The
  secondary icon's own tooltip still says "Windows Explorer" on Linux; no platform wording helper
  existed for it.
- **A click selects; activating is deliberate** (work item 36). A single click on a row body only sets
  `ToolkitViewModel.SelectedEntry` (the row takes the `selected` fill, as File Explorer and Processes
  rows do). The row is activated three ways, all through the one `RunCommand`: a **double click**
  (`ToolkitView.OnRowDoubleTapped` → `Activate`), **Enter** (the page's `ShortcutId.Activate` case),
  and the **play button** on a row that starts a program (`ToolkitEntry.HasRunButton` — Launch,
  Capture, Elevated; a folder or a link only navigates, so it gets none). Enter inside the
  ping/tracert box still runs that row. What Enter may run is decided **at press time, from what holds
  focus window-wide** (`ToolkitActivation.EnterTarget`, fed by the view's `FocusProbe`): a focused row
  body runs that row, nothing focused runs the selection, and **focus anywhere else keeps the key** — a
  pin, the toolbar's Refresh, a nav item. Tracking focus from the page's own events was tried first and
  missed the shell's controls entirely, so Enter on a focused toolbar button ran the selected row. Two
  more rules: **selection follows keyboard focus** (Tab onto a body selects it), and **a selection the
  filter hides is dropped**. A universal-search result **selects and flashes** its row but never runs
  it; the search hands over the entry itself, so a custom row sharing a catalog row's label is the one
  selected, and a row no longer on the page clears the selection. The **play button swallows the second
  press of a double click** (`ToolkitActivation.IsRepeatPress`), since a quick launch can finish before
  the second click and would otherwise run twice. Play and the Explorer icon share the first slot of
  the action cluster, held open on every row so badges line up even in My Commands, where kinds mix.
- **The safety invariants.** The built-in table used to be an allow-list, and the Toolkit had no
  free-form entry at all. That changed when users gained the ability to author their own commands
  (`ToolkitCommand` + the "+ Add command" form). What was actually load-bearing is kept, and **these four
  are the rules — do not weaken them**:
  1. **Arguments always reach the OS as a list.** `ToolkitAction.Arguments` is an `IReadOnlyList<string>`
     passed to `ProcessStartInfo.ArgumentList`; nothing is ever joined into a command line, and `Capture`
     keeps `UseShellExecute = false`. There is no `cmd /c` anywhere. `ToolkitArgumentParser` splits the
     user's typed string, so `&`, `|`, `>` and `$(…)` reach the program as literal text — no shell exists
     to interpret them. `ToolkitAction.CommandLine` is display-only and nothing is ever run from it.
  2. **Elevation is catalog-only.** `ToolkitCommandType` (the form's types: `FolderPath`, `Launch`,
     `Capture`, `Url`) has **no elevated member**, so no form input can produce a row that raises UAC.
     `sfc /scannow` remains the one elevated entry on Windows, and the Linux table has none at all.
     Elevation is its own `ToolkitActionKind` (not a flag) because Windows refuses to redirect a `runas`
     process's streams, so "elevated *and* captured" is not expressible. Both halves are asserted per
     catalog, and `ToolkitCatalogInvariants` asks every table that only a console command may elevate.
  3. **`OpenUrl` is https-only**, refused in `ToolkitRunner.RunAsync` regardless of where the action was
     authored — which covers user URLs for free. `ToolkitCommandValidator` says the same thing earlier, in
     the form, where it is still fixable.
  4. **Nothing persisted ever runs on its own.** A stored command becomes a row; a row runs only when it is
     deliberately activated — a double click, Enter on the selected or focused row, or its play button.
     A single click and a search result only select it. The Execution Log's `$` line prints the
     resolved target and arguments, so a row whose label disagrees with what it runs is visible the
     moment it fires.
- **Deleting the command open in the edit form closes the form.** Saving would otherwise find no row to
  replace (`UpdateCommand` returns quietly) and the edit would vanish. `RemoveCommand` calls
  `Form.CancelIfEditing`; deleting a different row leaves the form open.

  Accepted, documented residual risk: `settings.json` can now put a mislabelled runnable row on the page if
  it is tampered with. That is not an escalation — anything able to write `%AppData%\DashDetective` can
  already write `shell:startup` — and it cannot fire without a deliberate activation.
- **Catalog:** four authored categories — Folders, System Tools, Diagnostics (parameterised ping/tracert
  and the elevated `sfc /scannow`) and Docs & Links — plus **My Commands** (`ToolkitCategory.Custom`),
  which holds what the user authored. Adding a *built-in* row means editing that platform's table and
  nothing else. What everything downstream reads is `ToolkitViewModel.AllEntries` (catalog + custom),
  **not** the catalog — filter, grouping, pins and the search provider all go through it.
- **The command set is per-platform; the copy is not.** `IToolkitCatalog.ForCurrentPlatform()` resolves
  `WindowsToolkitCatalog`, `LinuxToolkitCatalog` or the empty `UnsupportedToolkitCatalog`; `ToolkitCatalog`
  kept `Categories`/`HeaderFor`/`LabelFor`, which read identically everywhere and are reached statically
  by `ToolkitEntry.BadgeLabel`, `ToolkitGroup` and `ToolkitFilter`. `ToolkitViewModel` takes the catalog
  through an internal ctor (`FileExplorerViewModel`'s shape); the shell still builds it with `new()`.
  **The catalogs are singletons on purpose** — `IsPinned` is live state on the rows, so a fresh list per
  call would give each reader its own unpinned copy.
- **The Linux table is not a translation of the Windows one.** Folders are `~`, `~/.config`,
  `~/.local/share`, `~/.config/autostart`, `/etc`, `/var/log`, `/tmp`; tools are GNOME's; diagnostics are
  coreutils, iproute2 and systemd. Three decisions worth not re-litigating: **no row elevates** (`Elevated`
  means the `runas` verb, and `pkexec` is a later milestone's), **`dmesg` is deliberately absent** because
  Ubuntu and Debian set `kernel.dmesg_restrict` and a non-root run only ever prints a permission error
  (`journalctl -k` is the row that works), and **`ping` carries `-c 4`** because Linux ping runs until
  interrupted and would otherwise end at the timeout on every run. A program that is not installed is a
  **run-time** answer — filtering the table at startup would mean shelling out once per row before the
  page could draw.
- **Catalog rules are asserted against every table at once.** `ToolkitCatalogInvariants` is an abstract
  class with one subclass per catalog, so a rule added there is asked of all of them **and runs on both CI
  legs** — the tables are string literals, so nothing about them needs a Linux host to check. Only what is
  genuinely one platform's stays in its own class (each table's elevated row pinned by name, the
  "administrator" wording, `dmesg`'s absence). A catalog test that branched on `OperatingSystem.IsLinux()`
  would leave the other table unchecked wherever it ran; there is exactly one such branch in the feature,
  in `ToolkitCatalogSeamTests`, and it only maps host → catalog type.
- **Elevation is one authored row per table** (`sfc /scannow`, `fwupdmgr refresh`) and reaches the OS
  through a different mechanism on each: the `runas` verb on Windows, `pkexec` as the launched program on
  Linux. **A declined prompt is worded on Windows and silent on Linux, deliberately.** `runas` fails
  synchronously inside `Process.Start`, so `ToolkitRunner` can catch `ERROR_CANCELLED`; `pkexec` reports
  refusal as exit 126 only after the launch returns. Waiting for it would hold `sfc /scannow`'s log entry
  open for the many minutes it runs, and 126 is indistinguishable from the program's own exit code — so
  the launcher does not wait, and the Linux side loses only the wording.
- **User-authored commands.** `ToolkitCommand` is what the user typed; `ToolkitCommandFactory` turns it
  into an ordinary `ToolkitEntry` through the catalog's own `ToolkitAction` factories, so `ToolkitRunner`
  cannot tell a user's row from an authored one and there is no second execution path to keep safe. The
  *typed* payload is what persists (via `ToolkitCommandCodec` into `AppSettings.CustomCommands`, `ToolkitPins`'
  encoding one level deeper: `0x1E` between records, `0x1F` between fields, enums by name) — so the edit
  form re-fills with the user's own words rather than something reconstructed from an action. Commands load
  **before** pins in `ApplySettings`, or a pin naming one finds nothing.
- **A custom command can appear twice.** It is always in My Commands, and additionally in the category the
  user labelled it with (`ToolkitEntry.SecondaryCategory`) — the one case where a command deliberately owns
  two rows. `ToolkitFilter.Matches` therefore accepts *either* of its categories, and picking a chip
  collapses it back to the one section asked for. Two consequences: `RebuildGroups` counts **distinct rows**
  for the count label, and `ToolkitView.FindRows` flashes **every** row carrying a revealed command rather
  than the first. Pinning still lifts rather than copies, so a pinned labelled row leaves both sections.
- The Execution Log **exports** in the same five formats as the system report (`DiagnosticsFormats.Offered`,
  never a second list) through the shared `FileSave` dialog. **Text is still the `BuildLogText` transcript**,
  untouched, because users rely on its layout; every other format renders `ToolkitLogExport.BuildReport` —
  a `DiagnosticsReport` with one "Run n" section per stanza and Started / Command / Output rows — through
  the shared renderers, and `ToolkitViewModel.BuildLog(format)` is the one place that choice is made.
  Stanzas keep the order they are shown in — newest first — so the file reads as what was on screen. The
  Markdown renderer turns a newline into `<br>` so multi-line output stays inside its table cell. No exit
  code row: a `ToolkitLogEntry` does not carry one. Known limits: Markdown does not escape `&` or `\`
  (doing so would change the system report's existing output), so output holding `&amp;` or a trailing
  backslash can render differently from how it was written.
- **Pinned favourites** persist through `AppSettings.PinnedCommands`, encoded by `ToolkitPins` as one
  opaque string (the `RecentSearches` pattern, ASCII record separator). Pins are stored **by command
  text, not by index**, so a list that gains or loses a row between sessions cannot silently re-point
  them; a pin naming a command that no longer exists is dropped when applied. Storing by live text is
  also why renaming a custom command keeps its pin without any identity field: `EncodePins` reads current
  state, so the next persist writes the new title. A pinned row is **lifted** into the Pinned section, not
  copied there — it is the one row the user asked to be able to find in a fixed place. The chip and search
  term still apply to pinned rows. Note `IsPinned` lives on the catalog's shared entries (there is
  exactly one Toolkit page, so they *are* its rows, and that is why each catalog is a singleton) — tests
  that touch pins must reset them rather than assume a clean slate.
- **Docs & Links rows are labelled by title, not URL** (a Learn URL ellipsizes to nothing in the row's
  mono label); the URL still reaches the Execution Log through `ToolkitAction.CommandLine`, so what was
  opened is on the record. Every URL was **fetched and confirmed live** when authored — one candidate
  (`troubleshoot/.../use-system-file-checker-tool`) was a 404 and was replaced by the
  `windows-commands/sfc` reference. A test pins that every link is `https://`, since the runner refuses
  anything else and a non-https row could only ever be a dead button.
- **`sfc /scannow` is the only row that elevates**, and `ToolkitCatalogTests` pins that set **by name** —
  adding another must be a deliberate edit to that test, not something that slips in. It is `Elevated`
  rather than `Capture` for two independent reasons: Windows will not redirect a `runas` process's
  streams, and sfc runs for many minutes, which a captured command's timeout would cut short. The row
  carries an amber shield (fixed colour, like the kind badges) **and** says "needs administrator" in its
  description, because the shield is invisible to anyone reaching the row through universal search.
- **`ping`/`tracert` carry the only user input in the app**, and `ToolkitHostValidator` is the only place
  it is checked. Injection is already impossible (the value becomes one `ArgumentList` element), so the
  validator's real job is that **an accepted value cannot be a flag** — a DNS label may not begin with a
  hyphen, so `-t` and friends are refused. The box is seeded with the primary adapter's gateway via
  `ToolkitDefaults`, off the UI thread and **never over a value already typed**. The lookup itself now
  lives in `NetworkGateway` (`src/Services/Network`), shared with the Network tab's ping panel; what stays
  in `ToolkitDefaults` is only this table's answer to "no gateway", which is the `8.8.8.8` literal — a
  `ping <host>` row with an empty box would be a dead button. The Network tab answers it the other way. The log's `$` line shows `ToolkitAction.CommandLine` — the resolved target plus
  arguments — not the row's label, so a placeholder (`ping <host>`) and any flags the label omits
  (`tracert -h 20`) are both visible in the transcript.
- **The page has no separate busy flag, on purpose.** Refusing concurrent runs makes the generated
  command report `CanExecute` false while one is in flight, which disables every play button by
  itself; the row bodies stay enabled (selecting is harmless) and dim off `RunCommand.IsRunning`. The
  stanza is written to the log *before* the command runs and replaced **in place** on completion
  (reference equality, so a log cleared mid-run drops the result rather than resurrecting it), and it
  keeps the time the command **started** — stamping it on completion would put a 90 s `systeminfo` a
  minute and a half away from the activation that caused it.
- **A running captured command can be cancelled.** Its in-flight stanza shows a **Cancel** button
  (`CancelRunCommand`, available only while `IsCapturing`), and nothing else on the page is added or
  disabled: this is not a busy flag. **Only a captured command is cancellable** — a launch returns at
  once and an elevated one is deliberately not waited on, so their stanzas never show it. Cancelling
  **kills the process tree** (`Kill(entireProcessTree: true)`), not just the wait, and does it from the
  token's own callback so it is synchronous. The stanza is replaced in place like any completion, keeps
  what the command had printed and its start time, and ends with `Cancelled after 3.2 s — the command was
  stopped.` Three decisions not to undo: **cancel and timeout share one linked token but stay distinct
  outcomes** (`ProcessCapture.Cancelled` vs `TimedOut`, and the user's cancel wins a tie), so a timeout is
  never reported as the user's doing; the **streams are still drained without the token**, which is how the
  partial output survives; and **navigating away does not cancel** — the run lands in the log as it always
  has. The one exception is shutdown: `ToolkitViewModel` is `IDisposable` solely so
  `MainWindowViewModel.Dispose` cancels a run in flight and leaves no orphaned child. `Esc` is not bound to
  Cancel; it still only clears the filter. `Run` and `OpenExternally` have separate concurrency gates, so
  a launch can start while a capture runs: only a cancellable run takes the cancel source and the
  `IsCapturing` flag (and clears them only if still its own), and a result finds its stanza by reference
  rather than assuming it is still the top one. A launcher that ignores its token cannot be stopped from here, and
  the page then simply waits for the process as before.
- System Tools rows are launched by their **bare command** (`services.msc`, `ncpa.cpl`, `regedit`), not a
  resolved path: `%windir%` and `%windir%\System32` are both on PATH, so ShellExecute finds them exactly
  as typing them into Run does. `.msc` opens through `mmc.exe`; `.cpl` has no explicit default verb, so
  ShellExecute takes the first — `cplopen` → `control.exe` — which is why the launch must **not** set a
  Verb unless it is deliberately elevating.
- The per-row **copy button is live**: it copies `ToolkitViewModel.CopyTextFor` — the same resolved
  command line the log would record — so a paste into a terminal does what running the row does, and a
  documentation row yields its URL rather than its title. A refused or half-filled host box is left off
  altogether rather than pasted as a dangling argument. It lives in the view code-behind because the
  clipboard is reached through the window's `TopLevel`, as `SettingsView.OnCopyDiagnosticsClick` is;
  `SetTextAsync` needs `using Avalonia.Input.Platform`. Success flashes the glyph accent for a second
  (the click needs an answer, and the log is for what *ran*).
- Self-scrolling (`ISelfScrollingPage`) so the log panel stays pinned while the list scrolls; the
  comp's `position:sticky` has no Avalonia equivalent. Wired to `IShortcutTarget` (`ShortcutScope.Toolkit`,
  `/` focuses the filter, `Esc` clears it, `Enter` activates the selection) and to universal search via `ToolkitSearchProvider` — see the
  reveal gotcha in the *Universal search* write-up in the Appendix. Not `IRefreshablePage` /
  `ILiveSamplingPage`: the page has nothing live to sample or re-read.
- **Row hover carries no brush transition** — instant, like File Explorer's `fileRow` and Performance's
  `resCard`. A transition on the hover-bearing element animates the hover itself, so scrolling the list
  under a stationary pointer smears the highlight across every row it passes. The search-reveal fade
  therefore lives on its own `revealFlash` layer behind the row content, which owns the transition and
  has no `:pointerover` rule — the same split `SettingsView.settingRow` gets for free by having no hover
  state at all. That is also why the row's inset is a `Margin` on the inner grid rather than `Padding` on
  the row border: the tint has to span the whole row. **Do not merge the two back together.**
- Two layout decisions were made **against** the comp, both after seeing them fail on screen at the
  window's 920px minimum, and both should be left alone: the **filter bar wraps** (box + five chips
  overflow the content area, and the last chip was unreachable), and the **kind badge sits in its own
  row column** rather than inline after the command (two `Auto` columns do not shrink, so a long
  command clipped at the card edge and shouldered the badge out of view).

## Keyboard shortcuts

- **Keyboard shortcuts** — **fully live**, built in phases. A data-driven shortcut layer:
  `src/Shared/Shortcuts` holds the model (`ShortcutCatalog`, `ShortcutId`, `ShortcutScope`, `Shortcut`,
  `ShortcutGroup`, `IShortcutTarget`) and `src/Shell/Shortcuts` the listener (`ShellShortcutHandler`,
  `KeyboardFocus`). **`ShortcutCatalog` is the shipped default table, and `ShortcutBindings` is what is
  actually in force** — the defaults with the user's rebinds applied. One `ShortcutBindings` instance is
  shared by the key handler, Help, universal search and the Settings page, so all four describe and act
  on the same thing and cannot drift. Resolution and Help grouping live on the instance; the catalog
  keeps the pure table-taking helpers, so there is no second copy of either. Dispatch is
  a priority chain on `MainWindowViewModel.HandleShortcut` (open modal → current page via
  `IShortcutTarget` → global), and a handler reports whether it acted so an inapplicable key falls
  through. Resolution is **scope-aware**: a gesture may mean different things on different tabs
  (`Alt+↑` sorts on Processes, climbs a folder on File Explorer). **`Esc` has exactly one owner** — the
  chain, not individual controls. See *Keyboard shortcuts* in `docs/ARCHITECTURE.md`.
- **A tab binding shadows a global one on the same gesture, with one opt-in exception.** A global entry
  marked `CatchesFallThrough` is offered second: `Resolve` returns the tab's match and then it, and the
  listener runs the first that acts. Only page `Back` sets the flag, so File Explorer's `Alt+←` steps back
  a folder and, at the start of the folder trail, goes back a page (see *Navigation bar*). The flag is
  opt-in rather than a general rule so rebinding keeps the old shadowing: a user who moves another global
  action onto a tab's gesture (Delete, Backspace, `Ctrl+←`) still finds the tab's binding ends the press
  even when it declines. The flag survives a rebind, so Back moved onto a tab's gesture still catches what
  that tab declines. `Back` is `AllowInTextInput: false` like the folder binding, or `Alt+←` in the path
  box would skip the guarded folder binding and leave the page mid-edit.
- **One `ShortcutId` may be bound in several scopes.** `/` → `FocusFilter` serves both the Processes
  filter and the Toolkit filter: the shell offers a resolved id to whichever page is current, so a new
  tab reuses the existing action rather than minting a near-duplicate id per tab. The catalog invariant
  is therefore "neither an action **nor** a gesture bound twice **within one scope**", which is what
  `ShortcutCatalogTests` pins.
- **Every shortcut is rebindable**, from the Keyboard card on the Settings page. A row arms a
  `ShortcutCaptureBox`, which swallows the next press and offers it to the view model; the rebind
  **replaces all of a shortcut's default gestures**, so rebinding Refresh leaves neither F5 nor Ctrl+R
  firing it. Rebinds persist as one opaque string (`ShortcutOverrideCodec`, ids and keys **by name** so
  reordering an enum cannot silently rebind a keyboard), and a per-row reset and a card-level
  "Restore default shortcuts" put them back.
- **The shell must stand down while a capture is armed.** Its listener is a tunnelling handler on the
  window, so it sees the press *before* the capture box does — without this, arming a box and pressing
  Ctrl+1 would navigate away instead of capturing. `SettingsViewModel.IsCapturingShortcut` is what
  `HandleShortcut` checks first, returning false so the key continues down to the box.
- **A capture always has a way out that writes nothing** (work item 55). `Esc` stands it down, and so
  does a **Cancel ×** shown beside the box only while it is armed — a click on empty page takes no
  focus, so `LostFocus` never fired and a mouse user was stuck until they assigned something. The
  button is **not focusable**: pressing it would otherwise move focus off the box first, which stands
  the capture down through `LostFocus` and hides the button mid-click. Either path skips
  `GestureCaptured`, so nothing reaches `ShortcutOverrides`, and the box reverts to the current keys.
  `Esc` cancels whatever modifiers are held with it, so it can never itself be bound (`CaptureKeys`).
- **A clash is refused, not silently accepted**, and only **within one scope**. Cross-scope duplicates
  stay legal because they already are (`Alt+↑` on Processes and File Explorer), since only one tab is
  ever current. The capture box reports the conflict inline, naming the action that already holds the
  gesture.
- **The digit jumps run `Ctrl+1 … Ctrl+9`** (nine tabs). `ShortcutId.NavigateTab1..9` must stay
  contiguous — `MainWindowViewModel.HandleGlobal` maps them to nav positions by subtracting
  `NavigateTab1`, and its range guard names the last one, so a tenth tab means touching the enum, the
  catalog, that guard, and the Help copy in both `ShortcutCatalog` and `HelpContent`.
- Three features were built alongside it because the requested shortcuts had nothing to bind to: the
  **Processes filter box** (name/PID, with `ProcessFilter` as a testable static), **File Explorer
  back/forward history** (`NavigationHistory` plus back/forward/up buttons by the breadcrumb), and the
  **File Explorer editable address bar** (`Ctrl+L`, breadcrumb ⇄ path box).
- Also added: the shared **`TextBox.flat`** style (Fluent's focus state was painting a solid block and
  an accent underline over the search/filter/path field chrome).
- Deliberately **not** bound: `Space` for the Live pill (it activates whatever button has focus),
  `PageUp`/`PageDown` for Network paging (they stay as the connections list's scroll gesture), and
  `Tab` — accepting a ghosted completion is owned by the field showing one (`GhostCompletionBox`),
  because only the focused control knows whether there is a suggestion to accept, and Tab must go on
  moving focus everywhere else.
- **Superseded by universal search:** `Ctrl+F` is now the global search gesture on every tab, and `/`
  is the tab-local one — it focuses the Processes filter, the Toolkit command filter and the File
  Explorer address bar. All three `/` bindings are `AllowInTextInput: false`, which also fixed a bug where the key was consumed before
  reaching the box it had just focused, so a `/` could never be typed into it.

## Help

- **Help** — **fully live**. A modal overlay (`F1` / `Ctrl+/` / the nav bar's button), **not a page**:
  no `NavItem`, no `ViewLocator` entry, so it can sit above every surface including the nav bar and
  needs no slot in the `Ctrl+1 … Ctrl+9` numbering.
- **Modal for the keyboard as well as the pointer**, on the same rules as the accent picker. The shortcut
  chain swallows every shortcut while it is open, Esc closes it, and **Enter falls through** so a focused
  button presses. Tab cycles inside the card; the × takes focus on open, and closing hands focus back to
  whatever held it, ring included, or clears it if that is gone. **The keyboard half is not cosmetic:**
  without it, Tab walked out to the page behind the scrim, a Settings control could open the accent
  picker on top of Help, and Esc then closed the hidden Help first. A click on empty space inside the card
  leaves it open, because an empty spot reports the card itself as the source, and that counts as inside.
- **Two kinds of content, one of them generated.** The keyboard table is built from
  `ShortcutBindings.HelpGroups` — the same object the key handler resolves against — so it lists the
  keys currently bound, rebinds included, and cannot describe a binding that is not live. Everything
  else is curated copy in `HelpContent`, a static table with no UI dependency, pinned by
  `HelpContentTests` for trimming, punctuation, and key uniqueness.
- **Tabs: Overview · Getting started · Tips · Shortcuts.** Overview is a **filter, not a section** — it
  turns every section's visibility flag on, so each section is written once and there is no all-in-one
  view that can drift from the parts. `Open()` resets to Overview: asking for Help is asking for
  everything it knows, not for wherever the last visit left off. The strip reuses the shared
  `segments`/`seg` styles rather than a `TabControl`, of which the app has none.
- **Searchable, and it lands on the sentence.** `HelpSearchProvider` scores the tour and the tips, and
  a picked result opens Help on that topic's own tab and flashes the row — the same seam Settings uses,
  finding the row by the key in its `Tag` rather than a name-to-control switch. Untitled tips are
  scored against the body alone: handing `ScoreBest` a null title would spend a field penalty on it and
  rank every tip below the tour. The shortcut table is deliberately **not** indexed here, since
  `ShortcutSearchProvider` already covers it and a binding listed twice under two tags only crowds the
  dropdown.
- **The card fits its window.** Both modals share `Border.modalCard` (centered, a 24 margin on every side)
  and set only a `MaxWidth` / `MaxHeight`: Help's are 660 and 640, with `HorizontalAlignment="Stretch"` so
  it fills up to 660 in a roomy window. **Never a fixed `Width`.** Help's was 660, so below ~708 wide the
  card overflowed the window, and with no margin a short window left it taller than itself: the end of the
  body was cut off and unreachable, which read as the dialog being stuck after a resize. The body is the
  `*` row, so it is what shrinks and scrolls while the header and tabs stay. The scrim is a stretched
  `Border` in the shell's `Panel`, inside the `ScaleHost`, so nothing in the layer holds a size and the
  card recenters on maximize, restore and edge drags. `ModalCardTests` pins the class and the missing Width.
- **Body lines space by adding, not by fixing** (work item 99). The copy set `LineHeight` 21 and 19, and
  at 150 % text the body font is 21px in a 19px line box, so wrapped lines overlapped. It now adds
  `LineSpacing` (3.5 and 2) to the font's own line box, which grows with the text, and keeps 100 % where
  it was. `TextScaleTests.NoViewAuthorsALineHeightLiteral` keeps a fixed line height out of every view.
- **The key column fits its widest chip** (work item 147). It was a fixed 150, and from about 120 % text
  "Backspace / Alt+Up" spilled into the description. It is now `Auto` in one `SharedSizeGroup` scoped to
  the whole table, so it fits the widest chip at any text size and every group's descriptions still start
  on one line. A rebind that produces a longer chip widens it the same way.

## Storage

- **Storage** — **fully live**, built in phases. A read-only drives/health view per
  the design comp: a top row of **drive summary cards** (name + health pill, model, usage bar, used/free,
  and live **Read / Write / Temp**) over a bottom row of a **Partitions** table (Vol · Label · File System
  · Capacity · Free) and a **Disk Activity (C:)** card (amber area chart + Active time / Avg response /
  Queue). Self-contained tab under `src/Tabs/Storage/` (`StorageView` + `StorageViewModel`), **page-
  scrolling like Network** (not `ISelfScrollingPage`), reusing `Border Classes="panel"`, the shared
  `Sparkline` (on the `ChartStorage` series key), and the built-in `ProgressBar` for the usage bars.
  Live sources: the drive cards from `PhysicalDiskProvider` + `StorageComposer` + `VolumeProvider`; the
  Disk Activity chart + Active time / Avg response / **Queue** readouts from the same page-local
  `IPhysicalDiskThroughputSampler`; per-disk **Read/Write** from the page-local
  `IPhysicalDiskThroughputSampler` (its own 1 Hz timer, deliberately not retimed by Settings); and each NVMe
  card's **Temp** from `DiskTemperatureProvider` (non-admin `IOCTL_STORAGE_QUERY_PROPERTY` health-log read,
  refreshed on a slow ~15 s sub-cadence of the throughput timer). Wired to `IRefreshablePage` /
  `ILiveSamplingPage` / `IActivatablePage`. Non-NVMe drives show "—" for Temp; SATA/HDD/USB drive temperature stays deferred
  (needs admin or vendor SDKs). No new packages, no new shared controls. (**GPU** temperature is no longer
  deferred — it is live on the Performance tab via per-vendor SDKs; see the write-up in the Appendix.)
  Each drive card's header carries the **low-free-space alert bell** beside its health pill — one shared
  flag (`StorageViewModel.LowDiskSpaceAlert`, handed to every `DriveCard`), placed on the drive because
  the alert is about the usage bar beneath it. See *Settings → Alert bells*.
  The **Read / Write / Temp readouts stack label over value in a wrapping row** (work item 162): a
  side-by-side "Write 245.3 MB/s" needs more than a third of a 280px card even at 100 % text, so it ran into
  its neighbor long before text scale made it worse. Equal trimmed columns were tried first and rejected:
  at 200 % a third of the card cut a rate to its first digits. A reading that does not fit moves to the next
  line instead, so none is overlapped or cut.
  The **Partitions table follows text scale**: every cell and header trims with an ellipsis (cells carry
  their full text as a tooltip) over an 8px column gap, and two widths from `PartitionsTableLayout` follow
  the text scale, which the view reports through `TextScaleWatch`. The panel keeps a `MinWidth` of 440 and
  takes 440px times the scale as its `WidgetBoard.PackWidth`, which keeps Disk Activity on its own row at
  large text but **yields to a narrower page**: the page does not scroll sideways, so a scaled `MinWidth`
  cut Capacity and Free off with no way to reach them. The table's floor is 406px (440 less the panel's
  padding and border) times the scale, in a horizontal scroller (the Processes idiom), so a panel narrower
  than that scrolls the table inside itself. Columns never drop, since every column here is a fact about the
  volume. The view does not report the page width back: lowering a panel's `MinWidth` after a layout pass
  did not make the board pack again, so a narrowed window kept the old width.

## Hardware

*Shipped — branch `hardwareCardHeights`, 2026-10.*

**Each card is a nav bar section.** It carries `pageSection`, so the "On this page" list (see *Navigation
bar*) lists it under its automation name, and `revealFlash`, so a pick tints it. The cards are not
`WidgetPanel`s, and marking them is what keeps the page from being rebuilt as widgets.

**Cards in a row share one height, and no card owns a height.** The page is a `UniformFlowPanel`, which
already arranges every child at its row's height (the tallest card's). The cards used to opt out with
`VerticalAlignment="Top"`, so each drew at its own content height and a row's bottoms never lined up
(Processor beside Graphics, Storage Devices beside Memory). Two decisions inside it:

- **Alignment is the panel's job, not a height ladder.** A fixed height per card would clip the moment
  Text size grows — the `TextSize*` ladder is rewritten at runtime and a Dimensions token is not — while
  the row height tracks the tallest card's content at any text or interface size, and is the same arrange
  pass the drag preview uses. Do not put a `Height` on the card or restore `Top` alignment;
  `HardwareCardHeightTests` pins both.
- **The one token is a floor.** `HardwareCardMinHeight` (Dimensions.axaml) keeps a short card alone on its
  row (Sensors, or Storage Devices once the grid wraps) from looking stubby. It is a `MinHeight`, so a card
  still grows past it with its rows and with text size, and content stays top-aligned inside the stretched
  surface, the spare space falling at the bottom.

**On Linux a GPU is named by its product, and an empty row falls back to the part's datasheet.** The kernel
gives a graphics adapter's PCI ids and nothing more, so the Graphics card used to read
`NVIDIA nvidia (10de:2504)` and match nothing in the spec catalog. `PciIdDatabase` reads the system's own
`pci.ids` (the table `lspci` uses) and names the card by the bracketed product in its entry, `NVIDIA
GeForce RTX 3060 Lite Hash Rate` rather than `GA106 [GeForce RTX 3060 Lite Hash Rate]`, which the catalog
then matches. The chip codename is dropped because Windows names the same card without it; an entry with no
bracket, or with text after it, is used whole, and a product that already names its vendor ("Intel Arc
Graphics") is not prefixed twice. The Processor card's base clock, L3 and socket take the catalog's rated
value where the machine reports none, which is the ordinary case in a VM. Three decisions inside it:

- **The machine's reading always wins.** The datasheet fills only an empty row, never a reported one, or a
  down-binned or power-limited chip would show someone else's numbers. WMI's socket designation, the
  driver's VRAM and a live L3 read all keep their place. The same honesty applies to the name: where
  `pci.ids` lists several models under one device id ("Radeon RX 7700 XT / 7800 XT") the catalog is not
  consulted at all, since its token match would pick one of them.
- **Nothing is bundled.** `pci.ids` is read from the host (`hwdata`/`pciutils`), and a host without it keeps
  the name sysfs alone can compose. Only the two readers that display a name pay for the scan
  (`DrmCardFacts.ReadNamed`); the per-tick samplers keep the free walk, and `DrmCardFacts.Key` is untouched.
- **Linux's base clock is the rated base, never the turbo ceiling.** `CpuFacts.BaseClockMhz` reads intel_pstate's
  `base_frequency` (present only with HWP, Skylake and later), then ACPI CPPC's `nominal_freq` (where
  amd-pstate publishes its nominal frequency), then the model name's "@ 3.60GHz". `cpuinfo_max_freq` is not a
  source: under intel_pstate and amd-pstate it is the maximum turbo, so it read "5.3 / 5.3 GHz" and hid the
  datasheet's base. With none of the three the base is unknown and the catalog's rated base shows. The same
  figure feeds the Dashboard caption and the CPU card subtitles, which on Windows show WMI's
  `MaxClockSpeed`, also the base.

## Page lifecycle

*Shipped — branch `backgroundBehavior`, 2026-08.*

**Pages no longer run while nobody is looking at them, and the app no longer touches the network unasked.**
Three rules, and they are load-bearing — a page that breaks one is a regression, not a style choice:

1. **A page's timers are built STOPPED.** `SamplingGate` (live ∧ on-screen) starts them; the shell moves
   activation with navigation and with hide-to-tray. A constructor that calls `Start()` puts the page back
   to sampling from launch on a tab nobody opened.
2. **A deactivated page DROPS its `SystemMetricsService` subscriptions** (`MetricSubscriptions`). The feeds
   are ref-counted, so a page that stays subscribed and merely ignores its callbacks still pays for them.
   The service's own alert watcher follows the same rule, behind `AlertsEnabled`.
3. **Nothing reaches the network on its own.** The Network tab's ping is opt-in and defaults to the
   machine's own gateway; its DNS lookup runs only when asked. Neither may move back into a constructor.

**Refresh still works while paused**, without breaking rule 2. `SystemMetricsService.RefreshAll` samples
every feed, even one with no subscribers, and a paused page takes that sample through
`MetricSubscriptions.Replay`. Replay attaches and releases at once, so the page updates once and holds no
feed open afterward. The service is paused, so the brief attach starts no timer.

What stays in constructors is the **one-shot** loads, because the shell's exported report and universal
search read them from pages the user may never open (`LoadAdaptersAsync`, the Processes list load, the
hardware/inventory loads). Measured on the development machine: ~3 % of one core on a visible sampling tab
→ ~0.2 % once another tab is selected, and 4.7 % → ~0.8 % hidden in the tray. The residue is the shell's
own 1 Hz clock timer, which is not gated.

Closing the window also **says so once** — see `/Shell/TrayNotice` in *Folder Structure*.

## Wheel scrolling

*Shipped — branch `fixScrollLength`, 2026-09.*

**A wheel notch moves what the OS asks for, not Avalonia's fixed 50 px.** `ScrollContentPresenter`
hardcodes its step (`isLogical ? scrollable.ScrollSize.Height : 50`) and offers no property for it, so
every surface moved 50 px per notch whatever Windows was set to — against Explorer's 88 px on the same
machine and the same wheel, a little over half, which is what "scrolling doesn't scroll far enough" was.
`WheelStep` turns the OS's lines-per-notch setting into a distance and `WheelScrolling` applies it,
attached to every `ScrollViewer` by the app-level style in `SharedStyles.axaml` so the scrollers inside
`ListBox`, `TreeView` and `WidgetTable` templates follow it as well as the ones views author. At the
default 3 lines a notch now moves 90 px — measured on the page host, the virtualized Processes list and a
nested panel list alike.

Three decisions inside it:

- **It extends the toolkit's scroll rather than replacing it.** The presenter's handler is a class handler
  on a descendant, so it always runs first and cannot be preempted. Recording the offset as the event
  tunnels down and finishing the movement from there on the way back up leaves scroll chaining, the choice
  of which nested surface acts, and the clamping to the toolkit. **A surface the toolkit did not move is
  left alone** — that is what an inner list at its end looks like, and stepping it anyway would break the
  hand-off. Verified: the Network Adapters list steps 90 px to its end, then the page takes over at 90 px.
- **A line is 30 px, not a line of text.** It is the app's table row, and about what Explorer steps by
  (measured 29 px), so a notch here covers what a notch covers there. A text line would have landed at
  ~56 px and left the complaint standing.
- **The OS's edge values are honored, not filtered out.** `-1` is "one screen at a time" and moves a
  viewport less one line of overlap; `0` is "do not scroll" and moves nothing. Any other negative reads as
  an unreadable setting and takes the default 3 — a frozen wheel is the one outcome that looks like a
  broken app.

The setting is read per notch behind `IWheelScrollLines`, not cached: the Mouse control panel can change it
under a running app. Linux keeps the value in each desktop environment's own store, so there is nothing
single to read and no Linux arm — it takes `Unsupported*` and the default.

## Tooltip tracking

*Shipped — branch `tooltipFollowsCursor`, 2026-11.*

**An open tooltip follows the cursor while the pointer stays over its owner.** Avalonia places a tip at the pointer once, when it opens, and leaves it there. On a large owner — a Dashboard stat card or chart — the tip then sat where the pointer entered while the pointer moved on, which read as a tip that would not dismiss. `ToolTipTracking`, attached to every top level by the app-level style in `SharedStyles.axaml`, re-places the open tip on each move over its owner.

Four decisions inside it:

- **Dismissal stays the framework's.** Avalonia already closes a tip when the pointer moves off its owner, and re-checks the control under a still pointer after a layout or scroll change. An app-side dismissal guard was written once and reverted as redundant; this adds tracking only.
- **The tip is re-placed by changing its owner's offset.** Avalonia re-reads the pointer whenever an open tip's `HorizontalOffset`/`VerticalOffset` changes, and offers no other public way to move one, so each move toggles the offset by a sub-pixel `Nudge`. The owner's own offsets are kept and restored exactly when the tip closes.
- **A move that lands on the tip still counts.** A quick downward move can put the pointer on the tip, whose own window then takes the moves. The tip is shifted by the pointer's distance from where it was anchored; the pointer is not re-checked against the owner there, and if it has left, the framework closes the tip on the next move.
- **Every tooltip follows, not only the widgets'.** The bug was reported on the Dashboard, but a tip pinned where the pointer entered is the same defect on any owner. A tip placed against its owner rather than the pointer (`ToolTip.Placement` other than `Pointer`) is left where it is.

Reduce motion does not change it: following the pointer is a direct response to input, not an animation, and re-placing an open tip does not re-run its fade.

**Verify by owner, not by pixels.** Several owners share one tip text, so a correct hand-off between two of them looks the same as a tip that never moved. The tip is its own top-level window on Windows: enumerate the app's windows, and compare the tip window's handle (one per opening) and its text through UI Automation.

## Widget system

*Shipped — branch `widgitUpdates`, 2026-08.*

**A widget is a `WidgetPanel`, and a page's widgets are children of one `WidgetBoard`.** Nineteen
widgets across seven tabs were hand-rolled `Border Classes="panel"` + `StackPanel` + `panelTitle`; that
shape now exists once. Six rules, all load-bearing:

1. **A titled panel is a `WidgetPanel`.** `Title`, `Subtitle`, `HeaderLead` (content against the title),
   `HeaderContent` (content at the far end), `WidgetId` as `{page}.{slug}`. A surviving
   `Border Classes="panel"` is a *surface* — a pane, the Help modal, a drive card — not a widget.
   `HeaderLead` and `HeaderContent` each drop to their own line, at up to the full width, when they do not
   fit; on one line the content stays at the far end. Only something wider than a whole line trims, with an
   ellipsis. The title and subtitle carry a tooltip, and **text placed in either slot must
   carry its own `TextTrimming` and a tooltip of the full text** (Performance's Spec, the Dashboard's
   adapter name, Network's connection summary) — a bare `TextBlock` is cut at the edge with no ellipsis.
   It can also **fold shut from a header chevron or a double-click of the heading**, opt-in by handing it
   a `WidgetCollapse`; the Settings page is the only caller today. The chevron's hit target is the
   Processes table's `Button.chev` idiom — stretched, bleeding over the panel's padding with a *negative*
   margin, since `Button.bare` zeroes `MinHeight` and a `MinHeight` instead would make every folding card
   taller. The double-tap is gated on the same store and refuses a tap that started on a control of its
   own (`Reorder.OwnsItsOwnGesture`, shared with the drag's blocked-control walk): on the chevron the two
   Clicks have already toggled twice, and a third would land inverted. Three decisions inside it: **the store is the opt-in**, not a second
   flag, so a page cannot offer the affordance without giving the state somewhere to live — and somewhere
   the page itself can reach, which is what lets a search jump reopen a folded card. **Folding hides the
   body, never the panel**, because hiding the panel would drop it out of `CollectVisible` and change what
   a drop index means. And the state is saved **by widget id, never by index**, for the same reason the
   order is.
2. **A page's widgets go in one `WidgetBoard`, never fixed rows.** The board packs rows to fit and caps
   each widget with `WidgetBoard.MaxSlotWidth`, so a wide window buys another column rather than a wider
   widget. `MaxSlotWidth` is attached to the board, not the child's own `MaxWidth`, because Avalonia
   clamps a stretched child and then *centres* it. A widget's `MinWidth` is a hard floor, even past the
   page's edge, so keep it one every window can hold; room that should grow with text size and still yield
   to a narrow page is `WidgetBoard.PackWidth`, which the board reads as the slot's minimum, capped at its
   own width.
3. **Order is dragged by the header and persisted by widget id**, never by index. `WidgetOrders.Resolve`
   drops ids a page no longer has and keeps a newly added widget at its declared position. A strip of
   cards is dragged by the card instead — see *Drag to reorder* below.
4. **The board must never touch `Panel.Children`.** Reorder is an arrange-time permutation over its own
   index list; mutating `Children` mid-layout is re-entrant and detaches a live `Sparkline` from its feed.
5. **A tunneling input handler must only undo what it started.** `WidgetBoard.OnPointerUp` once released
   the pointer capture on *any* release, which stripped the capture a button took on its own press —
   every button on Dashboard, Network and Storage was dead for three phases, with build, tests and
   screenshots all clean. Only a drag that actually took the capture may release it.
6. **A reorderable panel arranges every child on whole device pixels** (work item 89). Avalonia's
   arrange rounds a child's origin to the nearest pixel and its size *up*, separately, so a slot with
   fractional edges could end one pixel past its panel — and the nearest clipping ancestor (a
   `UserControl`, an `ItemsControl`, `WidgetPanel` itself, all of which clip to their bounds by
   default) cut off the card's right border and the bottom of its top-right corner. It showed at 125 %
   display scale and High contrast, on roughly two window widths in three. `ReorderablePanel.Placed`
   now snaps both edges of every slot through `PixelSnap` with the framework's own layout scale, so its
   rounding is a no-op, and both panels measure at the snapped width they will arrange at. Three
   decisions: the edges round **half up**, not to even, so a span moved by whole pixels keeps its
   length; a span that would snap under its child's `MinWidth` grows to it **away from the panel's
   edge**, since the arrange would otherwise center the overflow across both sides, and that minimum is
   counted in pixels **the framework's way** (truncated to 8 digits, then rounded up), or at a scale
   such as 110 % its clamp adds back the pixel the snap left out; and the length is kept a hair
   (1e-4 px) short, so the framework's round-up cannot add a pixel through a floating-point error,
   which at 110 % it does for about one width in a hundred. The snap is in local units, so inside a
   `ScaleHost` edges land on the layout grid rather than on device pixels; it still keeps every child
   inside its panel, which is what the clip needs.

**A widget held between two slots settles on one.** It used to flicker on every page with a board,
worst on Network: the drop target was measured against the live slots, which include the preview, so
moving the widget shifted the slots under a still pointer, which flipped the target back, which shifted
them again. A narrow widget held over a wide one is over the wide one's slot in *both* orders, so there
was no stable answer at all. `DropTarget` (`src/Shared/Layout`) fixes it in the drag model, not with a
redraw delay, by two rules applied together:

- **The target is measured against the slots frozen when the drag began**, which nothing during the
  drag can move. The preview still re-packs live; only the question "which slot is this over" reads
  the snapshot. It is retaken only when the slot count changes mid-drag — a child hidden, shown or
  removed. A generator *adding* a child does not change it: the preview order never takes new ones in.
- **Hysteresis: the target changes only once the dragged box's center is 0.2 of the smaller slot past
  the boundary** (`DropTarget.Hysteresis`), on each axis. A fraction rather than a DIP margin, so it
  scales with the interface size. Any fraction under 1 leaves every slot reachable; a fifth swallows a
  hand's jitter while a swap still lands near the boundary the user sees. Straight down into the next
  row still works — it just has to be a fifth of a row into it.

**A known trade-off.** With unequal widths, the frozen slots no longer match the preview after the first
swap, so the drop hint can sit away from the dragged box: a narrow widget swapped past a wide one is drawn
over the wide one's new place while the hint marks its own. Rule 7's "where it already looks like it will
land" holds at drag start. Equal-width slots are unaffected, since their geometry does not change.

The keyboard path never asks a drop target anything: `TryMoveFocused` moves by one index, so it is
unchanged.

Also shipped on this branch: `WidgetTable` (header above a scrolling body, one gutter for both — Network
connections and Storage partitions only; File Explorer measures column drops off its own header width and
was deliberately left alone, and **Processes no longer drops columns at all** — see its own section below),
the collapsing toolbar search, the Ping console filling its widget and keeping as much scrollback as fits,
and `Dimensions.axaml`.

**The toolbar title outranks a widget title** (work item 43). The toolbar's page name was 15 SemiBold
and a widget's `panelTitle` 13.5 SemiBold, so a heading on the page could not be told from the shell's.
`TextBlock.shellTitle` (`TextSizeDisplay`, 18, **Bold**, `TextStrong`) now sits beside `panelTitle`
(unchanged, 13.5 SemiBold) in SharedStyles.axaml, so the gap is defined once, in size and weight both.
Three decisions:

- **Only the title carries the rank.** Both subtitles are `cardSub`; the toolbar's was already the same
  size and brush, now by class rather than by restated setters.
- **`panelTitle` did not move.** Changing it would restyle every widget in the app for a problem that
  sits in one place, the toolbar.
- **No tab heading was converted.** The survey found none drawn in the toolbar's look: Hardware's cards
  match `panelTitle`, and Storage's drive names and File Explorer's detail name sit at 14 SemiBold,
  4px and a weight under the new title. `HeaderHierarchyTests` keeps `shellTitle` out of
  `src/Tabs` and the toolbar free of local setters, which would outrank the class.

## Drag to reorder

*Shipped — branch `dragAndDropFix`, 2026-09.*

**Seven strips across six tabs reorder by dragging, and the affordance appears nowhere else.** The
gesture is one implementation — `ReorderDrag` (`src/Shared/Layout`) — over any panel that implements
`IReorderablePanel`. Two do: `WidgetBoard`, dragged by a widget's header, and `UniformFlowPanel`,
dragged by a card or by a marked grip.

| What | Handle | Saved under |
|---|---|---|
| Dashboard / Network / Storage widgets | the header | `dashboard`, `network`, `storage` |
| Dashboard stat cards | the card (its link, marked as the grip) | `dashboard.cards` — their own row only |
| Storage drive cards | the card | `storage` — the same order as the panels they move among |
| Hardware component cards | the card | `hardware` |
| Processes summary tiles | the tile | `processes.summary` |
| Performance device rail | a grip per row | `performance.resources` |
| Performance stat tiles | the tile | `performance.stats.{kind}` |

Settings and Toolkit do not reorder, and their headers no longer claim to. Eight rules, all
load-bearing:

1. **The drag cursor comes from the predicate that starts the drag**, never from a style. A style
   cannot tell whether a panel sits in a board, and the one that tried put a drag cursor on every
   `WidgetPanel` header in the app — including the nine on tabs with no board at all.
2. **A picked-up item is anchored to the pointer and frozen at its pickup size.** It used to be offset
   from its *previewed* slot, so the instant a reorder committed, the slot origin jumped and threw the
   item a whole column away from the cursor. The grip is held as a fraction of the item, so a slot
   that changes size cannot slide the item out from under the pointer either.
3. **Capture is taken on the first move past the threshold, not on the press.** A grip can sit inside
   a button — the Performance rail's rows are buttons — and a button captures on its own press, which
   takes the capture straight back off a drag that grabbed it early.
4. **A panel reorders its own index list, never `Children`.** Mutating `Children` is re-entrant
   mid-layout, detaches a live `Sparkline` from its feed, and under an `ItemsControl` fights the item
   generator. `ChildOrder` owns that list for both panels.
5. **A drop index counts what is on screen; an order holds every child.** The two agree until a widget
   is collapsed, and then disagree silently — `ChildOrder.Move` maps between them.
6. **A page whose items must move among each other is ONE list, not a strip inside a board.** A
   strip's items are grandchildren, so the only order they can join is the strip's — Storage's drive
   cards could not leave their band. Storage drives its board from one `PageItems` collection instead:
   the drives are items already, and the two panels are markers (`StorageSection`) carrying the page
   their markup binds through, since a board child's DataContext is its item.
7. **A drag takes the slot it covers, measured from the box rather than the pointer inside it.** Asking
   which side of a slot's middle the *pointer* sits on made the answer depend on where in the item it
   was grabbed, and could not express dragging straight down at all: x never changes, so the item
   landed one slot short — in two columns, the slot up and to the right. Which slot it covers is read
   from the slots as they were when the drag began, with hysteresis — see *Widget system* above.

8. **A drag moves; it does not snap** (work item 14). The neighbours a preview re-packs slide to their
   new slots, and the dropped item eases in from where it was let go, both over 180 ms with an ease-out
   (`ReorderSlides`). The motion is a render transform, so layout, the frozen drop slots and the hint
   never see it. Only a drag animates: a cancelled drag (capture lost before a release) puts everything
   straight back, and a keyboard move, a resize or Reduce motion lands at once. A drop back onto the item's
   own slot still eases in, since the release is accepted; "rejected" here means a drag that never dropped.

A header `ToggleButton` or `Button` is refused as a drag handle by `TryGetHandle`'s blocked-control walk,
which is what lets the fold chevron share a header with the drag.

**Clearing a `SavedOrder` is how a page is put back.** The Settings *Layout* card does exactly that, and
`ReorderablePanel` reads an empty `Order` as a reset rather than as nothing saved — `ChildOrder.ApplySaved`
leaves the permutation in place for an empty save on purpose, and `ChildOrder.Sync` early-returns whenever
the child count is unchanged, so `ChildOrder.Reset` is the only way home. The branch never writes `Order`
back, so the two-way binding cannot echo a reset into the page that asked for it.

A page persists one `SavedOrder` per strip (`IReorderablePage.SavedOrders`), which is what lets
Performance keep a rail order and a separate tile order per device kind. The drop hint is the nav
bar's own drag-to-dock highlight, shared as `DragDropHint`. A grip's hit target must be a filled
element: a bare stroked `Path` is hit-testable only along its own strokes.

## Multi-GPU

*Shipped — branch `multiplePerformanceCards`, 2026-07.*

No longer deferred. Multiple physical GPUs now render one card per adapter on the Dashboard and one rail
row per adapter on the Performance tab (each with its own overall % + per-engine Detailed grid), following
the disk multi-instance pattern. Key pieces (the DXGI research below was correct and is now implemented):
- `GpuAdapterProvider` — DXGI (`dxgi.dll`, `CreateDXGIFactory1` → `EnumAdapters1` → `GetDesc1`) is the
  authoritative LUID→name map and flags software adapters. Called via **raw vtable function pointers, not
  `[ComImport]`** (built-in COM is disabled by a runtime switch: `NotSupportedException: Built-in COM has
  been disabled`); no `unsafe`, no csproj change. Also exposes true VRAM (WMI `AdapterRAM` is 4 GB-capped),
  which now feeds the Performance tab's GPU **VRAM** tile (and its shared total the **Shared memory**
  tile) — carried per adapter on
  `DeviceInstance.VramBytes` (see the Performance write-up in the Appendix). No longer deferred.
- Per-GPU utilisation is **attributed by adapter LUID**: the PDH `\GPU Engine(*)` instances are keyed by
  `luid_0x{High:x8}_0x{Low:x8}`; `GpuUsageSampler.SampleAdapters()` groups by that token.
- **Decision — utilization follows Task Manager's per-engine rule** (`GpuEngineLoad`). PDH reports one
  instance per (process, physical engine); an engine's load is the sum over its instances, an adapter reads
  its busiest engine, and a type ("3D", "Copy") reads its busiest engine of that type. **Engines of one type
  are never summed**: the RTX 3060 has six Copy engines, and keying by type added them into a Copy figure no
  engine was doing, which then competed for the adapter's headline. Evidence: under a ~50 % 3D load the
  headline already matched Task Manager (48–52 vs 52, one 3D engine), so the inflation was in multi-engine
  types.
- The card set is **DXGI non-software adapters ∩ the LUIDs present in the PDH engine counters**
  (`DeviceInventory.Compose`). The intersection is required — DXGI can list one physical GPU under several
  LUIDs, and also enumerates a software "Microsoft Basic Render Driver"; both are discarded.
- `Win32_VideoController` is still read for the Hardware tab's spec card, and now also for each adapter's
  driver version and location (through the shared `VideoControllers`, joined to DXGI by PCI identity); the
  adapter list itself is `GpuAdapterProvider`'s. Every per-adapter detail — engine tiles, driver, DirectX
  version, location — is that adapter's own, so a two-GPU machine lists two independent sets. (The old single-name `GpuInfoProvider` was deleted once nothing
  called it.)

## Repo-hygiene / portfolio pass

> The two entries below are one-off passes outside the usual per-feature boundaries, each authorised
> under explicit sign-off. Recorded for history — completing them did **not** widen the working
> boundaries; any further cross-cutting change still needs its own sign-off.

*Completed 2026-07-18.* A portfolio `README.md`, a reader-facing
`docs/ARCHITECTURE.md` (distilled from this appendix), project metadata in the csproj (`Version 0.1.0`,
title/authors/copyright, retarget to `net10.0-windows` — since REVERSED to a neutral `net10.0` by the
cross-platform port), analyzer + warning gates (`AnalysisLevel latest`, `TreatWarningsAsErrors`,
`EnforceCodeStyleInBuild` — since moved to a root `Directory.Build.props` so both projects share them)
with a root `.editorconfig` encoding the
existing style, a `dotnet format --verify-no-changes` step in CI, and the Settings footer wired to a
real assembly version via `AppInfo` (`src/Shared`) instead of the old fictional string. This did
**not** change any feature behaviour (the footer text is the sole exception).

## De-duplication / composition refactor

*Completed 2026-07-19.* A cross-cutting pass over
`src/Shared`, `src/Services`, `src/Shell` and the Dashboard / Performance / Network / Processes tabs,
with **zero user-visible behaviour change**. It replaced the ~10× copy-pasted per-metric
`DispatcherTimer` + rolling-buffer pattern with `MetricChannel` + a shared `SystemMetricsService` (one
sampler set, ref-counted subscriptions, removing the duplicate PDH GPU/disk queries); consolidated the
chart/format/diff duplication into `MetricHistory`, `SparklinePoints`, `ChartScale`,
`HardwareNameFormatter` and
`CollectionReconciler`; added real shutdown disposal via a manual composition root in `App`; switched
`NavigationView`/`MainWindow` fan-out to `[NotifyPropertyChangedFor]`; replaced the reflection
