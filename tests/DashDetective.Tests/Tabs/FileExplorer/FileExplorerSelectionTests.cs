using DashDetective.Tabs.FileExplorer;
using DashDetective.Tests.Fakes;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Reflection;
using System.Runtime.CompilerServices;
using Xunit;

namespace DashDetective.Tests.Tabs.FileExplorer;

/// <summary>
/// Pins that <see cref="FileExplorerViewModel.SelectedEntry"/> is the one source of truth for the row
/// highlight, and survives the list being refilled even though a list box writes null back as it is.
/// </summary>
public sealed class FileExplorerSelectionTests : IDisposable {
    private readonly FileExplorerViewModel _page = new(new FakeShellInterop(), new UnsupportedFileSystemRoots());
    private readonly FileEntry _alpha = Folder("alpha");
    private readonly FileEntry _beta = Folder("beta");

    public FileExplorerSelectionTests() {
        All.AddRange([_alpha, _beta]);
        // What a bound ListBox does on a Reset.
        _page.VisibleEntries.CollectionChanged += (_, e) => {
            if (e.Action == NotifyCollectionChangedAction.Reset)
                _page.SelectedEntry = null;
        };
    }

    public void Dispose() => _page.Dispose();

    [Fact]
    public void SelectedEntry_Moved_MovesTheRowHighlight() {
        _page.SelectedEntry = _alpha;
        _page.SelectedEntry = _beta;

        Assert.False(_alpha.IsSelected);
        Assert.True(_beta.IsSelected);
    }

    [Fact]
    public void Sort_WithASelection_KeepsIt() {
        _page.SelectedEntry = _alpha;

        _page.NameSort.SortCommand.Execute(null);

        Assert.Same(_alpha, _page.SelectedEntry);
        Assert.True(_alpha.IsSelected);
    }

    [Fact]
    public void Filter_SelectedRowStillVisible_KeepsIt() {
        _page.SelectedEntry = _beta;

        _page.Filters[1].SelectCommand.Execute(null);

        Assert.Same(_beta, _page.SelectedEntry);
    }

    [Fact]
    public void Refill_SelectedRowGone_ClearsIt() {
        _page.SelectedEntry = _alpha;
        All.Remove(_alpha);

        _page.NameSort.SortCommand.Execute(null);

        Assert.Null(_page.SelectedEntry);
        Assert.False(_alpha.IsSelected);
    }

    [Fact]
    public void Refill_RaisesEntriesResettingBeforeTheRowsChange() {
        var order = new List<string>();
        _page.EntriesResetting += () => order.Add("resetting");
        _page.VisibleEntries.CollectionChanged += (_, _) => order.Add("reset");

        _page.NameSort.SortCommand.Execute(null);

        Assert.Equal(["resetting", "reset"], order);
    }

    private List<FileEntry> All => (List<FileEntry>)typeof(FileExplorerViewModel)
        .GetField("_allEntries", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_page)!;

    // The constructor parses a glyph, which needs a render backend; the rules under test read only these.
    private static FileEntry Folder(string name) {
        var entry = (FileEntry)RuntimeHelpers.GetUninitializedObject(typeof(FileEntry));
        Set(entry, nameof(FileEntry.Name), name);
        Set(entry, nameof(FileEntry.FullPath), name);
        Set(entry, nameof(FileEntry.IsDirectory), true);
        return entry;
    }

    private static void Set(FileEntry entry, string property, object value) => typeof(FileEntry)
        .GetField($"<{property}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
        .SetValue(entry, value);
}
