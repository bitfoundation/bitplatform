using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.AccentColorSwitcher;

[TestClass]
public sealed class BitAccentColorSsrTests
{
    // The second of the DefaultAccents, standing in here for "a configured accent that is not the
    // neutral one". Read off the preset rather than spelled out, so a retune of the preset cannot
    // leave these tests asserting on a hex nothing offers any more.
    private static readonly string PurpleToken = BitAccentColorPresets.Purple.TrimStart('#').ToLowerInvariant();

    [TestMethod]
    public void InlineHeadScriptWrapsTheBodyInAScriptElement()
    {
        var script = BitAccentColorSsr.InlineHeadScript;

        StringAssert.StartsWith(script, "<script>", StringComparison.Ordinal,
            "InlineHeadScript must be drop-in <head> markup, so it has to carry its own script element.");
        StringAssert.EndsWith(script, "</script>", StringComparison.Ordinal);
        StringAssert.Contains(script, BitAccentColorSsr.InlineHeadScriptBody, StringComparison.Ordinal,
            "The wrapped body and the raw body must be the same script, or the two APIs drift apart.");
    }

    [TestMethod]
    public void BuildInlineHeadScriptWithoutNonceEqualsTheDefaultProperty()
    {
        Assert.AreEqual(BitAccentColorSsr.InlineHeadScript, BitAccentColorSsr.BuildInlineHeadScript(null));
        Assert.AreEqual(BitAccentColorSsr.InlineHeadScript, BitAccentColorSsr.BuildInlineHeadScript(string.Empty));
        Assert.AreEqual(BitAccentColorSsr.InlineHeadScript, BitAccentColorSsr.BuildInlineHeadScript("   "));
    }

    [TestMethod]
    public void BuildInlineHeadScriptEmitsAnEncodedNonceAttribute()
    {
        var script = BitAccentColorSsr.BuildInlineHeadScript("abc123");
        StringAssert.StartsWith(script, "<script nonce=\"abc123\">", StringComparison.Ordinal);

        // A tampered nonce must not be able to break out of the attribute context.
        var tampered = BitAccentColorSsr.BuildInlineHeadScript("x\"><script>alert(1)</script>");
        StringAssert.Contains(tampered, "nonce=\"x&quot;&gt;&lt;script&gt;", StringComparison.Ordinal,
            "The nonce must be HTML-attribute-encoded so it cannot inject markup.");
    }

    [TestMethod]
    public void InlineHeadScriptBodyReferencesTheNamesFromBitAccentColorNames()
    {
        // The script and BitAccentColor.ts read the same attribute and stores; sourcing the names
        // from BitAccentColorNames is what keeps a rename from silently breaking persistence.
        var body = BitAccentColorSsr.InlineHeadScriptBody;

        StringAssert.Contains(body, $"'{BitAccentColorNames.StorageKey}'", StringComparison.Ordinal);
        StringAssert.Contains(body, $"'{BitAccentColorNames.CookieName}'", StringComparison.Ordinal);
        StringAssert.Contains(body, $"'{BitAccentColorNames.CssStorageKey}'", StringComparison.Ordinal);
        StringAssert.Contains(body, $"'{BitAccentColorNames.Attribute}'", StringComparison.Ordinal);
        StringAssert.Contains(body, $"'{BitAccentColorNames.StyleElementId}'", StringComparison.Ordinal);
    }

