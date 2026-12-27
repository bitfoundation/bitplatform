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

    private Task<string?> Stored(string key)
        => Page.EvaluateAsync<string?>("k => localStorage.getItem(k)", key);

    private async Task<string?> Cookie(string name)
        => (await Page.Context.CookiesAsync()).FirstOrDefault(c => c.Name == name)?.Value;

    private Task AssertTheme(string theme)
        => Expect(Page.Locator("html")).ToHaveAttributeAsync("bit-theme", theme);
}
