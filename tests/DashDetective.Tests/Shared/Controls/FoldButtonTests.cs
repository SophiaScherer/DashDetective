using Avalonia.Automation;
using DashDetective.Shared.Controls;
using Xunit;

namespace DashDetective.Tests.Shared.Controls;

/// <summary>
/// Pins the fold chevron's UI Automation state: an expanded widget reports Expanded and a folded one
/// Collapsed, so a screen reader hears the difference.
/// </summary>
public class FoldButtonTests {
    [Theory]
    [InlineData(true, ExpandCollapseState.Expanded)]
    [InlineData(false, ExpandCollapseState.Collapsed)]
    public void StateFor_ExpandedFlag_MapsToPatternState(bool expanded, ExpandCollapseState expected) =>
        Assert.Equal(expected, FoldButton.StateFor(expanded));
}