    [TestMethod,
        DataRow("#8764B8", "bit-accent=\"8764b8\"", DisplayName = "A #-prefixed hex is stripped and lower-cased"),
        DataRow("8764b8", "bit-accent=\"8764b8\"", DisplayName = "A bare hex token passes through"),
        DataRow("  #CA5010  ", "bit-accent=\"ca5010\"", DisplayName = "Whitespace is trimmed"),
        DataRow("abc", "bit-accent=\"abc\"", DisplayName = "A 3-digit hex is valid"),
        DataRow(null, "", DisplayName = "Null means no preference"),
        DataRow("", "", DisplayName = "Blank means no preference"),
        DataRow("not-a-color", "", DisplayName = "A non-hex value is rejected"),
        DataRow("8764b", "", DisplayName = "A wrong-length hex is rejected"),
        DataRow("\"><script>alert(1)</script>", "", DisplayName = "Markup injection is rejected"),
        DataRow("8764b8\" onload=\"x", "", DisplayName = "Attribute breakout is rejected")]
    public void BuildRootAccentAttributesValidatesThePersistedValue(string? persisted, string expected)
    {
        // The cookie is visitor-editable, so anything that is not a plain hex token must be treated
        // as "nothing stored" rather than emitted into the document.
        Assert.AreEqual(expected, BitAccentColorSsr.BuildRootAccentAttributes(persisted));
    }

    [TestMethod,
        DataRow("#8764B8", DisplayName = "Stored accent"),
        DataRow(null, DisplayName = "No stored accent"),
        DataRow("garbage", DisplayName = "Tampered accent")]
    public void BuildRootAccentAttributeMapMatchesTheStringOverload(string? persisted)
    {
        var text = BitAccentColorSsr.BuildRootAccentAttributes(persisted);
        var map = BitAccentColorSsr.BuildRootAccentAttributeMap(persisted);

        if (text.Length == 0)
        {
            Assert.AreEqual(0, map.Count, "Both overloads are built from the same resolution, so they cannot disagree on emptiness.");
        }
        else
        {
            Assert.AreEqual(1, map.Count);
            var token = map[BitAccentColorNames.Attribute] as string;
            Assert.AreEqual(text, $"{BitAccentColorNames.Attribute}=\"{token}\"",
                "Both overloads are built from the same resolution, so they cannot drift apart.");
        }
    }

    [TestMethod]
    public void BuildStaticCssScopesEveryNonDefaultAccentAndSkipsThePackagedPrimary()
    {
        var css = BitAccentColorSsr.BuildStaticCss();

        foreach (var item in BitAccentColorSwitcher.DefaultAccents)
        {
            var token = item.Color.TrimStart('#').ToLowerInvariant();
            var darkScope = $":root:root[{BitAccentColorNames.Attribute}=\"{token}\"][{BitThemeAttributeNames.Theme}$=dark]";
            var lightScope = $":root:root[{BitAccentColorNames.Attribute}=\"{token}\"]:not([{BitThemeAttributeNames.Theme}$=dark])";

            if (string.Equals(item.Color, BitAccentColorPresets.Blue, StringComparison.OrdinalIgnoreCase))
            {
                // Blue is the packaged palette's own primary: emitting rules for it would only
                // bloat the stylesheet to repaint what the packaged CSS already paints.
                Assert.IsFalse(css.Contains(darkScope, StringComparison.Ordinal), "The packaged primary needs no override.");
            }
            else
            {
                StringAssert.Contains(css, darkScope, StringComparison.Ordinal,
                    $"The {item.Name} accent must have a dark-scheme rule, or dark visitors flash the packaged palette.");
                StringAssert.Contains(css, lightScope, StringComparison.Ordinal,
                    $"The {item.Name} accent must have a light-scheme rule, or light visitors flash the packaged palette.");
            }
        }
    }

    [TestMethod]
    public void BuildStaticCssHonorsACustomAccentList()
    {
        var css = BitAccentColorSsr.BuildStaticCss([new BitAccentColorItem { Name = "Crimson", Color = "#DC143C" }]);

        StringAssert.Contains(css, $"[{BitAccentColorNames.Attribute}=\"dc143c\"]", StringComparison.Ordinal);
        Assert.IsFalse(css.Contains(PurpleToken, StringComparison.Ordinal),
            "A custom accent list replaces the defaults; the default palettes must not leak in.");
    }

