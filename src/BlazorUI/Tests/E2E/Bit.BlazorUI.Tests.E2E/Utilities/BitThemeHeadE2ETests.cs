using System.Text.Json;

namespace Bit.BlazorUI.Tests.E2E.Utilities;

/// <summary>
/// BitThemeHead in a real browser against /e2e/theme-head and its routes: what it emits into the prerendered head (the
/// first-paint script, the theme-color tag painted for the theme the server resolved or guessed, the script correcting
/// it, the CSP nonce on every script, EmitThemeColor off, an app's own palette carrying only the names the scheme
/// fallback gets wrong), and what the browser does with it before Blazor or the library's script has run - bit-theme
/// resolved on &lt;html&gt; and the tag corrected to it, with nothing stored, from a stored preference, following the OS in
/// either scheme, and over an app's own pair and palette (a name the map does not carry, and one that reaches
/// Object.prototype) - the page painted in that theme, the library's own theme script agreeing with it once the page is
/// interactive, a runtime change of EmitThemeColor, and an axe-core scan of the page in the light and the dark theme.
/// </summary>
/// <remarks>
/// The host's &lt;html&gt; is shared by every page and carries none of the attributes a host page writes with
/// BitThemeSsr.BuildRootThemeAttributeMap, so a test that needs them puts them there before the head is parsed
/// (<see cref="HostPageAsync"/>), the way that markup would have.
/// </remarks>
[TestClass]
[E2ERetry]
public class BitThemeHeadE2ETests : E2ETestBase
{
    private const string Route = "/e2e/theme-head";

    private const string CoreLight = "#FFFFFF";
    private const string CoreDark = "#0F1318";
    private const string CoreLightRgb = "rgb(255, 255, 255)";
    private const string CoreDarkRgb = "rgb(15, 19, 24)";

    private ILocator Html => Page.Locator("html");

    private ILocator ThemeColor => Page.Locator("meta[name=theme-color]");

    // ---------- the server's markup ----------

    [TestMethod]
    public async Task Prerender_TheHeadCarriesTheScript_ThenTheTagPaintedForTheOsGuess_ThenItsCorrection()
    {
        var head = await HeadAsync(Route);

        var script = head.IndexOf("<script>(function(){var r=document.documentElement,k='bit-current-theme',ck='bit-theme-preference'", StringComparison.Ordinal);
        var meta = head.IndexOf($"<meta name=\"theme-color\" content=\"{CoreDark}\" />", StringComparison.Ordinal);
        var correction = head.IndexOf("<script>(function(){var m=document.querySelector('meta[name=theme-color]')", StringComparison.Ordinal);

        Assert.IsTrue(script >= 0, "The first-paint script is in the head.");
        Assert.IsTrue(meta > script, "The tag follows it, painted for the dark guess while nothing is stored.");
        Assert.IsTrue(correction > meta, "The correction follows the tag it corrects.");
        Assert.AreEqual(1, CountOf(head, "name=\"theme-color\""), "One tag, for the library's script to keep current.");
        // The default map: only the names the light / dark fallback would get wrong are carried by name.
        StringAssert.Contains(head, $"c=/dark$/.test(t)?'{CoreDark}':'{CoreLight}';");
    }

    [TestMethod]
    public async Task Prerender_AStoredPreferenceAndANonce_PaintTheTagForThatTheme_AndStampEveryScript()
    {
        var head = await HeadAsync($"{Route}/dark");

        StringAssert.Contains(head, $"<meta name=\"theme-color\" content=\"{CoreDark}\" />");
        Assert.AreEqual(2, CountOf(head, "<script nonce=\"e2e-nonce\">"), "The script and the correction both carry the nonce.");
        Assert.AreEqual(0, CountOf(head, "<script>(function(){var"), "No script of its own goes without it.");

        // The default route was handed no nonce.
        Assert.AreEqual(0, CountOf(await HeadAsync(Route), "e2e-nonce"));
    }

    [TestMethod]
    public async Task Prerender_EmitThemeColorOff_EmitsTheScriptAlone()
    {
        var head = await HeadAsync($"{Route}/no-color");

        StringAssert.Contains(head, "<script>(function(){var r=document.documentElement");
        Assert.AreEqual(0, CountOf(head, "theme-color"));
    }

