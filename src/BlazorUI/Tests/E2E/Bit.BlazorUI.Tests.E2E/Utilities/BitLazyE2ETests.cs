namespace Bit.BlazorUI.Tests.E2E.Utilities;

/// <summary>
/// Drives BitLazy at /e2e/lazy in a real browser: content below the fold left out (placeholder in its place) until it is
/// scrolled near, then rendered once and kept - with its DOM state - when scrolled away and back; the default RootMargin
/// rendering ahead of a zero one at the same height; a lazy inside an element that scrolls its own content waiting for
/// that element; the prerendered HTML with and without Prerender; and the observers released, by rendering and by
/// disposal.
/// </summary>
[TestClass]
[E2ERetry]
public class BitLazyE2ETests : E2ETestBase
{
    private const string Route = "/e2e/lazy";

    // The IntersectionObservers BitLazy (and BitBasicList) registered and have not released.
    private const string ObserverCount = "() => Object.keys(BitBlazorUI.Observers._intersectionObservers).length";

    private async Task ScrollToAsync(string selector)
    {
        await Page.Locator(selector).ScrollIntoViewIfNeededAsync();
    }

    [TestMethod]
    public async Task ContentBelowTheFold_IsRenderedOnlyOnceItIsScrolledNear()
    {
        await OpenAsync(Route);

        await Expect(Page.Locator("#basic-content")).ToHaveCountAsync(0);
        await Expect(Page.Locator("#basic-placeholder")).ToHaveCountAsync(1);
        await Expect(Page.Locator("#basic-visible")).ToHaveTextAsync("0");

        await ScrollToAsync("#lzy-basic");

        await Expect(Page.Locator("#basic-content")).ToBeVisibleAsync();
        await Expect(Page.Locator("#basic-placeholder")).ToHaveCountAsync(0);
        await Expect(Page.Locator("#basic-visible")).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task RenderedContent_StaysWithItsStateWhenScrolledAwayAndBack()
    {
        await OpenAsync(Route);

        await ScrollToAsync("#lzy-basic");
        await Page.Locator("#basic-input").FillAsync("kept");

        await Page.EvaluateAsync("() => window.scrollTo(0, 0)");
        await Page.WaitForTimeoutAsync(300);
        await ScrollToAsync("#lzy-basic");

        await Expect(Page.Locator("#basic-input")).ToHaveValueAsync("kept");
        await Expect(Page.Locator("#basic-visible")).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task TheDefaultRootMargin_RendersAheadOfTheViewport()
    {
        await OpenAsync(Route);

        // Both lazies of the row 100px below the bottom of the viewport: within the default 200px, outside 0px.
        await Page.EvaluateAsync(@"() => {
            const top = document.getElementById('lzy-margin-default').getBoundingClientRect().top + window.scrollY;
            window.scrollTo(0, top - window.innerHeight - 100);
        }");

        await Expect(Page.Locator("#margin-default-content")).ToHaveCountAsync(1);
        await Expect(Page.Locator("#margin-default-visible")).ToHaveTextAsync("1");

        // The two were observed in the same frame, so the zero margin one would have been reported by now.
        await Page.WaitForTimeoutAsync(500);
        await Expect(Page.Locator("#margin-zero-content")).ToHaveCountAsync(0);
        await Expect(Page.Locator("#margin-zero-visible")).ToHaveTextAsync("0");

        await ScrollToAsync("#lzy-margin-zero");

        await Expect(Page.Locator("#margin-zero-content")).ToHaveCountAsync(1);
        await Expect(Page.Locator("#margin-zero-visible")).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task InsideAScrollingElement_ItWaitsForThatElementToScrollItIntoView()
    {
        await OpenAsync(Route);

        // The box is in the viewport, and the lazy within 200px of it, but clipped by the box.
        await Page.WaitForTimeoutAsync(500);
        await Expect(Page.Locator("#box-content")).ToHaveCountAsync(0);
        await Expect(Page.Locator("#box-visible")).ToHaveTextAsync("0");

        await Page.EvaluateAsync("() => { const box = document.getElementById('lzy-scroll'); box.scrollTop = box.scrollHeight; }");

        await Expect(Page.Locator("#box-content")).ToBeVisibleAsync();
        await Expect(Page.Locator("#box-visible")).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task ThePrerenderedHtml_HoldsTheContentOnlyWithPrerender()
    {
        var response = await Page.APIRequest.GetAsync($"{BaseUrl}{Route}");
        var html = await response.TextAsync();

        Assert.IsTrue(response.Ok);
        StringAssert.Contains(html, "id=\"pre-content\"");
        Assert.DoesNotContain("id=\"nopre-content\"", html);
        Assert.DoesNotContain("id=\"basic-content\"", html);
        StringAssert.Contains(html, "id=\"basic-placeholder\"");
    }

    [TestMethod]
    public async Task Observers_AreReleasedOnceTheContentRendersAndWhenDisposed()
    {
        await OpenAsync(Route);

        // Every lazy below the fold is waiting - the scroll box, the margin row, basic, the one without Prerender and the
        // disposable one - but the one with Prerender: the interactive render keeps what its prerender rendered.
        await Page.WaitForFunctionAsync($"() => ({ObserverCount})() === 6");
        await Expect(Page.Locator("#pre-content")).ToHaveCountAsync(1);
        await Expect(Page.Locator("#nopre-content")).ToHaveCountAsync(0);

        await ScrollToAsync("#lzy-basic");
        await Expect(Page.Locator("#basic-content")).ToBeVisibleAsync();
        await Page.WaitForFunctionAsync($"() => ({ObserverCount})() === 5");

        await Page.Locator("#toggle-disposable").ClickAsync();
        await Expect(Page.Locator("#lzy-disposable")).ToHaveCountAsync(0);
        await Page.WaitForFunctionAsync($"() => ({ObserverCount})() === 4");
    }
}
