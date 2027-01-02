using DashDetective.Tabs.Processes;
using System.Collections.Generic;
using System.ComponentModel;
using Xunit;

namespace DashDetective.Tests.Tabs.Processes;

/// <summary>Pins what a row's checkbox and chevron announce: the process, its PID, and the action the
/// control would take now.</summary>
public class ProcessRowNameTests {
    private static ProcessInfo Info(int pid, string name) =>
        new(pid, 0, name, "Running", 0, 0, 1, ProcessCategory.App, 0, 0);

    private static ProcessRow Row() => new(Info(1234, "chrome.exe"), depth: 0, hasChildren: true, isExpanded: false);

    private static List<string?> Changes(INotifyPropertyChanged source) {
        var changes = new List<string?>();
        source.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        return changes;
    }

    [Fact]
    public void RowNames_Unselected_NameTheActionProcessAndPid() {
        var row = Row();

        Assert.Equal("Select chrome.exe, PID 1234", row.SelectName);
        Assert.Equal("Expand chrome.exe, PID 1234", row.ExpandName);
    }

    [Fact]
    public void RowNames_SelectedAndExpanded_FlipAndNotify() {
        var row = Row();
        var changes = Changes(row);

        row.IsSelected = true;
        row.IsExpanded = true;

        Assert.Equal("Deselect chrome.exe, PID 1234", row.SelectName);
        Assert.Equal("Collapse chrome.exe, PID 1234", row.ExpandName);
        Assert.Contains(nameof(ProcessRow.SelectName), changes);
        Assert.Contains(nameof(ProcessRow.ExpandName), changes);
    }

    [Fact]
    public void Update_SameProcess_RaisesNoNameChange() {
        var row = Row();
        var changes = Changes(row);

        row.Update(Info(1234, "chrome.exe"), depth: 0, hasChildren: true, isExpanded: false);

        Assert.DoesNotContain(nameof(ProcessRow.SelectName), changes);
        Assert.DoesNotContain(nameof(ProcessRow.ExpandName), changes);
    }

    [Fact]
    public void Update_ReusedPid_NotifiesBothNames() {
        var row = Row();
        var changes = Changes(row);

        row.Update(Info(1234, "notepad.exe"), depth: 0, hasChildren: true, isExpanded: false);

        Assert.Contains(nameof(ProcessRow.SelectName), changes);
        Assert.Contains(nameof(ProcessRow.ExpandName), changes);
    }
}