    [TestMethod]
    public async Task Prerender_AnAppsOwnPalette_PaintsTheDarkGuessFromIt_AndCarriesOnlyTheNamesTheFallbackGetsWrong()
    {
        var head = await HeadAsync($"{Route}/custom");

        StringAssert.Contains(head, "<meta name=\"theme-color\" content=\"#001b26\" />");
        StringAssert.Contains(head, "var c={'dark':'#101010','light':'#fafafa','midnight':'#001b26','sepia':'#f4ecd8'}[t];");
        // midnight does not end in "dark", so the configured dark name is tested for on its own.
        StringAssert.Contains(head, "c=(t==='midnight'||/dark$/.test(t))?'#001b26':'#fdf6e3';");
        Assert.AreEqual(0, CountOf(head, "'paper'"), "The light theme's own color is the fallback's, so it is not carried by name.");
    }

    // ---------- the first paint ----------

    [TestMethod]
    public async Task FirstPaint_WithNothingStored_ResolvesTheLightThemeAndCorrectsTheTagItWasGuessedFor()
    {
        await OpenBeforeAnyScriptButTheHeadsAsync(Route);

        await Expect(Html).ToHaveAttributeAsync("bit-theme", "light");
        await Expect(ThemeColor).ToHaveAttributeAsync("content", CoreLight);
        await Expect(Page.Locator("#probe-surface")).ToHaveCSSAsync("background-color", CoreLightRgb);
    }

    [TestMethod]
    public async Task FirstPaint_AHostPagesStoredDarkPreference_PaintsTheDarkThemeAndItsChrome()
    {
        await HostPageAsync(new() { ["bit-theme-persist"] = "" }, stored: "dark");
        await OpenBeforeAnyScriptButTheHeadsAsync(Route);

        await Expect(Html).ToHaveAttributeAsync("bit-theme", "dark");
        await Expect(ThemeColor).ToHaveAttributeAsync("content", CoreDark);
        await Expect(Page.Locator("#probe-surface")).ToHaveCSSAsync("background-color", CoreDarkRgb);
    }

    [TestMethod]
    public async Task FirstPaint_TheServersOwnResolution_IsLeftAsItIsWhenTheClientAgrees()
    {
        // What BuildRootThemeAttributeMap writes for the stored "dark" the /dark route was rendered with.
        await HostPageAsync(new() { ["bit-theme"] = "dark" });
        await OpenBeforeAnyScriptButTheHeadsAsync($"{Route}/dark");

        await Expect(Html).ToHaveAttributeAsync("bit-theme", "dark");
        await Expect(ThemeColor).ToHaveAttributeAsync("content", CoreDark);
    }

    [TestMethod]
    [DataRow("dark", "dark", CoreDark, CoreDarkRgb)]
    [DataRow("light", "light", CoreLight, CoreLightRgb)]
    public async Task FirstPaint_FollowingTheOs_PaintsTheThemeOfItsSchemeAndItsChrome(string scheme, string theme, string color, string background)
    {
        await Page.EmulateMediaAsync(new() { ColorScheme = scheme == "dark" ? ColorScheme.Dark : ColorScheme.Light });
        await HostPageAsync(new() { ["bit-theme-system"] = "" });
        await OpenBeforeAnyScriptButTheHeadsAsync(Route);

        await Expect(Html).ToHaveAttributeAsync("bit-theme", theme);
        await Expect(ThemeColor).ToHaveAttributeAsync("content", color);
        await Expect(Page.Locator("#probe-surface")).ToHaveCSSAsync("background-color", background);
    }

    [TestMethod]
    [DataRow(null, "dark", "midnight", "#001b26")]
    [DataRow(null, "light", "paper", "#fdf6e3")]
    [DataRow("sepia", "light", "sepia", "#f4ecd8")]
    [DataRow("light", "dark", "light", "#fafafa")]
    [DataRow("unknown-theme", "light", "unknown-theme", "#fdf6e3")]
    [DataRow("constructor", "light", "constructor", "#fdf6e3")]
    public async Task FirstPaint_AnAppsOwnPairAndPalette_PaintTheChromeForTheResolvedName(string? stored, string scheme, string theme, string color)
    {
        await Page.EmulateMediaAsync(new() { ColorScheme = scheme == "dark" ? ColorScheme.Dark : ColorScheme.Light });
        await HostPageAsync(new()
        {
            ["bit-theme-system"] = "",
            ["bit-theme-persist"] = "",
            ["bit-theme-light"] = "paper",
            ["bit-theme-dark"] = "midnight",
        }, stored);
        await OpenBeforeAnyScriptButTheHeadsAsync($"{Route}/custom");

        await Expect(Html).ToHaveAttributeAsync("bit-theme", theme);
        // A name the map carries is painted with its own color, any other with its scheme's - Object.prototype's
        // members included, which would otherwise hand the tag a function.
        await Expect(ThemeColor).ToHaveAttributeAsync("content", color);
    }

