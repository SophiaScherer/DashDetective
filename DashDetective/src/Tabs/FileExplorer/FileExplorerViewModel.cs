using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DashDetective.Shared;
using DashDetective.Shared.Shortcuts;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;

namespace DashDetective.Tabs.FileExplorer;

/// <summary>
/// Read-only three-pane file browser (folder tree · file list · details). Built in phases:
/// this currently drives the folder tree, file list, breadcrumb and filters; the details pane
/// and actions are layered on in later phases.
/// </summary>
public partial class FileExplorerViewModel : ViewModelBase, ISelfScrollingPage, IRefreshablePage, IShortcutTarget, IDisposable {
    /// <summary>Top-level tree nodes — one per ready drive.</summary>
    public ObservableCollection<FileSystemNode> RootNodes { get; } = new();

    /// <summary>The current folder's entries after the active filter (folders first, then files).</summary>
    public BulkObservableCollection<FileEntry> VisibleEntries { get; } = new();

    /// <summary>Breadcrumb segments for the current path, root → leaf.</summary>
    public ObservableCollection<Crumb> Crumbs { get; } = new();

    /// <summary>The All / Documents / Images / Archives filter chips.</summary>
    public ObservableCollection<FilterOption> Filters { get; }

    /// <summary>Raised when the user navigates to a different folder (not on a same-folder reload
    /// from sort/filter/Refresh), so the view can reset the file list back to the top.</summary>
    public event Action? ScrollToTopRequested;

    /// <summary>Clickable file-list column headers, bound one-to-one to the header cells.</summary>
    public SortColumn<FileSortKey> NameSort { get; }
    public SortColumn<FileSortKey> TypeSort { get; }
    public SortColumn<FileSortKey> ModifiedSort { get; }
    public SortColumn<FileSortKey> SizeSort { get; }

    [ObservableProperty] private FileSystemNode? _selectedNode;
    [ObservableProperty] private FileEntry? _selectedEntry;

    /// <summary>Whether the details pane has a file/folder to show.</summary>
    public bool HasSelection => SelectedEntry is not null;
    public bool HasNoSelection => SelectedEntry is null;

    /// <summary>Full path of the currently selected folder (drives the list + breadcrumb).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanGoUp))]
    private string _currentPath = "";

    // ----- Load state -----

    /// <summary>Whether a folder read is in flight and has outlasted the grace period below.</summary>
    [ObservableProperty] private bool _isLoading;

    /// <summary>Why the list is blank, or "" when it has rows. Six situations used to look identical —
    /// see <see cref="FolderMessages"/>, which decides between them.</summary>
    [ObservableProperty] private string _folderMessageTitle = "";
    [ObservableProperty] private string _folderMessageHint = "";

    partial void OnCurrentPathChanged(string value) => UpdateFolderMessage();
    partial void OnIsLoadingChanged(bool value) => UpdateFolderMessage();

    // Pushed rather than computed: it also depends on the read status and the unfiltered count,
    // neither of which raises a change notification of its own.
    private void UpdateFolderMessage() {
        var message = FolderMessages.Resolve(
            IsLoading || _activeLoadId != 0, CurrentPath.Length > 0, _readStatus,
            _allEntries.Count, VisibleEntries.Count, _selectedFilter.Label);

        FolderMessageTitle = message?.Title ?? "";
        FolderMessageHint = message?.Hint ?? "";
    }

    // ----- Responsive table columns -----

    // Starts unconstrained so the list shows every column on the first layout pass, before the view
    // has reported a width.
    private double _tableWidth = double.PositiveInfinity;
    private double _textScale = 1;
    private int _visibleColumns = FileExplorerTableLayout.Minimums.Length;

    /// <summary>The file list's ColumnDefinitions at the current width. The column header and the row
    /// template both bind to this, so they cannot fall out of alignment.</summary>
    public string ColumnLayout => FileExplorerTableLayout.Definitions(_tableWidth, _textScale);

