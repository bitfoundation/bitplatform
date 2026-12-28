using System;
using System.Collections.Generic;
using System.Linq;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.AccentColorSwitcher;

[TestClass]
public class BitAccentColorHeadTests : BunitTestContext
{
    // The second of the DefaultAccents, standing in here for "a configured accent that is not the
    // neutral one". Read off the preset rather than spelled out, so a retune of the preset cannot
    // leave these tests asserting on a hex nothing offers any more.
    private static readonly string PurpleToken = BitAccentColorPresets.Purple.TrimStart('#').ToLowerInvariant();

    [TestMethod]
    public void BitAccentColorHeadShouldEmitNothingByDefault()
    {
        var component = RenderComponent<BitAccentColorHead>();

        Assert.AreEqual(string.Empty, component.Markup.Trim(),
            "The default None strategy has no first-paint machinery, so the component must emit nothing - no script, no CSS.");
    }

    [TestMethod]
    public void BitAccentColorHeadShouldFallBackToTheDiRegisteredConfig()
    {
        Context.Services.AddBitBlazorUIExtrasServices(accentColor: config =>
        {
            config.FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StaticCss;
            config.Persistence = BitAccentColorPersistence.All;
        });

        var component = RenderComponent<BitAccentColorHead>();

        StringAssert.Contains(component.Markup, BitAccentColorSsr.InlineHeadScriptBody, StringComparison.Ordinal,
            "The DI-registered configuration must reach a parameterless head - stating the config once in shared registration is the whole point.");
        StringAssert.Contains(component.Markup, BitAccentColorSsr.BuildStaticCss(), StringComparison.Ordinal);
    }

    [TestMethod]
    public void BitAccentColorHeadInStaticCssModeShouldEmitTheStaticCssButNoScriptWithoutPersistence()
    {
        var component = RenderComponent<BitAccentColorHead>(parameters =>
        {
            parameters.Add(p => p.Config, new BitAccentColorConfig
            {
                FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StaticCss,
            });
        });

        StringAssert.Contains(component.Markup, BitAccentColorSsr.BuildStaticCss(), StringComparison.Ordinal);
        Assert.IsFalse(component.Markup.Contains("<script", StringComparison.Ordinal),
            "With the default Persistence of None nothing is ever persisted, so there is nothing for an inline script to restore.");
    }

    [TestMethod]
    public void BitAccentColorHeadInStaticCssModeShouldEmitTheInlineScriptAndInlineTheStaticCss()
    {
        var component = RenderComponent<BitAccentColorHead>(parameters =>
        {
            parameters.Add(p => p.Config, new BitAccentColorConfig
            {
                FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StaticCss,
                Persistence = BitAccentColorPersistence.All,
            });
        });

        StringAssert.Contains(component.Markup, BitAccentColorSsr.InlineHeadScriptBody, StringComparison.Ordinal,
            "The inline script is what personalizes a cached response pre-paint; without it the component solves nothing.");

        StringAssert.Contains(component.Find("style").TextContent, $"[{BitAccentColorNames.Attribute}=\"{PurpleToken}\"]", StringComparison.Ordinal,
            "With no StylesheetHref, the all-accents stylesheet must be inlined so no endpoint is required.");

        Assert.AreEqual(0, component.FindAll("link").Count, "Inlined and linked stylesheets are alternatives, not companions.");
    }

    [TestMethod]
    public void BitAccentColorHeadShouldLinkTheStylesheetWithAVersionCacheBuster()
    {
        var component = RenderComponent<BitAccentColorHead>(parameters =>
        {
            parameters.Add(p => p.Config, new BitAccentColorConfig
            {
                FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StaticCss,
            });
            // Root-relative, as the docs prescribe: the link sits before any <base>, so a relative
            // href would resolve against the current page path and 404 on every non-root route.
            parameters.Add(p => p.StylesheetHref, "/accent-colors.css");
        });

        var link = component.Find("link");
        Assert.AreEqual("stylesheet", link.GetAttribute("rel"));
        Assert.AreEqual($"/accent-colors.css?v={BitAccentColorSsr.Version}", link.GetAttribute("href"),
            "The library version must ride along as a cache-buster, or an immutable-cached stylesheet outlives a palette-changing release.");

        Assert.IsFalse(component.Markup.Contains($"[{BitThemeAttributeNames.Theme}$=dark]{{", StringComparison.Ordinal),
            "A linked stylesheet must not also be inlined - only the (endpoint-less) swatch marker stays inline.");
    }

