using DashDetective.Tabs.Processes;
using System.Collections.Generic;
using Xunit;

namespace DashDetective.Tests.Tabs.Processes;

/// <summary>Covers <see cref="ProcessTableLayout"/>: every column is always present, the definitions
/// follow the order they are asked for, the minimum table width below which the table scrolls
/// sideways rather than dropping one, and when the filter row stacks and the chevron slot widens.</summary>
public class ProcessTableLayoutTests {
    [Fact]
    public void Definitions_InDeclaredOrder_KeepAllSevenColumns() {
        Assert.Equal("2.4*,0.7*,1.35*,0.85*,0.85*,0.85*,0.85*",
                     ProcessTableLayout.Definitions(ProcessColumns.DefaultOrder));
    }

    [Fact]
    public void Definitions_FollowTheOrderTheyAreGiven() {
        // The weights travel with their columns, so a dragged column keeps the width it had.
        IReadOnlyList<ProcessColumnId> order = new[] {
            ProcessColumnId.Name, ProcessColumnId.Cpu, ProcessColumnId.Pid,
            ProcessColumnId.Status, ProcessColumnId.Memory, ProcessColumnId.Disk, ProcessColumnId.Gpu,
        };

        Assert.Equal("2.4*,0.85*,0.7*,1.35*,0.85*,0.85*,0.85*", ProcessTableLayout.Definitions(order));
    }

    [Fact]
    public void Definitions_AlwaysHaveOneSlotPerColumn() {
        Assert.Equal(ProcessColumns.Count,
                     ProcessTableLayout.Definitions(ProcessColumns.DefaultOrder).Split(',').Length);
    }

    [Fact]
    public void MinTableWidth_ClearsEveryColumnMinimum() {
        // At exactly the minimum width, the weighted split must still give every column at least the
        // width ProcessColumns asks for — that is what makes it the scroll threshold.
        var order = ProcessColumns.DefaultOrder;
        var content = ProcessTableLayout.MinTableWidth - ProcessTableLayout.Spacing * (order.Count - 1);
        var total = 0d;
        foreach (var id in order)
            total += ProcessColumns.WeightOf(id);

        foreach (var id in order) {
            var share = content * ProcessColumns.WeightOf(id) / total;
            Assert.True(share >= ProcessColumns.MinWidthOf(id) - 0.001,
                        $"{id} got {share}, needs {ProcessColumns.MinWidthOf(id)}");
        }
    }

    [Fact]
    public void MinTableWidth_IsDrivenByTheTightestColumn() {
        // CPU has the worst minimum-to-weight ratio (72 / 0.85), so it is what sets the threshold.
        Assert.Equal(72d / 0.85 * 7.85 + 24, ProcessTableLayout.MinTableWidth, 3);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.5)]
    [InlineData(2)]
    public void MinTableWidthAt_StatusColumn_HoldsNotResponding(double scale) {
        // "Not responding" measures 102px at 100 % text, and the rows lay their columns out inside 46px of
        // padding and scrollbar gutter that the floor does not count.
        var content = ProcessTableLayout.MinTableWidthAt(scale) - 46 -
                      ProcessTableLayout.Spacing * (ProcessColumns.Count - 1);
        var total = 0d;
        foreach (var id in ProcessColumns.DefaultOrder)
            total += ProcessColumns.WeightOf(id);

        Assert.True(content * ProcessColumns.WeightOf(ProcessColumnId.Status) / total >= 102 * scale);
    }

    [Theory]
    [InlineData(559, 1, true)]
    [InlineData(560, 1, false)]
    [InlineData(839, 1.5, true)]
    [InlineData(840, 1.5, false)]
    [InlineData(0, 2, false)]
    public void StacksFilterRow_BelowTheScaledBreakpoint(double width, double scale, bool stacks) {
        Assert.Equal(stacks, ProcessTableLayout.StacksFilterRow(width, scale));
    }

    [Theory]
    [InlineData(1, 16)]
    [InlineData(1.5, 16)]
    [InlineData(2, 20)]
    public void ChevronSlotWidth_WidensOnlyOnceTheGlyphOutgrowsIt(double scale, double width) {
        Assert.Equal(width, ProcessTableLayout.ChevronSlotWidth(scale));
    }

    [Fact]
    public void MinTableWidthAt_OneHundredPercent_IsTheAuthoredFloor() {
        Assert.Equal(ProcessTableLayout.MinTableWidth, ProcessTableLayout.MinTableWidthAt(1), 3);
    }

    [Fact]
    public void MinTableWidthAt_LargerText_ScalesTheColumnsButNotTheGaps() {
        var gaps = ProcessTableLayout.Spacing * (ProcessColumns.Count - 1);
        var columns = ProcessTableLayout.MinTableWidth - gaps;

        Assert.Equal(columns * 1.5 + gaps, ProcessTableLayout.MinTableWidthAt(1.5), 3);
        Assert.Equal(columns * 2 + gaps, ProcessTableLayout.MinTableWidthAt(2), 3);
    }

    [Fact]
    public void MinTableWidthAt_UnusableScale_ActsAsOneHundredPercent() {
        Assert.Equal(ProcessTableLayout.MinTableWidth, ProcessTableLayout.MinTableWidthAt(0), 3);
        Assert.Equal(ProcessTableLayout.MinTableWidth, ProcessTableLayout.MinTableWidthAt(double.NaN), 3);
    }
}