    public bool ShowTypeColumn => FileExplorerTableLayout.ShowType(_tableWidth, _textScale);

    public bool ShowModifiedColumn => FileExplorerTableLayout.ShowModified(_tableWidth, _textScale);

    /// <summary>Reports the width the list is laid out in. This pane sits between two splitters, so it
    /// narrows both with the window and when the user drags a pane — the same rule covers both. Only
    /// re-notifies when the column set actually changes, so a drag doesn't churn bindings.</summary>
    public void SetTableWidth(double width) {
        if (!double.IsFinite(width) || width <= 0)
            return;

        _tableWidth = width;
        ReevaluateColumns();
    }

    /// <summary>Reports the text scale (from the view: a resource has no converter-free path to here). The
    /// column minimums scale with it, so a Text size change can drop a column at an unchanged width.</summary>
    public void SetTextScale(double textScale) {
        _textScale = textScale;
        ReevaluateColumns();
    }

    private void ReevaluateColumns() {
        var visible = FileExplorerTableLayout.VisibleCount(_tableWidth, _textScale);
        if (visible == _visibleColumns)
            return;

        _visibleColumns = visible;
        OnPropertyChanged(nameof(ColumnLayout));
        OnPropertyChanged(nameof(ShowTypeColumn));
        OnPropertyChanged(nameof(ShowModifiedColumn));
    }

    // ----- Navigation history -----

    private readonly IShellInterop _shell;
    private readonly IFileSystemRoots _roots;
    private readonly NavigationHistory _history = new();

    /// <summary>Whether Back has somewhere to return to.</summary>
    public bool CanGoBack => _history.CanGoBack;

    /// <summary>Whether Forward has a trail left to retrace.</summary>
    public bool CanGoForward => _history.CanGoForward;

    /// <summary>Whether the current folder has a parent to climb to (false at a drive root).</summary>
    public bool CanGoUp => ParentOfCurrent() is not null;

    // ----- Address bar -----

    /// <summary>Whether the breadcrumb has been swapped for an editable path box (Ctrl+L).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowCrumbs))]
    private bool _isPathEditing;

    /// <summary>The path being typed. Only meaningful while <see cref="IsPathEditing"/>.</summary>
    [ObservableProperty] private string _pathText = "";

    /// <summary>The folder path the address bar should complete to, ghosted after the caret for Tab to
    /// accept — type <c>C:\Us</c> and <c>ers</c> appears, as Windows Explorer's own bar does.</summary>
    [ObservableProperty] private string? _pathCompletionText;

    // Reads the typed folder's children to complete the last segment, caching them so a name typed a
    // character at a time doesn't re-enumerate the same folder once per keystroke.
    private readonly PathCompletion _pathCompletion = new();

    /// <summary>Why the typed path was refused, or "" when there is nothing to say. The box stays open
    /// showing this rather than closing on a bad path, so a typo in a long path is fixable in place.</summary>
    [ObservableProperty] private string _pathError = "";

    partial void OnPathTextChanged(string value) {
        // Editing is an answer to the complaint, so drop it rather than leaving it against new text.
        PathError = "";
        _ = UpdatePathCompletionAsync(value);
    }

    private async Task UpdatePathCompletionAsync(string typed) {
        var completion = await _pathCompletion.CompleteAsync(typed, ShowHidden);

        // The read is asynchronous, so the user may have typed on since; a suggestion for an older
        // prefix would ghost in the wrong text.
        if (PathText == typed)
            PathCompletionText = completion;
    }

    /// <summary>Whether the breadcrumb trail is showing (it and the path box swap places).</summary>
    public bool ShowCrumbs => !IsPathEditing;

    /// <summary>Raised once the path box is showing, so the view can put the caret in it. UI-only.</summary>
    public event Action? PathEditRequested;

    /// <summary>Swaps the breadcrumb for the path box, seeded with the current folder.</summary>
    [RelayCommand]
    private void BeginPathEdit() {
        PathError = "";
        PathText = CurrentPath;
        IsPathEditing = true;
        PathEditRequested?.Invoke();
    }

