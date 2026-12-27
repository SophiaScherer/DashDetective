using DashDetective.Tabs.Storage;
using Xunit;

namespace DashDetective.Tests.Tabs.Storage;

/// <summary>Covers <see cref="PartitionsTableLayout"/>: the Partitions panel's minimum width is the
/// authored 440 at 100 % text and grows and shrinks with the text scale, and an unusable scale reads as
/// 100 %. Sizes are passed in, never measured.</summary>
public class PartitionsTableLayoutTests {
    [Fact]
    public void MinWidth_OneHundredPercent_IsTheAuthoredFloor() {
        Assert.Equal(440, PartitionsTableLayout.MinWidth(1));
    }

    [Fact]
    public void MinWidth_LargerText_GrowsInProportion() {
        Assert.Equal(660, PartitionsTableLayout.MinWidth(1.5));
        Assert.Equal(880, PartitionsTableLayout.MinWidth(2));
    }

    [Fact]
    public void MinWidth_SmallerText_Shrinks() {
        Assert.True(PartitionsTableLayout.MinWidth(0.8) < PartitionsTableLayout.BaseMinWidth);
    }

    [Fact]
    public void MinWidth_UnusableScale_ActsAsOneHundredPercent() {
        Assert.Equal(440, PartitionsTableLayout.MinWidth(0));
        Assert.Equal(440, PartitionsTableLayout.MinWidth(double.NaN));
    }

    [Fact]
    public void ScaleOf_HeaderAtReferenceSize_IsOne() {
        Assert.Equal(1, PartitionsTableLayout.ScaleOf(PartitionsTableLayout.ReferenceFontSize));
        Assert.Equal(1.5, PartitionsTableLayout.ScaleOf(18));
    }

    [Fact]
    public void ScaleOf_UnusableSize_IsOne() {
        Assert.Equal(1, PartitionsTableLayout.ScaleOf(0));
        Assert.Equal(1, PartitionsTableLayout.ScaleOf(double.NaN));
    }
}