    [TestMethod]
    public void BuildSwatchMarkerCssRingsTheSwatchTheRootAttributeNames()
    {
        var css = BitAccentColorSsr.BuildSwatchMarkerCss();

        var purpleToken = BitAccentColorPresets.Purple.TrimStart('#').ToLowerInvariant();
        StringAssert.Contains(css, $":root[{BitAccentColorNames.Attribute}=\"{purpleToken}\"] [{BitAccentColorNames.SwatchAttribute}=\"{purpleToken}\"]", StringComparison.Ordinal,
            "The ring must key on the attribute the inline head script sets pre-paint, and on the token the swatch carries.");

        var blueToken = BitAccentColorPresets.Blue.TrimStart('#').ToLowerInvariant();
        StringAssert.Contains(css, $":root:not([{BitAccentColorNames.Attribute}]) [{BitAccentColorNames.SwatchAttribute}=\"{blueToken}\"]", StringComparison.Ordinal,
            "With no bit-accent attribute set (no override), the packaged primary's swatch must ring.");

        // The declarations mirror .bit-acs-act, which is what marks the swatch once the C# state
        // takes over at hydration - a different ring would visibly change at that moment.
        StringAssert.Contains(css, "outline:0.125rem solid var(--bit-acs-clr)", StringComparison.Ordinal);
    }

    [TestMethod]
    public void BuildSwatchMarkerCssIsNotScopedToASwitcherInstance()
    {
        // A swatch is ringed exactly when its own token is the active accent, which holds for every
        // instance offering that accent - so one rule set emitted once covers them all.
        Assert.IsFalse(BitAccentColorSsr.BuildSwatchMarkerCss().Contains("[id=", StringComparison.Ordinal));
    }

    [TestMethod]
    public void BuildStaticCssAcceptsAnAccentSpelledWithoutTheHash()
    {
        // The accents are validated with NormalizeToken, which accepts a bare token, so an Accents
        // entry may legitimately carry one - and this runs while the host page's <head> is being
        // rendered, where an ArgumentException from the palette factory takes the whole page down.
        var css = BitAccentColorSsr.BuildStaticCss([new BitAccentColorItem { Name = "Crimson", Color = "DC143C" }]);

        StringAssert.Contains(css, $"[{BitAccentColorNames.Attribute}=\"dc143c\"]", StringComparison.Ordinal);
        StringAssert.Contains(css, "--bit-clr-pri:", StringComparison.Ordinal, "The palette must actually be derived, not just scoped.");
    }