    /// <summary>Leaves the path box without navigating (Esc, or clicking away).</summary>
    [RelayCommand]
    private void CancelPathEdit() {
        PathError = "";
        IsPathEditing = false;
    }

    /// <summary>Opens the typed folder. A path that doesn't name one leaves the box open with what was
    /// typed and says why — closing it discarded the text, so a typo in a long path cost a full retype.
    /// Esc and clicking away still leave without navigating.</summary>
    [RelayCommand]
    private void CommitPath() {
        var path = PathText.Trim().Trim('"');

        if (path.Length == 0) {
            CancelPathEdit();
            return;
        }

        // A relative name would resolve against the process working directory, not anywhere the user sees.
        var rooted = RootTypedPath(path, OperatingSystem.IsWindows());
        if (rooted is null) {
            PathError = $"Can't find \"{path}\"";
            return;
        }

        path = rooted;

        try {
            if (Directory.Exists(path)) {
                PathError = "";
                IsPathEditing = false;
                SetCurrentFolder(Path.GetFullPath(path));
                return;
            }

            PathError = File.Exists(path)
                ? "That's a file, not a folder"
                : $"Can't find \"{path}\"";
        } catch {
            // Malformed path: bad characters, too long, or no permission to resolve it.
            PathError = $"\"{path}\" isn't a valid path";
        }
    }

    /// <summary>The typed path as an absolute one, or null when relative; "C:" becomes the drive's root, "C:foo" is refused.</summary>
    internal static string? RootTypedPath(string path, bool windows) {
        if (windows && path.Length >= 2 && path[1] == ':' && char.IsAsciiLetter(path[0])) {
            if (path.Length == 2) {
                return path + Path.DirectorySeparatorChar;
            }

            if (path[2] is not ('\\' or '/')) {
                return null;
            }
        }

        return Path.IsPathRooted(path) ? path : null;
    }

    /// <summary>Whether OS hidden/system entries (e.g. AppData) are shown in the list and tree.</summary>
    [ObservableProperty] private bool _showHidden;

    /// <summary>When on, collapsing a tree node also collapses all of its descendants, so
    /// re-expanding it shows a clean single level instead of the branch's prior expansion state.
    /// Read live by each node on collapse; no reload needed since only future gestures are affected.</summary>
    [ObservableProperty] private bool _collapseChildrenWithParent;

    // Full, unfiltered entries of the current folder; VisibleEntries is this through the filter + sort.
    private readonly List<FileEntry> _allEntries = new();
    private FilterOption _selectedFilter;

    // Active sort. Default matches the service baseline (name, ascending); the header columns drive it.
    private readonly SortColumn<FileSortKey>[] _sortColumns;
    private FileSortKey _sortKey = FileSortKey.Name;
    private bool _sortDescending;

    // Guards against a slow folder load overwriting the list after the user has moved on.
    private string _pendingPath = "";

    // Identifies the load whose busy state is live (0 = nothing in flight), so a load that has finished
    // or been superseded can neither raise nor lower the flag on a newer one's behalf.
    private int _loadSeq;
    private readonly Func<string, bool, IShellInterop, Task<FolderRead>> _readEntries;
    private int _activeLoadId;

    // Ordinary folders read in a few milliseconds, so the busy state only appears once a read has
    // outlasted this — otherwise every navigation would flash it.
    private const int BusyGraceMs = 150;

    // Auto-refresh: one watcher, re-pointed at the open folder on each navigation, raises a debounced
    // event when items are added/removed on disk. The page is a long-lived singleton that's never
    // disposed, so the watcher simply lives for the app's lifetime — no teardown plumbing needed.
    private readonly DirectoryWatcher _watcher = new();

    // Why the current folder listed as it did, so an empty list can say which reason it is. Only
    // meaningful once a load has completed.
    private FolderReadStatus _readStatus = FolderReadStatus.Ok;

    // When set, the next folder load re-selects this path if it still exists (auto-refresh preserves
    // the user's selection; navigation leaves it null so selection clears as before).
    private string? _reselectPath;

