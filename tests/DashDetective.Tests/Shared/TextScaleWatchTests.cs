using DashDetective.Shared;
using Xunit;

namespace DashDetective.Tests.Shared;

/// <summary>Covers <see cref="TextScaleWatch.ScaleOf"/>: the Caption rung at its 100 % size is a scale
/// of 1, larger sizes scale in proportion, and an unusable size reads as 1 rather than hiding columns.</summary>
public class TextScaleWatchTests {
    [Fact]
    public void ScaleOf_ReferenceSize_IsOne() {
        Assert.Equal(1, TextScaleWatch.ScaleOf(TextScaleWatch.ReferenceFontSize));
    }

    [Fact]
    public void ScaleOf_LargerCaption_ScalesInProportion() {
        Assert.Equal(1.5, TextScaleWatch.ScaleOf(18));
        Assert.Equal(2, TextScaleWatch.ScaleOf(24));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ScaleOf_UnusableSize_IsOne(double size) {
        Assert.Equal(1, TextScaleWatch.ScaleOf(size));
    }
}