    [TestMethod]
    public void BuildStaticCssSkipsAnAccentThatIsNotHexAtAll()
    {
        var css = BitAccentColorSsr.BuildStaticCss(
        [
            null!,
            new BitAccentColorItem { Name = "Nonsense", Color = "rebeccapurple" },
            new BitAccentColorItem { Name = "Crimson", Color = "#DC143C" },
        ]);

        StringAssert.Contains(css, $"[{BitAccentColorNames.Attribute}=\"dc143c\"]", StringComparison.Ordinal,
            "One unusable entry must not cost the visitor the accents that are usable.");
        Assert.IsFalse(css.Contains("rebeccapurple", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void TheMarkerAndPrerenderCssSkipAnItemThatIsNoAccent()
    {
        BitAccentColorItem[] accents = [null!, new() { Name = "Nothing" }, new() { Name = "Crimson", Color = "#DC143C" }];

        StringAssert.Contains(BitAccentColorSsr.BuildSwatchMarkerCss(accents), "\"dc143c\"", StringComparison.Ordinal);
        Assert.IsNotNull(BitAccentColorSsr.BuildPrerenderCss("dc143c", accents));
    }

    [TestMethod]
    public void BuildPrerenderCssAcceptsAnAccentSpelledWithoutTheHash()
    {
        var css = BitAccentColorSsr.BuildPrerenderCss("dc143c", [new BitAccentColorItem { Name = "Crimson", Color = "DC143C" }]);

        Assert.IsNotNull(css, "A bare-token accent is offered like any other, so the per-request style has to derive it.");
        StringAssert.Contains(css, "--bit-clr-pri:", StringComparison.Ordinal);
    }

    [TestMethod]
    public void BuildPrerenderCssReturnsNullWhenThereIsNothingToOverride()
    {
        Assert.IsNull(BitAccentColorSsr.BuildPrerenderCss(null), "No stored accent means no override.");
        Assert.IsNull(BitAccentColorSsr.BuildPrerenderCss(BitAccentColorPresets.Blue), "The packaged primary needs no override.");
        Assert.IsNull(BitAccentColorSsr.BuildPrerenderCss("112233"),
            "A value outside the offered accents is visitor-tampered or stale and must not trigger palette derivation.");
    }

    [TestMethod]
    public void BuildPrerenderCssEmitsBothSchemesSplitOnTheThemeAttribute()
    {
        var css = BitAccentColorSsr.BuildPrerenderCss(BitAccentColorPresets.Purple);

        Assert.IsNotNull(css);
        StringAssert.Contains(css, $":root:root[{BitThemeAttributeNames.Theme}$=dark]{{", StringComparison.Ordinal,
            "The dark rule must key on the same bit-theme attribute the theme scripts set.");
        StringAssert.Contains(css, $":root:root:not([{BitThemeAttributeNames.Theme}$=dark]){{", StringComparison.Ordinal,
            "The light rule must cover every non-dark theme, or a custom-named theme paints unaccented.");
        StringAssert.Contains(css, "--bit-clr-pri:", StringComparison.Ordinal,
            "The palette must actually carry the derived tokens.");
    }

    [TestMethod]
    public void PrerenderCssGuardScriptTargetsOnlyTheServerEmittedStyle()
    {
        var script = BitAccentColorSsr.PrerenderCssGuardScript;

        StringAssert.StartsWith(script, "<script>", StringComparison.Ordinal);
        StringAssert.EndsWith(script, "</script>", StringComparison.Ordinal);

        StringAssert.Contains(script, $"getAttribute('{BitAccentColorNames.Attribute}')", StringComparison.Ordinal,
            "The guard compares against the accent the inline head script resolved onto the root element.");
        StringAssert.Contains(script, $"style[id=\"{BitAccentColorNames.StyleElementId}\"][{BitAccentColorNames.StyleAccentAttribute}]", StringComparison.Ordinal,
            "Only the marked (server-emitted) style may be dropped; the snapshot the inline head script injects carries the accent it just resolved.");
    }

    [TestMethod]
    public void BuildPrerenderCssGuardScriptEmitsAnEncodedNonceAttribute()
    {
        Assert.AreEqual(BitAccentColorSsr.PrerenderCssGuardScript, BitAccentColorSsr.BuildPrerenderCssGuardScript(null));

        StringAssert.StartsWith(BitAccentColorSsr.BuildPrerenderCssGuardScript("abc123"), "<script nonce=\"abc123\">", StringComparison.Ordinal,
            "The guard runs under the same CSP as the inline head script, so it needs the nonce as much.");

        StringAssert.Contains(BitAccentColorSsr.BuildPrerenderCssGuardScript("x\"><script>alert(1)</script>"), "nonce=\"x&quot;&gt;&lt;script&gt;", StringComparison.Ordinal,
            "The nonce must be HTML-attribute-encoded so it cannot inject markup.");
    }

    [TestMethod]
    public void BuildPrerenderCssValidatesAgainstTheProvidedAccents()
    {
        var accents = new[] { new BitAccentColorItem { Name = "Crimson", Color = "#DC143C" } };

        Assert.IsNotNull(BitAccentColorSsr.BuildPrerenderCss("dc143c", accents));
        Assert.IsNull(BitAccentColorSsr.BuildPrerenderCss(BitAccentColorPresets.Purple, accents),
            "With a custom accent list, the defaults are not offered and must not validate.");
    }

    [TestMethod]
    public void BuildStaticCssCarriesTheTokensTheAppDerives()
    {
        var css = BitAccentColorSsr.BuildStaticCss(
            Config(static context => new Dictionary<string, string> { ["--bit-clr-pri"] = context.Seed, ["--bit-clr-sec"] = context.IsDark ? "#111111" : "#eeeeee" },
                   [new BitAccentColorItem { Name = "Crimson", Color = "DC143C" }]));

        Assert.AreEqual(
            $":root:root[{BitAccentColorNames.Attribute}=\"dc143c\"][{BitThemeAttributeNames.Theme}$=dark]{{--bit-clr-pri:#dc143c;--bit-clr-sec:#111111;}}" +
            $":root:root[{BitAccentColorNames.Attribute}=\"dc143c\"]:not([{BitThemeAttributeNames.Theme}$=dark]){{--bit-clr-pri:#dc143c;--bit-clr-sec:#eeeeee;}}",
            css);
    }

    [TestMethod]
    public void TheCssIsScopedToEachDesignSystem()
    {
        BitAccentColorItem[] accents = [new() { Name = "Crimson", Color = "#DC143C" }];
        Func<BitAccentColorDerivationContext, IReadOnlyDictionary<string, string>?> derive =
            static context => new Dictionary<string, string> { ["--ds"] = $"{context.DesignSystem ?? "none"}-{(context.IsDark ? "dark" : "light")}" };

        string Rules(string root) => string.Concat(new[]
        {
            (Name: "material", Selector: "[data-design-system=\"material\"]"),
            (Name: "glass", Selector: "[data-design-system=\"glass\"]"),
            (Name: "none", Selector: ":not([data-design-system=\"material\"],[data-design-system=\"glass\"])"),
        }.Select(d => $"{root}{d.Selector}[{BitThemeAttributeNames.Theme}$=dark]{{--ds:{d.Name}-dark;}}{root}{d.Selector}:not([{BitThemeAttributeNames.Theme}$=dark]){{--ds:{d.Name}-light;}}"));

        Assert.AreEqual(Rules($":root:root[{BitAccentColorNames.Attribute}=\"dc143c\"]"),
            BitAccentColorSsr.BuildStaticCss(Config(derive, accents, "data-design-system", "material", "glass", "material", "")));
        Assert.AreEqual(Rules(":root:root"),
            BitAccentColorSsr.BuildPrerenderCss("dc143c", Config(derive, accents, "data-design-system", "material", "glass")));

        // The same delegate without the design systems, once their CSS is cached.
        var unscoped = BitAccentColorSsr.BuildStaticCss(Config(derive, accents));
        StringAssert.Contains(unscoped, "{--ds:none-dark;}", StringComparison.Ordinal);
        Assert.IsFalse(unscoped.Contains("data-design-system", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ADesignSystemTheAppDoesNotDeriveKeepsTheFactoryPalette()
    {
        var css = BitAccentColorSsr.BuildPrerenderCss(PurpleToken, Config(
            static context => context.DesignSystem is null ? null : new Dictionary<string, string> { ["--bit-clr-pri"] = "#010101" },
            null, "data-design-system", "material"))!;

        var factory = BitAccentColorSsr.BuildPrerenderCss(PurpleToken)!;
        const string other = ":not([data-design-system=\"material\"])";
        StringAssert.EndsWith(css, factory.Replace(":root:root", $":root:root{other}"), StringComparison.Ordinal);
        StringAssert.Contains(css, $"[data-design-system=\"material\"][{BitThemeAttributeNames.Theme}$=dark]{{--bit-clr-pri:#010101;}}", StringComparison.Ordinal);
    }

    [TestMethod]
    public void ADesignSystemNameCannotEscapeItsSelector()
    {
        var css = BitAccentColorSsr.BuildPrerenderCss(PurpleToken, Config(static _ => new Dictionary<string, string> { ["--x"] = "1" },
            null, "data-ds", "a\"]{}</style>\\ b"))!;

        StringAssert.Contains(css, "[data-ds=\"a\\22 \\5d \\7b \\7d \\3c \\2f style\\3e \\5c \\20 b\"]", StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("data ds")]
    [DataRow("1ds")]
    [DataRow("x]{}")]
    public void AMisspelledDesignSystemAttributeIsRejected(string attribute)
    {
        var config = Config(static _ => null, null, attribute, "material");

        Assert.ThrowsExactly<ArgumentException>(() => BitAccentColorSsr.BuildStaticCss(config));
        Assert.ThrowsExactly<ArgumentException>(() => BitAccentColorSsr.BuildPrerenderCss(PurpleToken, config));
    }

    [TestMethod]
    public void EveryDesignSystemOfTheOfferedAccentsIsCached()
    {
        var calls = 0;
        var accents = Enumerable.Range(0, 20).Select(i => new BitAccentColorItem { Color = $"#10{i:x2}40" }).ToArray();
        var config = Config(_ => { calls++; return new Dictionary<string, string> { ["--x"] = "1" }; },
                            accents, "data-ds", "a", "b", "c", "d");

        void PaintAll()
        {
            foreach (var accent in accents) BitAccentColorSsr.BuildPrerenderCss(accent.Color, config);
        }

        PaintAll();
        Assert.AreEqual(20 * 5 * 2, calls);

        PaintAll();
        Assert.AreEqual(20 * 5 * 2, calls, "An offered accent must not be derived again on every response.");
    }

    [TestMethod]
    public void ALiteralNullStaysTheDefaultAccents()
    {
        Assert.AreEqual(BitAccentColorSsr.BuildStaticCss(), BitAccentColorSsr.BuildStaticCss(null));
        Assert.AreEqual(BitAccentColorSsr.BuildPrerenderCss(PurpleToken), BitAccentColorSsr.BuildPrerenderCss(PurpleToken, null));
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(5)]
    public void TheHighContrastTokensOutrankTheFirstPaint(int designSystems)
    {
        var config = Config(static _ => new Dictionary<string, string> { ["--x"] = "1" }, null, "data-ds",
                            [.. Enumerable.Range(0, designSystems).Select(i => $"ds{i}")]);

        // Each :root, attribute selector and :not() of the generated selectors weighs one, a :not() as its heaviest argument.
        var heaviest = Regex.Matches(BitAccentColorSsr.BuildStaticCss(config) + BitAccentColorSsr.BuildPrerenderCss(PurpleToken, config), @"([^{}]+)\{[^{}]*\}")
            .Max(rule => Regex.Matches(Regex.Replace(rule.Groups[1].Value, @":not\([^)]*\)", ":not"), @":root|:not|\[").Count);
        Assert.AreEqual(5, heaviest);

        var css = SourceFiles.ReadThemeStylesheet("Fluent", "forced-colors.fluent.scss");
        var roots = Regex.Matches(css, @"@media \([^{]+\{\s*((?::root)+),").Select(m => m.Groups[1].Length / ":root".Length).ToArray();
        Assert.AreEqual(2, roots.Length);
        Assert.IsTrue(roots.All(count => count > heaviest), $"The high-contrast blocks weigh {string.Join(" and ", roots)}, the first paint of an accent {heaviest}.");
    }

    private static BitAccentColorConfig Config(Func<BitAccentColorDerivationContext, IReadOnlyDictionary<string, string>?> deriveTokens, IReadOnlyList<BitAccentColorItem>? accents = null, string? attribute = null, params string[] designSystems)
        => new() { Accents = accents, DeriveTokens = deriveTokens, DesignSystemAttribute = attribute, DesignSystems = designSystems };

    [TestMethod]
    public void TheCssOfEachDerivationIsCachedApart()
    {
        // One accent, three derivations: a cache keyed by the accent alone would hand the first one's CSS to all.
        var factory = BitAccentColorSsr.BuildStaticCss();
        var first = BitAccentColorSsr.BuildStaticCss(Config(static _ => new Dictionary<string, string> { ["--bit-clr-pri"] = "#010101" }));
        var second = BitAccentColorSsr.BuildStaticCss(Config(static _ => new Dictionary<string, string> { ["--bit-clr-pri"] = "#020202" }));

        StringAssert.Contains(first, "{--bit-clr-pri:#010101;}", StringComparison.Ordinal);
        StringAssert.Contains(second, "{--bit-clr-pri:#020202;}", StringComparison.Ordinal);
        Assert.AreEqual(factory, BitAccentColorSsr.BuildStaticCss());

        var prerender = BitAccentColorSsr.BuildPrerenderCss(PurpleToken, Config(static _ => new Dictionary<string, string> { ["--bit-clr-pri"] = "#030303" }));
        StringAssert.Contains(prerender!, "{--bit-clr-pri:#030303;}", StringComparison.Ordinal);
        Assert.AreNotEqual(prerender, BitAccentColorSsr.BuildPrerenderCss(PurpleToken));
    }

    [TestMethod]
    public void ADerivationRunsOncePerAccentAndScheme()
    {
        var calls = 0;
        Func<BitAccentColorDerivationContext, IReadOnlyDictionary<string, string>?> derive = _ =>
        {
            calls++;
            return new Dictionary<string, string> { ["--bit-clr-pri"] = "#010101" };
        };

        BitAccentColorSsr.BuildPrerenderCss(PurpleToken, Config(derive));
        BitAccentColorSsr.BuildPrerenderCss(PurpleToken, Config(derive));

        Assert.AreEqual(2, calls, "Rendered per response, so the dark and the light derivation are kept.");
    }

    [TestMethod, DoNotParallelize]
    public void OnlyABoundedNumberOfDerivationsIsCached()
    {
        // A delegate per tenant, each kept alive by its config, would otherwise pin a stylesheet for every one of them.
        BitAccentColorSsr.ClearCache(null);

        var calls = 0;
        var tenants = Enumerable.Range(0, 40).Select(i => (Func<BitAccentColorDerivationContext, IReadOnlyDictionary<string, string>?>)(_ =>
        {
            calls++;
            return new Dictionary<string, string> { ["--bit-clr-pri"] = $"#0000{i:00}" };
        })).ToArray();

        try
        {
            foreach (var tenant in tenants) BitAccentColorSsr.BuildPrerenderCss(PurpleToken, Config(tenant));
            Assert.AreEqual(80, calls);

            for (var i = 0; i < tenants.Length; i++)
            {
                StringAssert.Contains(BitAccentColorSsr.BuildPrerenderCss(PurpleToken, Config(tenants[i]))!, $"{{--bit-clr-pri:#0000{i:00};}}", StringComparison.Ordinal);
            }

            Assert.AreEqual(80 + (8 * 2), calls, "The first 32 are cached; the 8 past the cap derive on every call.");
        }
        finally
        {
            BitAccentColorSsr.ClearCache(null);
        }
    }

    [TestMethod, DoNotParallelize]
    public void AHotReloadDropsTheCssOfADerivation()
    {
        // Hot reload swaps the body of the method behind the same delegate, which the closure stands in for.
        var color = "#111111";
        Func<BitAccentColorDerivationContext, IReadOnlyDictionary<string, string>?> derive = _ => new Dictionary<string, string> { ["--bit-clr-pri"] = color };

        BitAccentColorSsr.BuildPrerenderCss(PurpleToken, Config(derive));
        color = "#222222";
        BitAccentColorSsr.ClearCache([typeof(BitAccentColorSsrTests)]);

        StringAssert.Contains(BitAccentColorSsr.BuildPrerenderCss(PurpleToken, Config(derive))!, "#222222", StringComparison.Ordinal);
        Assert.IsTrue(typeof(BitAccentColorSsr).Assembly.GetCustomAttributes(typeof(System.Reflection.Metadata.MetadataUpdateHandlerAttribute), false)
            .Cast<System.Reflection.Metadata.MetadataUpdateHandlerAttribute>().Any(a => a.HandlerType == typeof(BitAccentColorSsr)));
    }

    [TestMethod]
    [DataRow("#65558f !important", "#65558f")]
    [DataRow("#65558f!IMPORTANT ", "#65558f")]
    [DataRow("#65558f ! important", "#65558f")]
    [DataRow("important", "important")]
    public void ATrailingImportantIsRemovedFromADerivedToken(string value, string expected)
    {
        // The runtime writes the tokens through style.setProperty, which ignores a value carrying one.
        var css = BitAccentColorSsr.BuildPrerenderCss(PurpleToken, Config(_ => new Dictionary<string, string> { ["--bit-clr-pri"] = value }));

        StringAssert.Contains(css!, $"{{--bit-clr-pri:{expected};}}", StringComparison.Ordinal);
    }

    [TestMethod]
    public void TheInlineHeadScriptOnlyPaintsASnapshotOfTheNamedDerivation()
    {
        var plain = BitAccentColorSsr.BuildInlineHeadScriptBody(BitAccentColorPersistence.All);

        StringAssert.Contains(plain, $"o.v==='{BitAccentColorSsr.Version}'", StringComparison.Ordinal);
        Assert.AreEqual(plain, BitAccentColorSsr.BuildInlineHeadScriptBody(BitAccentColorPersistence.All, null));
        Assert.AreEqual(plain.Replace($"o.v==='{BitAccentColorSsr.Version}'", $"o.v==='{BitAccentColorSsr.Version}\\u002Bshop'"),
            BitAccentColorSsr.BuildInlineHeadScriptBody(BitAccentColorPersistence.All, "shop"));

        var tampered = BitAccentColorSsr.BuildInlineHeadScript("n", BitAccentColorPersistence.All, "x'</script>");
        Assert.IsFalse(tampered.Contains("x'", StringComparison.Ordinal), "The name is the app's own text, so it cannot end the string literal.");
        Assert.AreEqual(tampered.Length - "</script>".Length, tampered.IndexOf("</script>", StringComparison.Ordinal));
        Assert.AreEqual(string.Empty, BitAccentColorSsr.BuildInlineHeadScript("n", BitAccentColorPersistence.None, "shop"));
    }

    [TestMethod]
    public void DerivedTokensThatCouldEscapeTheirDeclarationAreDropped()
    {
        var css = BitAccentColorSsr.BuildPrerenderCss(PurpleToken, Config(static _ => new Dictionary<string, string>
        {
            ["--bit-clr-pri"] = "#010101",
            ["--bit-clr-sec"] = "red;}</style><script>",
            ["--bit-clr-ter"] = " ",
            ["--bit-clr-inf"] = null!,
            // Left open, it would swallow every rule after it, the other accents' included.
            ["--bit-clr-suc"] = "color-mix(in srgb, #65558f 60%, #fff",
            ["--bit-clr-wrn"] = "!important",
            ["--x:red;}body{color"] = "red",
            ["color"] = "red",
            ["--"] = "red",
            ["--größe"] = "1rem",
        }));

        Assert.AreEqual(
            $":root:root[{BitThemeAttributeNames.Theme}$=dark]{{--bit-clr-pri:#010101;--größe:1rem;}}:root:root:not([{BitThemeAttributeNames.Theme}$=dark]){{--bit-clr-pri:#010101;--größe:1rem;}}",
            css);
    }

    [TestMethod]
    public void DefaultAccentsAreTheSixPresetHues()
    {
        CollectionAssert.AreEqual(
            new[] { BitAccentColorPresets.Blue, BitAccentColorPresets.Purple, BitAccentColorPresets.Green, BitAccentColorPresets.Orange, BitAccentColorPresets.Teal, BitAccentColorPresets.Rose },
            BitAccentColorSwitcher.DefaultAccents.Select(a => a.Color).ToArray(),
            "The switcher's defaults are pinned to BitAccentColorPresets so the packaged palette (Blue first, i.e. \"no override\") stays the neutral swatch.");
    }
}