    public FileExplorerViewModel()
        : this(IShellInterop.ForCurrentPlatform(), IFileSystemRoots.ForCurrentPlatform()) { }

    /// <summary>Test seam: an explicit shell, root set and optional folder reader, so a test can finish loads out of order.</summary>
    internal FileExplorerViewModel(IShellInterop shell, IFileSystemRoots roots,
        Func<string, bool, IShellInterop, Task<FolderRead>>? readEntries = null) {
        _shell = shell;
        _roots = roots;
        _readEntries = readEntries ?? DirectoryService.GetEntriesAsync;

        Filters = new ObservableCollection<FilterOption> {
            new FilterOption("All", null, OnFilterSelected),
            new FilterOption("Documents", FileCategory.Document, OnFilterSelected),
            new FilterOption("Images", FileCategory.Image, OnFilterSelected),
            new FilterOption("Archives", FileCategory.Archive, OnFilterSelected),
        };
        _selectedFilter = Filters[0];
        _selectedFilter.IsSelected = true;

        NameSort = new SortColumn<FileSortKey>(FileSortKey.Name, OnSort);
        TypeSort = new SortColumn<FileSortKey>(FileSortKey.Type, OnSort);
        ModifiedSort = new SortColumn<FileSortKey>(FileSortKey.Modified, OnSort);
        SizeSort = new SortColumn<FileSortKey>(FileSortKey.Size, OnSort);
        _sortColumns = new[] { NameSort, TypeSort, ModifiedSort, SizeSort };
        UpdateSortIndicators();

        // Nothing is open yet, so say so rather than showing a blank pane.
        UpdateFolderMessage();

        // Fires on a timer thread — hop to the UI thread before touching bound collections.
        _watcher.Changed += () => Dispatcher.UIThread.Post(ReloadCurrentFolderPreservingState);

        // Load drives off the UI thread; the continuation resumes here (UI thread) to fill
        // the bound collection. Mirrors the Dashboard providers' fire-and-forget load.
        Track(LoadRootsAsync());
    }

    /// <summary>Every root and folder load still in flight, so a test can await the page going quiet
    /// instead of guessing how long a read takes.</summary>
    internal Task PendingLoads { get; private set; } = Task.CompletedTask;

    private void Track(Task load) =>
        PendingLoads = PendingLoads.IsCompleted ? load : Task.WhenAll(PendingLoads, load);

    // Reconciled rather than rebuilt so a Refresh keeps every expanded branch and the selection: the
    // roots are re-read on each one, and clearing would collapse the tree under the user. Keyed by path,
    // so a relabelled volume — which is a new mount point — correctly replaces its node rather than
    // keeping a stale caption (Name is get-only for exactly that reason).
    private async Task LoadRootsAsync() {
        IReadOnlyList<DriveEntry> drives;
        try {
            drives = await DirectoryService.GetDrivesAsync(_roots);
        } catch {
            return;
        }

        CollectionReconciler.Reconcile(
            RootNodes, drives,
            node => node.FullPath, drive => drive.RootPath,
            static (_, _) => { },
            d => new FileSystemNode(d.DisplayName, d.RootPath, true, d.HasChildren,
                                    () => ShowHidden, () => CollapseChildrenWithParent, OnNodeSelected));
    }

    // Toggling "show hidden" reconciles each loaded tree branch in place (adding/removing hidden
    // folders while keeping expansion and selection) and reloads the file list so its hidden files
    // appear or disappear. The drive roots themselves never change, so they're not rebuilt.
    partial void OnShowHiddenChanged(bool value) {
        foreach (var node in RootNodes)
            _ = node.SyncChildrenAsync();
        if (!string.IsNullOrEmpty(CurrentPath))
            Track(LoadEntriesAsync(CurrentPath, clearFirst: false, showBusy: true));
    }

