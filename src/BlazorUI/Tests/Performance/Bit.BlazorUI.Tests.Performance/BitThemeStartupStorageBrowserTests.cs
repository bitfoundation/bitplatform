using System.Linq;
using System.Threading.Tasks;

namespace Bit.BlazorUI.Tests.Performance;

/// <summary>
/// Browser regression tests for what <c>BitBlazorUI.Theme.init</c> stores as a page starts (#16142): a theme the
/// visitor picked, and never the one the page came with. A reload of <c>/regression/theme-host</c> is a plain first
/// paint, on the real scripts and the real storage.
/// </summary>
[TestClass]
[TestCategory("Browser")]
[RequiresBrowser] // opt-in: RUN_BROWSER_TESTS=1 dotnet test --filter FullyQualifiedName~BitThemeStartupStorageBrowserTests
public class BitThemeStartupStorageBrowserTests : PerformanceTestBase
{
    private const string Both = "persist=1&cookie=1&light=fluent2-light&dark=fluent2-dark";

    [TestMethod]
    [DataRow("persist=1", DisplayName = "localStorage")]
    [DataRow("cookie=1", DisplayName = "The cookie")]
    [DataRow("persist=1&cookie=1", DisplayName = "Both")]
    public async Task AVisitWithoutAPick_StoresNothing_AndTheNextOneTakesThePagesNewDefault(string stores)
    {
        await Open($"{stores}&default=dark");
        await AssertTheme("dark");

        await AssertNothingIsStored();
        Assert.IsNull(await Page.EvaluateAsync<string?>("BitBlazorUI.Theme.getPersisted()"));

        await Open($"{stores}&default=light");
        await AssertTheme("light");
    }

    [TestMethod]
    public async Task AfterAVisitWithoutAPick_APickIsStoredInBothStores()
    {
        await Open($"{Both}&default=fluent2-light");

        await Page.EvaluateAsync("BitBlazorUI.Theme.toggleDarkLight()");

        Assert.AreEqual("fluent2-dark", await Stored("bit-current-theme"));
        Assert.AreEqual("fluent2-dark", await Cookie("bit-theme-preference"));

        await Open($"{Both}&default=fluent2-light");
        await AssertTheme("fluent2-dark");
    }

    [TestMethod]
    public async Task APreferenceOnlyTheCookieHolds_IsPainted_AndStaysInTheCookie()
    {
        await Open($"{Both}&default=fluent2-light");
        await Page.EvaluateAsync("BitBlazorUI.Theme.set('fluent2-dark')");
        await Page.EvaluateAsync("localStorage.clear()");

        await Open($"{Both}&default=fluent2-light");

        await AssertTheme("fluent2-dark");
        Assert.IsNull(await Stored("bit-current-theme"));
        Assert.IsNull(await Stored("bit-theme-pair"));
        Assert.AreEqual("fluent2-dark", await Cookie("bit-theme-preference"));
        Assert.AreEqual("fluent2-dark", await Page.EvaluateAsync<string?>("BitBlazorUI.Theme.getPersisted()"));
    }

    [TestMethod]
    public async Task APreferenceOnlyLocalStorageHolds_IsMirroredIntoTheCookie()
    {
        await Open($"{Both}&default=fluent2-light");
        await Page.EvaluateAsync("BitBlazorUI.Theme.set('fluent2-dark')");
        await Page.Context.ClearCookiesAsync(new() { Name = "bit-theme-preference" });

        await Open($"{Both}&default=fluent2-light");

        await AssertTheme("fluent2-dark");
        Assert.AreEqual("fluent2-dark", await Stored("bit-current-theme"));
        Assert.AreEqual("fluent2-dark", await Cookie("bit-theme-preference"));
    }

    [TestMethod]
    public async Task AThemeAHandlerPicksAsThePageStarts_IsStored()
    {
        await Page.AddInitScriptAsync("""
            document.addEventListener('bit-theme-change', () => {
                if (BitBlazorUI.Theme.get() !== 'fluent2-dark') BitBlazorUI.Theme.set('fluent2-dark');
            });
            """);

        await Open($"{Both}&default=fluent2-light");

        await AssertTheme("fluent2-dark");
        Assert.AreEqual("fluent2-dark", await Stored("bit-current-theme"));
        Assert.AreEqual("fluent2-dark", await Cookie("bit-theme-preference"));
    }

