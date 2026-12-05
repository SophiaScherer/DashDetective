using DashDetective.Services.Accessibility;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace DashDetective.Tests.Services.Accessibility;

/// <summary>Covers the text ladder's table — the arithmetic over it is <c>ScaleRange</c>'s — and the two
/// ways it can silently rot: a token whose default drifts from Dimensions.axaml, and a view that goes
/// back to an authored literal.</summary>
public class TextScaleTests {
    [Fact]
    public void Sizes_ScaleEveryStepTogether() {
        var doubled = TextScale.Sizes(200);

        Assert.Equal(TextScale.BaseSizes.Count, doubled.Count);
        foreach (var (key, size) in TextScale.BaseSizes)
            Assert.Equal(size * 2, doubled[key]);
    }

    /// <summary>The range now reaches below 100%, and the table has to shrink as readily as it grows.</summary>
    [Fact]
    public void Sizes_BelowOneHundred_ShrinkEveryStepTogether() {
        var smaller = TextScale.Sizes(ScaleRange.MinPercent);

        foreach (var (key, size) in TextScale.BaseSizes)
            Assert.Equal(size * 0.8, smaller[key]);
    }

    /// <summary>100% has to be the authored ladder untouched — that is the rule every option on the
    /// Accessibility card follows, and the one this sweep could most easily break.</summary>
    [Fact]
    public void Sizes_AtOneHundredAreTheAuthoredSizes() =>
        Assert.Equal(TextScale.BaseSizes, TextScale.Sizes(100));

    /// <summary>The ladder was rebalanced by a factor and rounded to 0.5, which is exactly how two
    /// neighbouring steps land on one value and quietly flatten a hierarchy. Declaration order in
    /// Dimensions.axaml is the ladder's order, so it is what has to ascend.</summary>
    [Fact]
    public void Dimensions_DeclaresTheLadderStrictlyIncreasing() {
        var declared = Regex.Matches(File.ReadAllText(Dimensions()),
                                     @"x:Key=""TextSize\w+"">([0-9.]+)<")
                            .Select(m => double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture))
                            .ToList();

        Assert.Equal(TextScale.BaseSizes.Count, declared.Count);
        for (var i = 1; i < declared.Count; i++)
            Assert.True(declared[i] > declared[i - 1],
                        $"Step {i} ({declared[i]}) does not exceed the one below it ({declared[i - 1]}).");
    }

    /// <summary>The table is a C# mirror of Dimensions.axaml's ladder, as <c>UiScale</c> mirrors the
    /// popup size. Nothing else would catch a token's default drifting from the one it scales.</summary>
    [Fact]
    public void BaseSizes_MatchTheDimensionsDefaults() {
        var dimensions = File.ReadAllText(Dimensions());

        foreach (var (key, size) in TextScale.BaseSizes) {
            // Invariant: a comma decimal separator would look for "12,5" and never find it.
            var authored = size.ToString(CultureInfo.InvariantCulture);
            Assert.Contains($"<sys:Double x:Key=\"{key}\">{authored}</sys:Double>",
                            dimensions, StringComparison.Ordinal);
        }
    }

    /// <summary>And the other direction, so a token added to the XAML alone cannot go unscaled.</summary>
    [Fact]
    public void DimensionsDeclaresNoTokenTheLadderDoesNotScale() {
        var declared = Regex.Matches(File.ReadAllText(Dimensions()),
                                     @"x:Key=""(TextSize\w+)""")
                            .Select(m => m.Groups[1].Value);

        foreach (var key in declared)
            Assert.True(TextScale.BaseSizes.ContainsKey(key),
                        $"Dimensions.axaml declares {key}, which TextScale does not scale.");
    }

    /// <summary>Text scale is the one feature that IS a sweep: a size left as a literal simply would not
    /// grow, and would do it invisibly on one page. This keeps the sweep swept, SearchField's TextSize
    /// included — it is a font size under another name, and a literal there opts three fields out.</summary>
    [Fact]
    public void NoViewAuthorsAFontSizeLiteral() {
        var offenders = new List<string>();
        var literal = new Regex(@"(Font|Text)Size=""[0-9]|Property=""(Font|Text)Size"" Value=""[0-9]");

        foreach (var file in Directory.EnumerateFiles(Source(), "*.axaml", SearchOption.AllDirectories)) {
            var text = File.ReadAllText(file);
            if (literal.IsMatch(text))
                offenders.Add(Path.GetFileName(file));
        }

        Assert.Empty(offenders);
    }

    /// <summary>A fixed line height under a scaled font is a line box the text outgrows: Help's 19px lines
    /// overlapped once body text passed 19px. Extra spacing goes in LineSpacing, which adds to the font's
    /// own line box.</summary>
    [Fact]
    public void NoViewAuthorsALineHeightLiteral() {
        var offenders = new List<string>();
        var literal = new Regex(@"LineHeight=""[0-9]|Property=""LineHeight"" Value=""[0-9]");

        foreach (var file in Directory.EnumerateFiles(Source(), "*.axaml", SearchOption.AllDirectories)) {
            if (literal.IsMatch(File.ReadAllText(file)))
                offenders.Add(Path.GetFileName(file));
        }

        Assert.Empty(offenders);
    }

    private static string Dimensions() => Path.Combine(Source(), "Shared/Styles/Dimensions.axaml");

    /// <summary>Walks up to the repository from this file's own compile-time path, as
    /// <c>UiScaleTests</c> does: anchoring to the binaries breaks under <c>--artifacts-path</c>.</summary>
    private static string Source([CallerFilePath] string thisFile = "") {
        var dir = new DirectoryInfo(Path.GetDirectoryName(thisFile)!);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DashDetective.sln")))
            dir = dir.Parent;

        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "DashDetective", "src");
    }
}