    /// <summary>Toolbar Refresh for the File Explorer: re-read the roots and the current folder. The
    /// roots are re-read even with a folder open, because removable media appears and disappears while
    /// the app runs — a stick plugged in after launch would otherwise need a restart to show up.</summary>
    public void Refresh() {
        Track(LoadRootsAsync());
        if (!string.IsNullOrEmpty(CurrentPath))
            SetCurrentFolder(CurrentPath);
    }

    private void OnNodeSelected(FileSystemNode node) {
        // Enforce single selection through our own source of truth (the NavItem pattern):
        // two-way IsSelected binding alone doesn't reliably clear the previously selected
        // node, which otherwise leaves every visited ancestor highlighted.
        if (SelectedNode is { } prev && !ReferenceEquals(prev, node))
            prev.IsSelected = false;

        SelectedNode = node;

        // SyncTreeSelection lands here after the folder is already open; reading it again would drop the
        // selection a search jump asked for.
        if (!string.Equals(node.FullPath, CurrentPath, PathComparison.Comparison))
            SetCurrentFolder(node.FullPath);
    }

    /// <summary>Selects a file-list row (drives the details pane in Phase 4).</summary>
    public void SelectEntry(FileEntry entry) => entry.IsSelected = true;

    /// <summary>Activates a row: folders navigate into themselves; files open in their default app.</summary>
    public void ActivateEntry(FileEntry entry) {
        if (entry.IsDirectory)
            SetCurrentFolder(entry.FullPath);
        else
            _shell.Open(entry.FullPath);
    }

    /// <summary>Opens the selected entry (details-pane Open button).</summary>
    [RelayCommand]
    private void Open() {
        if (SelectedEntry is { } entry)
            _shell.Open(entry.FullPath);
    }

    /// <summary>
    /// Opens the page at a path, for a jump from universal search: a folder is navigated into, a file
    /// has its folder opened with the file selected.
    ///
    /// Selection rides the same <c>_reselectPath</c> the auto-refresh uses to keep a selection across a
    /// reload — the folder load is asynchronous either way, so there is nothing to select until it
    /// lands. The category chips are reset first: arriving at the folder with the file you searched for
    /// filtered out of the list would be the one outcome worse than not jumping at all.
    /// </summary>
    public void Reveal(string fullPath) {
        if (string.IsNullOrWhiteSpace(fullPath))
            return;

        try {
            OnFilterSelected(Filters[0]);

            if (Directory.Exists(fullPath)) {
                SetCurrentFolder(Path.GetFullPath(fullPath));
                return;
            }

            if (Path.GetDirectoryName(fullPath) is not { } folder || !Directory.Exists(folder)) {
                PathError = $"Can't find \"{fullPath}\"";
                return;
            }

            _reselectPath = fullPath;
            SetCurrentFolder(Path.GetFullPath(folder));
        } catch {
            // Malformed path, or one that vanished between the search and the jump. Say so rather than
            // leaving the search result looking like a button that does nothing.
            PathError = $"Can't find \"{fullPath}\"";
        }
    }

    /// <summary>Opens a folder. <paramref name="recordHistory"/> is false only when the move *is* a
    /// history step (Back/Forward), which must move between the stacks rather than push onto them.</summary>
    private void SetCurrentFolder(string path, bool recordHistory = true) {
        PathError = "";

        // Navigating to a *different* folder resets the list scroll to the top; a same-path reload
        // (sort, filter, Refresh, auto-refresh) leaves the user where they were.
        var isNavigation = !string.Equals(path, CurrentPath, PathComparison.Comparison);

        if (isNavigation && recordHistory)
            _history.Record(CurrentPath);

        CurrentPath = path;
        RebuildCrumbs(path);
        _watcher.Watch(path);
        // Only a move to a different folder clears the list: the rows already shown belong to the
        // folder the breadcrumb has just stopped naming, and they are clickable.
        Track(LoadEntriesAsync(path, clearFirst: isNavigation, showBusy: true));

        if (isNavigation) {
            SyncTreeSelection(path);
            ScrollToTopRequested?.Invoke();
        }

        NotifyNavigationState();
    }