    [TestMethod]
    public async Task FirstPaint_EmitThemeColorOff_StillResolvesTheTheme()
    {
        await HostPageAsync(new() { ["bit-theme-persist"] = "" }, stored: "dark");
        await OpenBeforeAnyScriptButTheHeadsAsync($"{Route}/no-color");

        await Expect(Html).ToHaveAttributeAsync("bit-theme", "dark");
        await Expect(ThemeColor).ToHaveCountAsync(0);
    }

    // ---------- interactive ----------

    [TestMethod]
    public async Task Interactive_TheLibrarysThemeScript_AgreesWithWhatTheHeadResolved()
    {
        await HostPageAsync(new() { ["bit-theme-persist"] = "" }, stored: "dark");
        await OpenAsync(Route);

        await Expect(Html).ToHaveAttributeAsync("bit-theme", "dark");
        await Expect(Page.Locator("#probe-surface")).ToHaveCSSAsync("background-color", CoreDarkRgb);
        await Expect(ThemeColor).ToHaveCountAsync(1);
    }

    [TestMethod]
    public async Task Runtime_TurningEmitThemeColorOffAndOn_TakesTheTagOutOfTheHeadAndPutsItBack()
    {
        await OpenAsync(Route);

        await Expect(ThemeColor).ToHaveCountAsync(1);

        await Page.ClickAsync("#btn-emit");
        await Expect(Page.Locator("#setup-emit")).ToHaveTextAsync("False");
        await Expect(ThemeColor).ToHaveCountAsync(0);

        await Page.ClickAsync("#btn-emit");
        await Expect(Page.Locator("#setup-emit")).ToHaveTextAsync("True");
        await Expect(ThemeColor).ToHaveCountAsync(1);
        await Expect(Html).ToHaveAttributeAsync("bit-theme", "light");

        Assert.IsFalse(await IsCircuitDeadAsync());
        await AssertNoServerErrorsAsync();
    }

    [TestMethod]
    [DataRow(null, "surface")]
    [DataRow(null, "setup")]
    [DataRow("dark", "surface")]
    [DataRow("dark", "setup")]
    public async Task Axe_EachSection_InTheLightAndTheDarkTheme_HasNoWcagAOrAAViolation(string? stored, string section)
    {
        if (stored is not null)
        {
            await HostPageAsync(new() { ["bit-theme-persist"] = "" }, stored);
        }

        await OpenAsync(Route);
        await Expect(Html).ToHaveAttributeAsync("bit-theme", stored ?? "light");

        await AssertNoAxeViolationsAsync($"#{section}");
    }

    // ---------- helpers ----------

    private async Task<string> HeadAsync(string path)
    {
        var response = await Page.APIRequest.GetAsync($"{BaseUrl}{path}");
        Assert.IsTrue(response.Ok, $"{path}: {response.Status}");
        var html = await response.TextAsync();
        return html[..html.IndexOf("</head>", StringComparison.Ordinal)];
    }

    private static int CountOf(string text, string value)
    {
        var count = 0;
        for (var i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + value.Length, StringComparison.Ordinal))
        {
            count++;
        }
        return count;
    }

    /// <summary>
    /// Puts the attributes a host page writes on &lt;html&gt; there as soon as the parser has created it - before the
    /// head, and so before the first-paint script, runs - and stores a theme preference where that script reads it.
    /// </summary>
    private Task HostPageAsync(Dictionary<string, string> attributes, string? stored = null)
    {
        var script = $$"""
            (() => {
                const attributes = {{JsonSerializer.Serialize(attributes)}};
                const stored = {{JsonSerializer.Serialize(stored)}};
                if (stored !== null) {
                    try { localStorage.setItem('bit-current-theme', stored); } catch { }
                }
                const apply = () => {
                    const root = document.documentElement;
                    if (!root) return false;
                    for (const [name, value] of Object.entries(attributes)) root.setAttribute(name, value);
                    return true;
                };
                if (apply()) return;
                const observer = new MutationObserver(() => { if (apply()) observer.disconnect(); });
                observer.observe(document, { childList: true });
            })();
            """;

        return Page.AddInitScriptAsync(script);
    }

    /// <summary>
    /// Opens a page with Blazor's script and the libraries' scripts served empty, so what the page shows is the work of
    /// the prerendered head alone: the library's own theme script would otherwise resolve bit-theme too.
    /// </summary>
    private async Task OpenBeforeAnyScriptButTheHeadsAsync(string path)
    {
        await Page.RouteAsync("**/_framework/blazor.web.js", Empty);
        await Page.RouteAsync("**/scripts/bit.blazorui*.js", Empty);

        await OpenAsync(path, "Loading");

        static Task Empty(IRoute route) => route.FulfillAsync(new() { Status = 200, ContentType = "text/javascript", Body = "" });
    }
}