    [TestMethod]
    [DataRow("fluent", "light=fluent-light&dark=fluent-dark", DisplayName = "A default outside the declared pair")]
    [DataRow("brand", "light=brand&dark=brand-night", DisplayName = "A default that is the declared light theme")]
    public async Task APairPickedOverADefaultOfNeitherScheme_IsStillPaintedOnTheNextVisit(string theme, string pair)
    {
        // Neither name says light or dark, so the next init could not tell which theme of the pair stands for it.
        var setup = $"persist=1&cookie=1&{pair}&default={theme}";
        await Open(setup);
        await AssertTheme(theme);

        await PickMaterial();
        await AssertTheme("material-light");

        await Open(setup);
        await AssertTheme("material-light");
        StringAssert.Contains(await ServerRender(setup), "bit-theme=\"material-light\"");
    }

    [TestMethod]
    [DataRow(false, DisplayName = "On the first visit")]
    [DataRow(true, DisplayName = "On a later visit, in another design system")]
    public async Task TheDeclaredPairPickedOverADefaultOutsideIt_IsStillPaintedOnTheNextVisit(bool later)
    {
        // The page declares no pair, so its own is light / dark, and starts on a theme of another design system.
        const string setup = "persist=1&cookie=1&default=fluent2-dark";
        await Open(setup);
        await AssertTheme("fluent2-dark");
        if (later)
        {
            await PickMaterial();
            await Open(setup);
            await AssertTheme("material-dark");
        }

        await Page.EvaluateAsync("BitBlazorUI.Theme.setPair('light', 'dark')");
        await AssertTheme("dark");

        await Open(setup);
        await AssertTheme("dark");
        StringAssert.Contains(await ServerRender(setup), "bit-theme=\"dark\"");
    }

    [TestMethod]
    public async Task APairPickedOverAThemeWrittenFromOutside_KeepsItsSchemeOnTheNextVisit()
    {
        await Open($"{Both}&default=fluent2-light");
        await Page.EvaluateAsync("document.documentElement.setAttribute('bit-theme', 'fluent2-dark')");
        await PickMaterial();
        await AssertTheme("material-dark");

        await Open($"{Both}&default=fluent2-light");
        await AssertTheme("material-dark");
    }

    [TestMethod]
    public async Task APairPickedAndTakenBack_StoresNothing()
    {
        await Open($"{Both}&default=fluent2-dark");
        await PickMaterial();
        await Page.EvaluateAsync("BitBlazorUI.Theme.setPair('fluent2-light', 'fluent2-dark')");

        await AssertTheme("fluent2-dark");
        await AssertNothingIsStored();
    }

    [TestMethod]
    [DataRow("&default=fluent2-light", DisplayName = "Over the page's own theme")]
    [DataRow("", DisplayName = "While following the OS")]
    public async Task APairPickedBeforePersistenceIsTurnedOn_IsStoredOnceItIs(string theme)
    {
        // The page asks for consent before it stores anything.
        await Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await Open($"light=fluent2-light&dark=fluent2-dark{theme}");
        await PickMaterial();
        await AssertNothingIsStored();

        await Page.EvaluateAsync("BitBlazorUI.Theme.init({ persist: true, persistCookie: true })");

        await AssertTheme("material-light");
        Assert.AreEqual("material-light material-dark", await Stored("bit-theme-pair"));
        Assert.IsNotNull(await Cookie("bit-theme-pair"));
        Assert.IsNull(await Stored("bit-current-theme"));

        await Open($"{Both}{theme}");
        await AssertTheme("material-light");
    }

    [TestMethod]
    public async Task APairPickedWithoutATheme_PinsNoTheme()
    {
        await Open($"{Both}&default=fluent2-dark");
        await PickMaterial();
        await AssertTheme("material-dark");

        Assert.IsNull(await Stored("bit-current-theme"));
        Assert.IsNull(await Cookie("bit-theme-preference"));

        // The page's new default still reaches the visitor, in the design system they picked.
        await Open($"{Both}&default=fluent2-light");
        await AssertTheme("material-light");
    }

    [TestMethod]
    public async Task APairPickedWhileFollowingTheOs_PinsNoTheme()
    {
        await Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await Open(Both);
        await PickMaterial();
        await AssertTheme("material-dark");

        Assert.IsNull(await Stored("bit-current-theme"));

        await Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await AssertTheme("material-light");
    }