    [TestMethod]
    public void BitAccentColorHeadShouldAppendTheVersionWithAnAmpersandWhenTheHrefAlreadyHasAQuery()
    {
        var component = RenderComponent<BitAccentColorHead>(parameters =>
        {
            parameters.Add(p => p.Config, new BitAccentColorConfig
            {
                FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StaticCss,
            });
            parameters.Add(p => p.StylesheetHref, "/accent-colors.css?tenant=a");
        });

        Assert.AreEqual($"/accent-colors.css?tenant=a&v={BitAccentColorSsr.Version}", component.Find("link").GetAttribute("href"));
    }

    [TestMethod]
    public void BitAccentColorHeadShouldEmitTheNonceOnTheInlineScript()
    {
        var component = RenderComponent<BitAccentColorHead>(parameters =>
        {
            parameters.Add(p => p.Config, new BitAccentColorConfig
            {
                FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StaticCss,
                Persistence = BitAccentColorPersistence.All,
            });
            parameters.Add(p => p.Nonce, "abc123");
        });

        StringAssert.Contains(component.Markup, "<script nonce=\"abc123\">", StringComparison.Ordinal,
            "A CSP-protected host can only run the inline script if the nonce reaches it.");

        Assert.AreEqual("abc123", component.Find("style").GetAttribute("nonce"),
            "The palette stylesheet needs the nonce as much as the script does - a style-src 'nonce-...' policy blocks it otherwise, and the page paints the packaged palette.");
    }

    [TestMethod]
    public void BitAccentColorHeadShouldEmitTheNonceOnThePrerenderStyle()
    {
        var component = RenderComponent<BitAccentColorHead>(parameters =>
        {
            parameters.Add(p => p.Config, new BitAccentColorConfig
            {
                FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StoredCss,
            });
            parameters.Add(p => p.PersistedAccent, PurpleToken);
            parameters.Add(p => p.Nonce, "abc123");
        });

        Assert.AreEqual("abc123", component.Find($"style[id=\"{BitAccentColorNames.StyleElementId}\"]").GetAttribute("nonce"));
    }

    [TestMethod]
    public void BitAccentColorHeadShouldEmitNoNonceAttributeWhenNoNonceIsGiven()
    {
        var component = RenderComponent<BitAccentColorHead>(parameters =>
        {
            parameters.Add(p => p.Config, new BitAccentColorConfig
            {
                FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StaticCss,
            });
        });

        Assert.IsFalse(component.Markup.Contains("nonce", StringComparison.Ordinal),
            "Apps without a CSP must not get an empty nonce attribute - an empty nonce is not a wildcard, it is a value that matches nothing.");
    }

    [TestMethod]
    public void BitAccentColorHeadInStoredCssModeShouldEmitThePersistedAccentsPrerenderStyle()
    {
        var component = RenderComponent<BitAccentColorHead>(parameters =>
        {
            parameters.Add(p => p.Config, new BitAccentColorConfig
            {
                FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StoredCss,
            });
            parameters.Add(p => p.PersistedAccent, PurpleToken);
        });

        var style = component.Find($"style[id=\"{BitAccentColorNames.StyleElementId}\"]");
        StringAssert.Contains(style.TextContent, $":root:root[{BitThemeAttributeNames.Theme}$=dark]{{", StringComparison.Ordinal,
            "The per-request style carries the id the runtime client uses to find and drop it, and splits on bit-theme.");

        Assert.AreEqual(0, component.FindAll("link").Count, "StoredCss strategy needs no stylesheet.");
    }

    [TestMethod]
    public void BitAccentColorHeadInStoredCssModeShouldGuardThePrerenderStyleAgainstACachedResponse()
    {
        var component = RenderComponent<BitAccentColorHead>(parameters =>
        {
            parameters.Add(p => p.Config, new BitAccentColorConfig
            {
                FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StoredCss,
                Persistence = BitAccentColorPersistence.All,
            });
            parameters.Add(p => p.PersistedAccent, BitAccentColorPresets.Purple);
        });

        var style = component.Find($"style[id=\"{BitAccentColorNames.StyleElementId}\"]");
        Assert.AreEqual(PurpleToken, style.GetAttribute(BitAccentColorNames.StyleAccentAttribute),
            "The per-request style has to say which accent it was built for, or the guard cannot tell it from the visitor's own snapshot.");

        StringAssert.Contains(component.Markup, BitAccentColorSsr.PrerenderCssGuardScript, StringComparison.Ordinal,
            "Without the guard, a cached response paints the accent of whichever visitor the origin rendered it for.");

        Assert.IsTrue(component.Markup.IndexOf(BitAccentColorSsr.PrerenderCssGuardScript, StringComparison.Ordinal) > component.Markup.IndexOf("<style", StringComparison.Ordinal),
            "The guard must come after the style: it exists precisely because that element is not parsed yet when the inline head script runs.");
    }

