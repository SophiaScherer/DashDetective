using DashDetective.Shared.Layout;
using Xunit;

namespace DashDetective.Tests.Shared.Layout;

/// <summary>
/// The contract <see cref="KeyValuePanel"/> holds between its two children: a key wraps rather than push
/// its value out of the row, and gives up no more than 40 % of it to a long value.
/// </summary>
public class KeyValuePanelTests {
    [Theory]
    [InlineData(308, 8, 60, 240)]   // A short value keeps its width; the key has the rest.
    [InlineData(308, 8, 500, 180)]  // A long value is guaranteed its share, and wraps in it.
    [InlineData(308, 8, 0, 300)]
    [InlineData(4, 8, 60, 0)]
    [InlineData(0, 8, 60, 0)]
    public void KeyCap_Row_LeavesTheValueItsShare(double available, double gap, double value, double expected) =>
        Assert.Equal(expected, KeyValuePanel.KeyCap(available, gap, value));

    [Fact]
    public void KeyCap_UnboundedRow_NeverWrapsTheKey() =>
        Assert.Equal(double.PositiveInfinity, KeyValuePanel.KeyCap(double.PositiveInfinity, 8, 60));
}
