using Avalonia.Input;
using DashDetective.Tabs.FileExplorer;
using Xunit;

namespace DashDetective.Tests.Tabs.FileExplorer;

/// <summary>Where each movement key puts the file list's selection: clamped at both ends, starting at the
/// top when nothing is selected, and null for anything that is not a movement key.</summary>
public class FileListKeysTests {
    [Theory]
    [InlineData(Key.Down, 5, 6)]
    [InlineData(Key.Up, 5, 4)]
    [InlineData(Key.Down, 99, 99)]
    [InlineData(Key.Up, 0, 0)]
    [InlineData(Key.Home, 50, 0)]
    [InlineData(Key.End, 50, 99)]
    [InlineData(Key.PageDown, 50, 59)]
    [InlineData(Key.PageUp, 50, 41)]
    [InlineData(Key.PageDown, 95, 99)]
    [InlineData(Key.PageUp, 3, 0)]
    public void Target_WithASelection_MovesAndClamps(Key key, int current, int expected) =>
        Assert.Equal(expected, FileListKeys.Target(key, current, count: 100, page: 10));

    [Theory]
    [InlineData(Key.Down, 0)]
    [InlineData(Key.Up, 0)]
    [InlineData(Key.PageDown, 0)]
    [InlineData(Key.End, 99)]
    public void Target_WithNothingSelected_StartsAtTheTopExceptForEnd(Key key, int expected) =>
        Assert.Equal(expected, FileListKeys.Target(key, current: -1, count: 100, page: 10));

    [Theory]
    [InlineData(Key.Down, 40)]
    [InlineData(Key.Up, 40)]
    [InlineData(Key.PageDown, 40)]
    [InlineData(Key.Home, 0)]
    [InlineData(Key.End, 99)]
    public void Target_NothingSelectedButARowFocused_SelectsThatRow(Key key, int expected) =>
        Assert.Equal(expected, FileListKeys.Target(key, current: -1, count: 100, page: 10, start: 40));

    [Fact]
    public void Target_PageSmallerThanTwoRows_StillMovesOne() =>
        Assert.Equal(6, FileListKeys.Target(Key.PageDown, current: 5, count: 100, page: 0));

    [Theory]
    [InlineData(Key.Enter, 100)]
    [InlineData(Key.Left, 100)]
    [InlineData(Key.Down, 0)]
    public void Target_OtherKeyOrEmptyList_IsNull(Key key, int count) =>
        Assert.Null(FileListKeys.Target(key, current: -1, count, page: 10));
}