    /// <summary>Goes back to the previously open folder.</summary>
    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void GoBack() {
        if (_history.TryGoBack(CurrentPath, out var target))
            SetCurrentFolder(target, recordHistory: false);
    }

    /// <summary>Retraces a step undone by Back.</summary>
    [RelayCommand(CanExecute = nameof(CanGoForward))]
    private void GoForward() {
        if (_history.TryGoForward(CurrentPath, out var target))
            SetCurrentFolder(target, recordHistory: false);
    }

    /// <summary>Climbs to the parent folder. Going up is an ordinary navigation, so Back returns to the
    /// folder you climbed out of.</summary>
    [RelayCommand(CanExecute = nameof(CanGoUp))]
    private void GoUp() {
        if (ParentOfCurrent() is { } parent)
            SetCurrentFolder(parent);
    }

    /// <summary>The current folder's parent, or null at a drive root or before anything is open.
    /// Soft-fails to null on a malformed path rather than throwing at a keystroke.</summary>
    private string? ParentOfCurrent() {
        if (string.IsNullOrEmpty(CurrentPath))
            return null;

        try {
            return Directory.GetParent(CurrentPath)?.FullName;
        } catch {
            return null;
        }
    }

    /// <summary>Re-evaluates what the navigation buttons can do after a move.</summary>
    private void NotifyNavigationState() {
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoForward));
        GoBackCommand.NotifyCanExecuteChanged();
        GoForwardCommand.NotifyCanExecuteChanged();
        GoUpCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Keeps the folder tree's highlight honest when the move didn't come from the tree (Back,
    /// Up, a breadcrumb, or opening a folder from the list): selects the matching node when that branch
    /// is already loaded, and otherwise clears the old highlight rather than leaving it pointing at a
    /// folder the user is no longer in.</summary>
    private void SyncTreeSelection(string path) {
        var node = FindNode(RootNodes, path);
        if (ReferenceEquals(node, SelectedNode))
            return;

        if (SelectedNode is { } previous)
            previous.IsSelected = false;

        SelectedNode = node;
        if (node is not null)
            node.IsSelected = true;
    }

    // Auto-refresh: the open folder changed on disk. Reload its list (keeping the current selection by
    // path if it survived) and reconcile the matching tree branch so new/removed subfolders show there
    // too. It's a same-path reload, so SetCurrentFolder isn't involved and the scroll position is kept.
    private void ReloadCurrentFolderPreservingState() {
        if (string.IsNullOrEmpty(CurrentPath))
            return;

        _reselectPath = SelectedEntry?.FullPath;
        // Nobody asked for this one, so it stays silent — same folder, same rows, nothing stale.
        Track(LoadEntriesAsync(CurrentPath, clearFirst: false, showBusy: false));

        if (FindNode(RootNodes, CurrentPath) is { } node)
            _ = node.SyncChildrenAsync();
    }

    // Depth-first search for the tree node at a path; used to point tree updates at the open folder.
    private static FileSystemNode? FindNode(IEnumerable<FileSystemNode> nodes, string path) {
        foreach (var node in nodes) {
            if (string.Equals(node.FullPath, path, PathComparison.Comparison))
                return node;
            if (FindNode(node.Children, path) is { } found)
                return found;
        }
        return null;
    }

    /// <summary>Loads one folder. Supersession here is a generation counter, not the shared
    /// <see cref="OverlapGuard"/>: this is user-driven, so the NEWEST request must win and the older
    /// result be discarded. The guard drops the newer request instead, which is right for a timer poll
    /// and wrong here — the user would be left looking at the folder they navigated away from.</summary>
    private async Task LoadEntriesAsync(string path, bool clearFirst, bool showBusy) {
        _pendingPath = path;
        var id = _activeLoadId = ++_loadSeq;
        // Consume the reselect request up front so only this load restores it (a navigation load,
        // which leaves it null, still clears the selection below).
        var reselect = _reselectPath;
        _reselectPath = null;

        if (clearFirst) {
            _readStatus = FolderReadStatus.Ok;
            SelectedEntry = null;
            _allEntries.Clear();
            RebuildVisibleEntries();
        }

        if (showBusy)
            _ = ShowBusyAfterGraceAsync(id);

        FolderRead read;
        try {
            read = await _readEntries(path, ShowHidden, _shell);
        } catch {
            _readStatus = FolderReadStatus.Unreadable;
            EndLoad(id);
            return;
        }

        // Ignore a stale load: another folder was selected, or a newer request for this one is in flight.
        if (_pendingPath != path || id != _loadSeq) {
            EndLoad(id);
            return;
        }

        _readStatus = read.Status;
        SelectedEntry = null;
        _allEntries.Clear();
        foreach (var item in read.Items)
            _allEntries.Add(new FileEntry(item, OnEntrySelected));
        RebuildVisibleEntries();

        // Auto-refresh keeps the user's selection: re-select the same path if it survived the change.
        if (reselect is not null)
            foreach (var entry in VisibleEntries)
                if (string.Equals(entry.FullPath, reselect, PathComparison.Comparison)) {
                    entry.IsSelected = true;
                    break;
                }

        EndLoad(id);
    }

    // Raises the busy state only if this load is still the one in flight when the grace period is up.
    private async Task ShowBusyAfterGraceAsync(int id) {
        await Task.Delay(BusyGraceMs);
        if (_activeLoadId == id)
            IsLoading = true;
    }

    // Lowers it only for the load that owns it — a superseded load leaves the newer one's flag alone.
    private void EndLoad(int id) {
        if (_activeLoadId != id)
            return;

        _activeLoadId = 0;
        IsLoading = false;

        // Explicit: a read fast enough to never raise IsLoading leaves that setter silent, so the
        // message would stay suppressed for a folder that has finished answering.
        UpdateFolderMessage();
    }

    private void OnEntrySelected(FileEntry entry) {
        // Single selection through our own source of truth, as with the tree.
        if (SelectedEntry is { } prev && !ReferenceEquals(prev, entry))
            prev.IsSelected = false;

        SelectedEntry = entry;
    }

    partial void OnSelectedEntryChanged(FileEntry? value) {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(HasNoSelection));
    }

    private void OnFilterSelected(FilterOption filter) {
        if (ReferenceEquals(filter, _selectedFilter))
            return;

        _selectedFilter.IsSelected = false;
        _selectedFilter = filter;
        filter.IsSelected = true;
        RebuildVisibleEntries();
    }

    // Clicking a header re-sorts: the same column flips direction, a new column adopts its
    // Explorer-style default (text columns ascending, Modified/Size descending — newest/largest first).
    private void OnSort(FileSortKey key) {
        if (key == _sortKey) {
            _sortDescending = !_sortDescending;
        } else {
            _sortKey = key;
            _sortDescending = key is FileSortKey.Modified or FileSortKey.Size;
        }
        UpdateSortIndicators();
        RebuildVisibleEntries();
    }

    // Tint + arrow follow the active column and direction.
    private void UpdateSortIndicators() {
        foreach (var col in _sortColumns) {
            col.IsActive = col.Key == _sortKey;
            col.Arrow = col.IsActive ? (_sortDescending ? "↓" : "↑") : "";
        }
    }

    // Folders always show; files show when the active filter is All or matches their category.
    // The filtered set is then ordered by the active column.
    private void RebuildVisibleEntries() {
        var filtered = new List<FileEntry>(_allEntries.Count);
        foreach (var entry in _allEntries) {
            if (_selectedFilter.Category is not { } category
                || entry.IsDirectory
                || FileTypeCatalog.CategoryOf(Path.GetExtension(entry.FullPath)) == category) {
                filtered.Add(entry);
            }
        }
        filtered.Sort(Compare);

        // One Reset rather than a Clear plus an Add per row: a 5,000-entry folder is otherwise
        // ~5,000 layout invalidations on the UI thread.
        VisibleEntries.Reset(filtered);
        UpdateFolderMessage();

        // Drop a selection that the filter just hid.
        if (SelectedEntry is { } sel && !filtered.Contains(sel)) {
            sel.IsSelected = false;
            SelectedEntry = null;
        }
    }

    // Folders always precede files (the grouping is never inverted by direction); within a group,
    // order by the active column, breaking ties by name, then apply the descending flag.
    private int Compare(FileEntry a, FileEntry b) {
        if (a.IsDirectory != b.IsDirectory)
            return a.IsDirectory ? -1 : 1;

        var cmp = _sortKey switch {
            FileSortKey.Type => string.Compare(a.TypeName, b.TypeName, StringComparison.OrdinalIgnoreCase),
            FileSortKey.Modified => a.Modified.CompareTo(b.Modified),
            FileSortKey.Size => a.Size.CompareTo(b.Size),
            _ => 0,
        };
        if (cmp == 0)
            cmp = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);

        return _sortDescending ? -cmp : cmp;
    }

    private void RebuildCrumbs(string path) {
        Crumbs.Clear();
        if (string.IsNullOrEmpty(path))
            return;

        // Climb from the folder to the drive root, then emit root → leaf.
        var chain = new List<DirectoryInfo>();
        for (var dir = new DirectoryInfo(path); dir is not null; dir = dir.Parent)
            chain.Add(dir);
        chain.Reverse();

        for (var i = 0; i < chain.Count; i++) {
            var dir = chain[i];
            var isCurrent = i == chain.Count - 1;
            var label = dir.Parent is null ? RootLabel(dir.Name) : dir.Name;
            Crumbs.Add(new Crumb(label, dir.FullName, isCurrent ? "" : "›", isCurrent, OnCrumbSelected));
        }
    }

    /// <summary>A drive root's "C:\" is trimmed to "C:"; the Unix root "/" would trim to nothing, so it stays.</summary>
    internal static string RootLabel(string rootName) {
        var trimmed = rootName.TrimEnd(Path.DirectorySeparatorChar);
        return trimmed.Length > 0 ? trimmed : rootName;
    }

    private void OnCrumbSelected(Crumb crumb) => SetCurrentFolder(crumb.FullPath);

    /// <summary>
    /// The page's keyboard shortcuts. Each returns false when it has nothing to act on — at a drive root
    /// there is nowhere to go up to, and with no row selected there is nothing to open — so the key
    /// falls through to the shell instead of being silently swallowed.
    /// </summary>
    public ShortcutScope Scope => ShortcutScope.FileExplorer;

    public bool HandleShortcut(ShortcutId id) {
        // The path box is modal for this page: while it's open Esc backs out of it, and the navigation
        // keys stay out of the way of the text being typed.
        if (IsPathEditing) {
            if (id != ShortcutId.Escape)
                return false;

            CancelPathEdit();
            return true;
        }

        switch (id) {
            case ShortcutId.FocusAddressBar:
                BeginPathEdit();
                return true;

            case ShortcutId.NavigateBack when CanGoBack:
                GoBack();
                return true;

            case ShortcutId.NavigateForward when CanGoForward:
                GoForward();
                return true;

            case ShortcutId.NavigateUp when CanGoUp:
                GoUp();
                return true;

            case ShortcutId.Activate when SelectedEntry is { } entry:
                ActivateEntry(entry);
                return true;

            default:
                return false;
        }
    }

    /// <summary>Disposes the directory watcher (its <see cref="FileSystemWatcher"/> and debounce timer)
    /// on shutdown. Safe to call more than once.</summary>
    public void Dispose() => _watcher.Dispose();

    /// <summary>Shows the native Properties dialog for the selected entry. Lives here rather than in the
    /// view because the view has no injection point (the ViewLocator builds views by name with a
    /// parameterless ctor); the code-behind's job is only to fetch the window handle.</summary>
    internal void ShowProperties(IntPtr owner, string path) => _shell.ShowProperties(owner, path);
}