    [TestMethod]
    public void BitAccentColorHeadInStoredCssModeShouldNotGuardThePrerenderStyleWithoutPersistence()
    {
        var component = RenderComponent<BitAccentColorHead>(parameters =>
        {
            parameters.Add(p => p.Config, new BitAccentColorConfig
            {
                FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StoredCss,
            });
            parameters.Add(p => p.PersistedAccent, PurpleToken);
        });

        Assert.IsNotNull(component.Find($"style[id=\"{BitAccentColorNames.StyleElementId}\"]"));
        Assert.IsFalse(component.Markup.Contains("<script", StringComparison.Ordinal),
            "With nothing persisted, no inline script resolves the accent client-side - a guard would only drop the style the server just rendered.");
    }

    [TestMethod,
        DataRow(null, DisplayName = "No persisted accent"),
        DataRow("1276c6", DisplayName = "The packaged primary needs no override"),
        DataRow("garbage", DisplayName = "A tampered cookie value")]
    public void BitAccentColorHeadInStoredCssModeShouldEmitNoStyleWhenThereIsNothingToOverride(string? persisted)
    {
        var component = RenderComponent<BitAccentColorHead>(parameters =>
        {
            parameters.Add(p => p.Config, new BitAccentColorConfig
            {
                FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StoredCss,
                Persistence = BitAccentColorPersistence.All,
            });
            parameters.Add(p => p.PersistedAccent, persisted);
        });

        Assert.AreEqual(0, component.FindAll($"style[id=\"{BitAccentColorNames.StyleElementId}\"]").Count);
        StringAssert.Contains(component.Markup, BitAccentColorSsr.InlineHeadScriptBody, StringComparison.Ordinal,
            "The inline script must be emitted regardless - it is what restores the accent from the visitor's own stores.");
    }

    [TestMethod,
        DataRow(BitAccentColorFirstPaintStrategy.StaticCss),
        DataRow(BitAccentColorFirstPaintStrategy.StoredCss)]
    public void BitAccentColorHeadShouldEmitTheSwatchMarkerForEveryCssStrategy(BitAccentColorFirstPaintStrategy strategy)
    {
        var component = RenderComponent<BitAccentColorHead>(parameters =>
        {
            parameters.Add(p => p.Config, new BitAccentColorConfig
            {
                FirstPaintStrategy = strategy,
                Persistence = BitAccentColorPersistence.All,
            });
            parameters.Add(p => p.Nonce, "abc123");
        });

        StringAssert.Contains(component.Markup, BitAccentColorSsr.BuildSwatchMarkerCss(), StringComparison.Ordinal,
            "Both CSS strategies set the bit-accent root attribute pre-paint, so both can - and must - ring the matching swatch from here.");

        var marker = component.FindAll("style").Last();
        Assert.AreEqual("abc123", marker.GetAttribute("nonce"),
            "Carrying the nonce is the whole reason the marker is emitted here rather than by the switcher.");
    }

    [TestMethod]
    public void BitAccentColorHeadShouldMarkTheSwatchesOfItsOwnAccentList()
    {
        var component = RenderComponent<BitAccentColorHead>(parameters =>
        {
            parameters.Add(p => p.Config, new BitAccentColorConfig
            {
                FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StaticCss,
                Accents = [new BitAccentColorItem { Name = "Crimson", Color = "#DC143C" }],
            });
        });

        var marker = component.FindAll("style").Last().TextContent;
        StringAssert.Contains(marker, $"[{BitAccentColorNames.SwatchAttribute}=\"dc143c\"]", StringComparison.Ordinal);
        Assert.IsFalse(marker.Contains(PurpleToken, StringComparison.Ordinal),
            "A custom accent list replaces the defaults here as everywhere else.");
    }

    [TestMethod,
        DataRow(BitAccentColorFirstPaintStrategy.StaticCss),
        DataRow(BitAccentColorFirstPaintStrategy.StoredCss)]
    public void BitAccentColorHeadShouldPaintTheTokensTheAppDerives(BitAccentColorFirstPaintStrategy strategy)
    {
        var component = RenderComponent<BitAccentColorHead>(parameters =>
        {
            parameters.Add(p => p.Config, new BitAccentColorConfig
            {
                FirstPaintStrategy = strategy,
                Persistence = BitAccentColorPersistence.All,
                DeriveTokens = static context => new Dictionary<string, string> { ["--bit-clr-pri"] = context.IsDark ? "#cfbdfe" : "#65558f" },
            });
            parameters.Add(p => p.PersistedAccent, PurpleToken);
        });

        StringAssert.Contains(component.Markup, "{--bit-clr-pri:#cfbdfe;}", StringComparison.Ordinal);
        StringAssert.Contains(component.Markup, "{--bit-clr-pri:#65558f;}", StringComparison.Ordinal);
        Assert.IsFalse(component.Markup.Contains("--bit-clr-bg-pri:", StringComparison.Ordinal),
            "The generated palette must not reach the first paint of an app that derives its own.");
    }