    [TestMethod]
    public async Task APairOnlyLocalStorageHolds_IsMirroredIntoTheCookie()
    {
        var setup = $"{Both}&default=fluent2-light";
        await Open(setup);
        await PickMaterial();
        await Page.Context.ClearCookiesAsync(new() { Name = "bit-theme-pair" });
        StringAssert.Contains(await ServerRender(setup), "bit-theme=\"fluent2-light\"");

        await Open(setup);

        await AssertTheme("material-light");
        StringAssert.Contains(await ServerRender(setup), "bit-theme=\"material-light\"");
        Assert.IsNull(await Cookie("bit-theme-preference"));
    }

    [TestMethod]
    public async Task APairOnlyTheCookieHolds_IsPainted_AndStaysInTheCookie()
    {
        await Open($"{Both}&default=fluent2-light");
        await PickMaterial();
        await Page.EvaluateAsync("localStorage.clear()");

        await Open($"{Both}&default=fluent2-light");

        await AssertTheme("material-light");
        Assert.IsNull(await Stored("bit-theme-pair"));
        Assert.IsNotNull(await Cookie("bit-theme-pair"));
    }

    [TestMethod]
    [DataRow("", DisplayName = "While following the OS")]
    [DataRow("&default=fluent2-light", DisplayName = "Over the page's own theme")]
    public async Task ANewerPairOnlyTheCookieTook_IsNotReplacedByTheOneLocalStorageStillHolds(string theme)
    {
        var setup = $"{Both}{theme}";
        await Open(setup);
        await Page.EvaluateAsync("BitBlazorUI.Theme.setPair('cupertino-light', 'cupertino-dark')");

        // The storage is full: the next pick reaches the cookie alone.
        await Page.EvaluateAsync("() => { Storage.prototype.setItem = () => { throw new DOMException('full', 'QuotaExceededError'); }; }");
        await PickMaterial();
        Assert.AreEqual("cupertino-light cupertino-dark", await Stored("bit-theme-pair"));
        var picked = await Cookie("bit-theme-pair");
        StringAssert.Contains(picked, "material-light");

        await Open(setup);

        Assert.AreEqual(picked, await Cookie("bit-theme-pair"));
    }

    [TestMethod]
    public async Task APairInTheCookieThePageNoLongerOffers_IsReplacedByTheOneLocalStorageHolds()
    {
        var setup = $"{Both}&default=fluent2-light&available=fluent2-light,fluent2-dark,material-light,material-dark";
        await Open(setup);
        await PickMaterial();
        var picked = await Cookie("bit-theme-pair");
        await Page.EvaluateAsync("document.cookie = 'bit-theme-pair=' + encodeURIComponent('gone-light gone-dark') + '; path=/'");

        await Open(setup);

        await AssertTheme("material-light");
        Assert.AreEqual(picked, await Cookie("bit-theme-pair"));
    }

    private async Task AssertNothingIsStored()
    {
        Assert.IsNull(await Stored("bit-current-theme"));
        Assert.IsNull(await Stored("bit-theme-pair"));
        Assert.IsNull(await Cookie("bit-theme-preference"));
        Assert.IsNull(await Cookie("bit-theme-pair"));
    }

    private async Task Open(string query)
    {
        await Page.GotoAsync($"{BaseUrl}/regression/theme-host?{query}");
        await Page.WaitForFunctionAsync("typeof BitBlazorUI !== 'undefined' && !!BitBlazorUI.Theme");
    }

    private Task PickMaterial()
        => Page.EvaluateAsync("BitBlazorUI.Theme.setPair('material-light', 'material-dark')");

    // What the server makes of the cookies alone, before any script runs.
    private Task<string> ServerRender(string query)
        => Page.EvaluateAsync<string>("u => fetch(u).then(r => r.text())", $"/regression/theme-host?{query}");

    private Task<string?> Stored(string key)
        => Page.EvaluateAsync<string?>("k => localStorage.getItem(k)", key);

    private async Task<string?> Cookie(string name)
        => (await Page.Context.CookiesAsync()).FirstOrDefault(c => c.Name == name)?.Value;

    private Task AssertTheme(string theme)
        => Expect(Page.Locator("html")).ToHaveAttributeAsync("bit-theme", theme);
}
