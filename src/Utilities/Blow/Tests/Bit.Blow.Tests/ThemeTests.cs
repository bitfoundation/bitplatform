using System.Text.RegularExpressions;

namespace Bit.Blow.Tests;

/// <summary>
/// Tests over the stylesheet itself. A colour hard-coded into an add-on cannot be caught by
/// rendering - it looks perfectly fine in the light theme, and only turns into a white control
/// bar sitting on a dark canvas for the people using the dark one. The only place to catch it
/// is where it is written.
/// </summary>
[TestClass]
public class ThemeTests
{
    private static readonly string Css = ReadStylesheet();

    private static string ReadStylesheet()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var path = Path.Combine(dir.FullName, "Bit.Blow", "Styles", "bit-blow.css");
            if (File.Exists(path)) return File.ReadAllText(path);
            dir = dir.Parent;
        }
        throw new FileNotFoundException("Could not find bit-blow.css above " + AppContext.BaseDirectory);
    }

    /// <summary>The stylesheet with its custom-property declarations removed.</summary>
    private static string RulesOnly() => string.Join(
        '\n',
        Css.Split('\n').Where(line => !line.TrimStart().StartsWith("--bit-blow-", StringComparison.Ordinal)));

    [TestMethod]
    public void NoRuleHardCodesAColour()
    {
        // Every colour belongs in a --bit-blow-* property, or a colour mode cannot reach it.
        var literals = Regex.Matches(RulesOnly(), @":[^;{}]*(#[0-9a-fA-F]{3,8}\b|\brgba?\()")
            .Select(m => m.Value.Trim())
            .ToList();

        Assert.IsTrue(literals.Count == 0, "colours must go through a --bit-blow-* property, but these rules hard-code one:\n  "
            + string.Join("\n  ", literals));
    }

    [TestMethod]
    // The chrome drawn over the canvas: if the dark theme misses any of these, that piece stays
    // light while everything around it goes dark.
    [DataRow("--bit-blow-surface")]
    [DataRow("--bit-blow-surface-hover")]
    [DataRow("--bit-blow-surface-muted")]
    [DataRow("--bit-blow-surface-muted-hover")]
    [DataRow("--bit-blow-surface-translucent")]
    [DataRow("--bit-blow-border")]
    [DataRow("--bit-blow-border-subtle")]
    [DataRow("--bit-blow-text")]
    [DataRow("--bit-blow-text-muted")]
    [DataRow("--bit-blow-shadow")]
    [DataRow("--bit-blow-group-bg")]
    [DataRow("--bit-blow-group-border")]
    [DataRow("--bit-blow-bg")]
    [DataRow("--bit-blow-node-bg")]
    [DataRow("--bit-blow-node-border")]
    [DataRow("--bit-blow-node-color")]
    [DataRow("--bit-blow-node-selected")]
    [DataRow("--bit-blow-node-input-border")]
    [DataRow("--bit-blow-node-output-border")]
    [DataRow("--bit-blow-edge-stroke")]
    [DataRow("--bit-blow-edge-selected")]
    [DataRow("--bit-blow-connection-stroke")]
    [DataRow("--bit-blow-handle-bg")]
    public void TheDarkThemeOverridesEveryThemeableProperty(string property)
    {
        Assert.Contains(property, DarkBlock(), StringComparison.Ordinal);
        Assert.Contains(property, SystemBlock(), StringComparison.Ordinal);
    }

    [TestMethod]
    public void TheExplicitAndSystemDarkThemesStayInStep()
    {
        // Two copies of a palette are two things to keep in step, and one of them will be
        // forgotten. Both blocks must therefore assign the same properties from the same source.
        var dark = Assignments(DarkBlock());
        var system = Assignments(SystemBlock());

        Assert.AreSequenceEqual(dark, system);
    }

    [TestMethod]
    public void EveryPropertyTheThemeOverridesHasALightDefault()
    {
        // A property assigned only in the dark block resolves to nothing in the light one, and
        // whatever uses it silently loses its colour.
        var root = Block(@"\.bit-blow \{");
        foreach (var (property, _) in Assignments(DarkBlock()))
        {
            Assert.Contains(property + ":", root, StringComparison.Ordinal);
        }
    }

    [TestMethod]
    public void TheDarkPaletteIsWrittenDownOnlyOnce()
    {
        // The two theme blocks copy a palette defined on the root, rather than each spelling the
        // colours out; otherwise "in step" above is something a human has to maintain by hand.
        foreach (var a in Assignments(DarkBlock())) Assert.StartsWith("var(--bit-blow-dark-", a.Value);
    }

    [TestMethod]
    public void TheHandleStatesEachHaveTheirOwnColour()
    {
        // Valid, rejected, and "this is where the drag came from" are three different things to
        // tell the user, so they cannot share one colour.
        Assert.Contains("--bit-blow-handle-valid:", Css, StringComparison.Ordinal);
        Assert.Contains("--bit-blow-handle-invalid:", Css, StringComparison.Ordinal);
        Assert.Contains(".bit-blow-handle-connectingfrom", Css, StringComparison.Ordinal);
    }

    [TestMethod]
    public void HandleStatesAreTellableApartWithoutColour()
    {
        // Green against red is the pair a colour-blind user is most likely to confuse, so the states also differ
        // in shape and contrast: a ring on a handle that would accept, a dimmed handle that would not.
        StringAssert.Matches(Css, new Regex(@"\.bit-blow-handle-valid \{[^}]*box-shadow:"));
        StringAssert.Matches(Css, new Regex(@"\.bit-blow-handle-invalid:hover \{[^}]*opacity:"));
    }

    [TestMethod]
    public void AnimatedEdgesStopUnderReducedMotion()
    {
        var media = Regex.Match(Css, @"@media \(prefers-reduced-motion: reduce\) \{(?<body>[^@]*?)\n\}");
        Assert.IsTrue(media.Success, "no prefers-reduced-motion rule");
        StringAssert.Contains(media.Groups["body"].Value, ".bit-blow-edge.animated");
        StringAssert.Contains(media.Groups["body"].Value, "animation: none");

        // The app can force it, and can opt back out of what the operating system asked for.
        StringAssert.Contains(Css, ".bit-blow.bit-blow-reduce-motion .bit-blow-edge.animated");
        StringAssert.Contains(media.Groups["body"].Value, ":not(.bit-blow-allow-motion)");
    }

    [TestMethod]
    [DataRow(".bit-blow-edge-path {")]
    [DataRow(".bit-blow-node.selected {")]
    [DataRow(".bit-blow-handle {")]
    [DataRow(".bit-blow-selection {")]
    public void ForcedColoursMapTheSvgAndShadowDrawnPartsOntoTheSystemPalette(string selector)
    {
        // Forced colours replace the colours of HTML but not SVG strokes or box shadows, which is exactly how
        // edges, handles and selection are drawn.
        var start = Css.IndexOf("@media (forced-colors: active)", StringComparison.Ordinal);
        Assert.IsGreaterThanOrEqualTo(0, start, "no forced-colors rule");
        StringAssert.Contains(Css[start..], selector);
    }

    [TestMethod]
    public void HandlesKeepAMinimumHitSizeOnScreen()
    {
        StringAssert.Contains(Css, "--bit-blow-handle-hit-size:");
        StringAssert.Matches(Rule(@"\.bit-blow-handle::before \{"),
            new Regex(@"width: max\(100%, calc\(var\(--bit-blow-handle-hit-size\) / var\(--bit-blow-zoom, 1\)\)\)"));
    }

    [TestMethod]
    public void NoRuleHardCodesAFontFamily()
    {
        // Text in nodes and labels takes the page's font, so an app with its own font does not have to set it again on
        // every node. A font shorthand always names a family, so neither it nor font-family may appear in a rule.
        var declarations = Regex.Matches(Css, @"(?<![\w-])font(-family)?\s*:[^;{}]*")
            .Select(m => m.Value.Trim())
            .ToList();

        Assert.IsTrue(declarations.Count == 0, "nodes and labels must inherit the page's font family, but these rules set one:\n  "
            + string.Join("\n  ", declarations));
    }

    [TestMethod]
    [DataRow(@"\.bit-blow-node \{", "12px")]
    [DataRow(@"\.bit-blow-edge-label \{", "11px")]
    public void NodesAndEdgeLabelsKeepTheirOwnFontSize(string selector, string size)
    {
        StringAssert.Contains(Rule(selector), "font-size: " + size + ";");
    }

    [TestMethod]
    [DataRow(@"\.bit-blow-node \{", "normal")]
    [DataRow(@"\.bit-blow-edge-label \{", "normal")]
    [DataRow(@"\.bit-blow-node\.bit-blow-run-failed::before,", "bold")]
    public void NodesAndEdgeLabelsDoNotInheritTheWeightOrSlantAroundTheCanvas(string selector, string weight)
    {
        // Only the family is the page's. A canvas inside a <th>, <strong>, <em> or a bold card header would otherwise
        // draw every node and label bold or italic, which the font shorthand these rules used to set never allowed.
        var rule = Rule(selector);

        StringAssert.Contains(rule, "font-weight: " + weight + ";");
        StringAssert.Contains(rule, "font-style: normal;");
        StringAssert.Contains(rule, "font-variant: normal;");
        StringAssert.Contains(rule, "font-stretch: normal;");
    }

    [TestMethod]
    public void TheNodeErrorBadgeDoesNotInheritTheSlantAroundTheCanvas()
    {
        var badges = Regex.Matches(Css, @"content: ""!"";[^}]*").Select(m => m.Value).ToList();

        Assert.AreEqual(1, badges.Count);
        StringAssert.Contains(badges[0], "font-style: normal;");
        StringAssert.Contains(badges[0], "font-variant: normal;");
        StringAssert.Contains(badges[0], "font-stretch: normal;");
    }

    // ---- helpers ----

    /// <summary>The body of the first rule whose selector matches.</summary>
    private static string Rule(string selectorPattern) => Block(selectorPattern);

    private static string DarkBlock() => Block(@"\.bit-blow-dark \{");

    private static string SystemBlock() => Block(@"\.bit-blow-system \{");

    /// <summary>The body of the first rule whose selector matches, up to its closing brace.</summary>
    private static string Block(string selectorPattern)
    {
        var start = Regex.Match(Css, selectorPattern);
        Assert.IsTrue(start.Success, $"no rule matching {selectorPattern} in the stylesheet");

        var from = start.Index + start.Length;
        var end = Css.IndexOf('}', from);
        Assert.IsTrue(end > from, $"rule {selectorPattern} is not closed");

        return Css[from..end];
    }

    private static List<(string Property, string Value)> Assignments(string block) =>
        Regex.Matches(block, @"(--bit-blow-[a-z-]+)\s*:\s*([^;]+);")
            .Select(m => (m.Groups[1].Value, m.Groups[2].Value.Trim()))
            .OrderBy(a => a.Item1, StringComparer.Ordinal)
            .ToList();
}