    [TestMethod,
        DataRow(BitAccentColorFirstPaintStrategy.StaticCss),
        DataRow(BitAccentColorFirstPaintStrategy.StoredCss)]
    public void BitAccentColorHeadShouldScopeTheTokensToTheDesignSystems(BitAccentColorFirstPaintStrategy strategy)
    {
        var component = RenderComponent<BitAccentColorHead>(parameters =>
        {
            parameters.Add(p => p.Config, new BitAccentColorConfig
            {
                FirstPaintStrategy = strategy,
                Persistence = BitAccentColorPersistence.All,
                DesignSystemAttribute = "data-design-system",
                DesignSystems = ["material"],
                DeriveTokens = static context => new Dictionary<string, string> { ["--ds"] = context.DesignSystem ?? "none" },
            });
            parameters.Add(p => p.PersistedAccent, PurpleToken);
        });

        StringAssert.Contains(component.Markup, $"[data-design-system=\"material\"][{BitThemeAttributeNames.Theme}$=dark]{{--ds:material;}}", StringComparison.Ordinal);
        StringAssert.Contains(component.Markup, $":not([data-design-system=\"material\"])[{BitThemeAttributeNames.Theme}$=dark]{{--ds:none;}}", StringComparison.Ordinal);
    }

    [TestMethod,
        DataRow(BitAccentColorFirstPaintStrategy.StaticCss),
        DataRow(BitAccentColorFirstPaintStrategy.StoredCss)]
    public void BitAccentColorHeadShouldReportAMalformedDesignSystemAttributeOnceRatherThanThrow(BitAccentColorFirstPaintStrategy strategy)
    {
        var log = TestMisuseLog.AddTo(Context.Services);

        var component = RenderComponent<BitAccentColorHead>(parameters =>
        {
            parameters.Add(p => p.Config, new BitAccentColorConfig
            {
                FirstPaintStrategy = strategy,
                Persistence = BitAccentColorPersistence.All,
                DesignSystemAttribute = "data-ds ",
                DesignSystems = ["material"],
                DeriveTokens = static context => new Dictionary<string, string> { ["--ds"] = context.DesignSystem ?? "none" },
            });
            parameters.Add(p => p.PersistedAccent, PurpleToken);
        });
        component.Render(parameters => parameters.Add(p => p.Nonce, "n"));

        StringAssert.Contains(component.Markup, "{--ds:none;}", StringComparison.Ordinal);
        Assert.IsFalse(component.Markup.Contains("data-ds", StringComparison.Ordinal));
        StringAssert.Contains(log.Warnings.Single(), "BitAccentColorHead");
    }

    [TestMethod]
    public void BitAccentColorHeadShouldCarryTheVersionOfTheDerivation()
    {
        var component = RenderComponent<BitAccentColorHead>(parameters =>
        {
            parameters.Add(p => p.Config, new BitAccentColorConfig
            {
                FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StaticCss,
                Persistence = BitAccentColorPersistence.All,
                DeriveTokensVersion = "shop & co",
            });
            parameters.Add(p => p.StylesheetHref, "/accent-colors.css");
        });

        Assert.AreEqual($"/accent-colors.css?v={BitAccentColorSsr.Version}%2Bshop%20%26%20co", component.Find("link").GetAttribute("href"));
        StringAssert.Contains(component.Markup, BitAccentColorSsr.BuildInlineHeadScriptBody(BitAccentColorPersistence.All, "shop & co"), StringComparison.Ordinal);
    }

    [TestMethod]
    public void BitAccentColorHeadShouldHonorACustomAccentList()
    {
        var component = RenderComponent<BitAccentColorHead>(parameters =>
        {
            parameters.Add(p => p.Config, new BitAccentColorConfig
            {
                FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StaticCss,
                Accents = [new BitAccentColorItem { Name = "Crimson", Color = "#DC143C" }],
            });
        });

        var css = component.Find("style").TextContent;
        StringAssert.Contains(css, $"[{BitAccentColorNames.Attribute}=\"dc143c\"]", StringComparison.Ordinal);
        Assert.IsFalse(css.Contains(PurpleToken, StringComparison.Ordinal),
            "A custom accent list replaces the defaults; the default palettes must not leak in.");
    }
}
