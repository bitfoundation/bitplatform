using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Surfaces;

/// <summary>
/// End-to-end tests of CloseOnBack on BitModal, BitDialog, BitPanel and the drawer of BitNavPanel, and on the modals and
/// panels of the services, over the real history of a browser (/e2e/surface-back): going back closes the surface and keeps the page, unseen by the
/// router; a surface closed any other way leaves no entry behind; nested surfaces close one at a time; a guard keeps the
/// surface and the page; and the navigations of the app - out of a surface, behind one, right after one closes - end up
/// where they were going, with one press per page on the way back.
/// </summary>
[TestClass]
[E2ERetry]
public class SurfaceBackE2ETests : E2ETestBase
{
    private const string PagePath = "/e2e/surface-back";

    // How long the script leaves an entry (Utils.BACK_DELAY), with room for the traversal that follows.
    private const int SettleTime = 500;

    // Opened through a link, so that there is a page of the app to go back to.
    private async Task OpenPageAsync(string link = "#link-to-page")
    {
        await OpenAsync("/e2e/surface-back-start");
        await Page.Locator(link).ClickAsync();
        await WaitForStatusAsync("Ready");
        await Expect(Page.Locator("#btn-state")).ToBeVisibleAsync();
        await Page.Locator("#btn-state").ClickAsync();
        await Expect(Page.Locator("#back-state")).ToHaveTextAsync("1");
    }

    private async Task ShowAsync(string button, string surface)
    {
        await Page.Locator(button).ClickAsync();
        await Expect(Page.Locator(surface)).ToBeVisibleAsync();
        await WaitForDepthAsync(1);
    }

    private Task WaitForDepthAsync(int depth) =>
        Page.WaitForFunctionAsync("depth => (history.state?._bitBack?.depth ?? 0) === depth && !BitBlazorUI.Utils._back.traversal", depth);

    private Task GoBackAsync() => Page.EvaluateAsync("() => history.back()");

    // The page is still the one the test opened: it was neither left nor rendered anew, and the router heard of nothing.
    private async Task AssertPageKeptAsync()
    {
        await Page.WaitForTimeoutAsync(SettleTime);
        await Expect(Page.Locator("#back-state")).ToHaveTextAsync("1", new() { Timeout = 3000 });
        await Expect(Page.Locator("#back-navigations")).ToHaveTextAsync("0", new() { Timeout = 3000 });
        Assert.AreEqual(PagePath, new Uri(Page.Url).AbsolutePath);
    }

    private async Task AssertNextBackLeavesAsync()
    {
        await Page.WaitForTimeoutAsync(SettleTime);
        await GoBackAsync();
        await Expect(Page.Locator("#start-page")).ToBeVisibleAsync();
    }

    [TestMethod]
    [DataRow("#btn-modal", "#modal-content", "modal")]
    [DataRow("#btn-dialog", "#back-dialog", "dialog:Back")]
    [DataRow("#btn-panel", "#back-panel .bit-pnl-cnt.bit-pnl-opn", "panel:Back")]
    [DataRow("#btn-service-modal", "#service-modal-content", "service-modal:True")]
    [DataRow("#btn-service-panel", "#service-panel-content", "service-panel:True")]
    public async Task Back_ClosesTheSurfaceAndKeepsThePage(string button, string surface, string log)
    {
        await OpenPageAsync();
        await ShowAsync(button, surface);

        await GoBackAsync();

        await Expect(Page.Locator(surface)).ToBeHiddenAsync();
        await Expect(Page.Locator("#back-log")).ToHaveTextAsync(log);
        await AssertPageKeptAsync();

        // Opened again, it holds the page again.
        await ShowAsync(button, surface);
        await GoBackAsync();
        await Expect(Page.Locator(surface)).ToBeHiddenAsync();
        await AssertPageKeptAsync();

        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    public async Task Back_WithoutCloseOnBack_LeavesThePage()
    {
        await OpenPageAsync();
        await Page.Locator("#btn-plain").ClickAsync();
        await Expect(Page.Locator("#plain-content")).ToBeVisibleAsync();

        await GoBackAsync();

        await Expect(Page.Locator("#start-page")).ToBeVisibleAsync();
    }

    [TestMethod]
    [DataRow("button")]
    [DataRow("escape")]
    public async Task ClosingAnotherWay_TakesTheEntryOut(string way)
    {
        await OpenPageAsync();
        await ShowAsync("#btn-modal", "#modal-content");

        if (way == "button") await Page.Locator("#modal-close").ClickAsync();
        else await Page.Locator("#modal-close").PressAsync("Escape");

        await Expect(Page.Locator("#modal-content")).ToBeHiddenAsync();
        await WaitForDepthAsync(0);
        await AssertPageKeptAsync();
        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    public async Task Back_ClosesNestedSurfacesOneAtATime()
    {
        await OpenPageAsync();
        await ShowAsync("#btn-modal", "#modal-content");
        await Page.Locator("#modal-inner").ClickAsync();
        await Expect(Page.Locator("#back-dialog")).ToBeVisibleAsync();
        await WaitForDepthAsync(2);

        await GoBackAsync();
        await Expect(Page.Locator("#back-dialog")).ToBeHiddenAsync();
        await AssertPageKeptAsync();
        await Expect(Page.Locator("#modal-content")).ToBeVisibleAsync();

        await GoBackAsync();
        await Expect(Page.Locator("#modal-content")).ToBeHiddenAsync();
        await AssertPageKeptAsync();
        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    public async Task Back_OverTwoEntriesAtOnce_ClosesBothSurfaces()
    {
        await OpenPageAsync();
        await ShowAsync("#btn-modal", "#modal-content");
        await Page.Locator("#modal-inner").ClickAsync();
        await WaitForDepthAsync(2);

        await Page.EvaluateAsync("() => history.go(-2)");

        await Expect(Page.Locator("#back-dialog")).ToBeHiddenAsync();
        await Expect(Page.Locator("#modal-content")).ToBeHiddenAsync();
        await AssertPageKeptAsync();
        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    public async Task ARefusedBack_KeepsTheSurfaceAndThePage()
    {
        await OpenPageAsync();
        await ShowAsync("#btn-guard", "#guard-content");

        for (var i = 0; i < 3; i++)
        {
            await GoBackAsync();
            await Page.WaitForTimeoutAsync(SettleTime);
            await WaitForDepthAsync(1);
            await Expect(Page.Locator("#guard-content")).ToBeVisibleAsync();
        }

        await Page.Locator("#guard-allow").ClickAsync();
        await GoBackAsync();

        await Expect(Page.Locator("#guard-content")).ToBeHiddenAsync();
        await AssertPageKeptAsync();
        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    [DataRow("#ask-discard", false)]
    [DataRow("#ask-keep", true)]
    public async Task BackPressedWhileTheGuardIsAsking_NeitherLeavesNorAsksAgain(string answer, bool stays)
    {
        await OpenPageAsync();
        await ShowAsync("#btn-ask", "#ask-content");

        await GoBackAsync();
        await Expect(Page.Locator("#ask-keep")).ToBeVisibleAsync();
        await WaitForDepthAsync(1);

        await GoBackAsync();
        await AssertPageKeptAsync();
        await WaitForDepthAsync(1);
        await Expect(Page.Locator("#back-log")).ToHaveTextAsync("asked");

        await Page.Locator(answer).ClickAsync();
        await WaitForDepthAsync(stays ? 1 : 0);
        await AssertPageKeptAsync();

        if (stays)
        {
            await Expect(Page.Locator("#ask-content")).ToBeVisibleAsync();
        }
        else
        {
            await Expect(Page.Locator("#ask-content")).ToBeHiddenAsync();
            await AssertNextBackLeavesAsync();
        }
    }

    // The second press as soon as the first has landed, before the entry it took is given back.
    private Task GoBackTwiceAsync() => Page.EvaluateAsync("""
        () => new Promise(resolve => {
            const next = () => {
                if (history.state?._bitBack?.depth !== 0) return setTimeout(next, 1);
                history.back();
                resolve();
            };
            history.back();
            next();
        })
        """);

    [TestMethod]
    [DataRow("#ask-discard", false, true)]
    [DataRow("#ask-keep", true, true)]
    [DataRow("#ask-discard", false, false)]
    [DataRow("#ask-keep", true, false)]
    public async Task BackPressedAgainBeforeTheEntryIsGivenBack_KeepsThePage(string answer, bool stays, bool navigationApi)
    {
        if (navigationApi is false) await Page.AddInitScriptAsync("Object.defineProperty(window, 'navigation', { value: undefined });");

        await OpenPageAsync();
        await ShowAsync("#btn-ask", "#ask-content");

        await GoBackTwiceAsync();
        await AssertPageKeptAsync();
        await WaitForDepthAsync(1);
        await Expect(Page.Locator("#ask-content")).ToBeVisibleAsync();
        await Expect(Page.Locator("#back-log")).ToHaveTextAsync("asked");

        await Page.Locator(answer).ClickAsync();
        await WaitForDepthAsync(stays ? 1 : 0);
        await AssertPageKeptAsync();
        if (stays is false) await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    public async Task BackPressedTwice_ClosesTheSurfaceAndThenLeaves()
    {
        await OpenPageAsync();
        await ShowAsync("#btn-modal", "#modal-content");
        // An app that takes a moment to answer, though less than the entry is waited for.
        await Page.EvaluateAsync("""
            () => {
                const layer = BitBlazorUI.Utils._back.layers[0];
                const target = layer.dotnetObj;
                layer.dotnetObj = { invokeMethodAsync: name => new Promise(r => setTimeout(r, 40)).then(() => target.invokeMethodAsync(name)) };
            }
            """);

        await GoBackTwiceAsync();

        await Expect(Page.Locator("#start-page")).ToBeVisibleAsync();
        await Page.WaitForTimeoutAsync(SettleTime);
        await Expect(Page.Locator("#start-page")).ToBeVisibleAsync();
    }

    // The one on top is the one opened last, not the one that was asked to close on Back last.
    [TestMethod]
    public async Task CloseOnBackSetOnAnOpenSurface_LeavesTheOneOverItOnTop()
    {
        await OpenPageAsync();
        await Page.Locator("#btn-plain").ClickAsync();
        await Expect(Page.Locator("#plain-content")).ToBeVisibleAsync();
        await Page.EvaluateAsync("() => document.querySelector('#btn-dialog').click()");
        await Expect(Page.Locator("#back-dialog")).ToBeVisibleAsync();
        await WaitForDepthAsync(1);
        await Page.EvaluateAsync("() => document.querySelector('#plain-back').click()");
        await WaitForDepthAsync(2);

        await GoBackAsync();
        await Expect(Page.Locator("#back-dialog")).ToBeHiddenAsync();
        await AssertPageKeptAsync();
        await Expect(Page.Locator("#plain-content")).ToBeVisibleAsync();

        await GoBackAsync();
        await Expect(Page.Locator("#plain-content")).ToBeHiddenAsync();
        await AssertPageKeptAsync();
        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    public async Task Back_OnABlockingDialog_IsRefusedAndSaysSo()
    {
        await OpenPageAsync();
        await ShowAsync("#btn-blocking", "#back-blocking");

        await GoBackAsync();

        await Expect(Page.Locator("#back-log")).ToHaveTextAsync("prevented:Back");
        await AssertPageKeptAsync();
        await WaitForDepthAsync(1);
        await Expect(Page.Locator("#back-blocking")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task Forward_AfterBackClosedASurface_KeepsThePage()
    {
        await OpenPageAsync();
        await ShowAsync("#btn-modal", "#modal-content");
        await GoBackAsync();
        await Expect(Page.Locator("#modal-content")).ToBeHiddenAsync();
        await AssertPageKeptAsync();

        await Page.EvaluateAsync("() => history.forward()");

        await AssertPageKeptAsync();
        await WaitForDepthAsync(0);
        await Expect(Page.Locator("#modal-content")).ToBeHiddenAsync();
        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    public async Task ALinkInsideASurface_LeavesOnePressPerPageOnTheWayBack()
    {
        await OpenPageAsync();
        await ShowAsync("#btn-modal", "#modal-content");
        await Page.Locator("#modal-link").ClickAsync();
        await Expect(Page.Locator("#start-page")).ToBeVisibleAsync();

        await GoBackAsync();
        await Expect(Page.Locator("#btn-modal")).ToBeVisibleAsync();
        await WaitForDepthAsync(0);

        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(50)]
    [DataRow(90)]
    [DataRow(100)]
    [DataRow(105)]
    [DataRow(110)]
    [DataRow(120)]
    [DataRow(300)]
    public async Task NavigatingRightAfterClosing_IsNotUndone(int delay)
    {
        await OpenPageAsync();
        await ShowAsync("#btn-modal", "#modal-content");
        await Page.Locator("#modal-delay").FillAsync(delay.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await Page.Locator("#modal-navigate").ClickAsync();

        await Expect(Page.Locator("#back-section")).ToHaveTextAsync("next");
        await Page.WaitForTimeoutAsync(SettleTime);
        Assert.AreEqual($"{PagePath}/next", new Uri(Page.Url).AbsolutePath);
        await Expect(Page.Locator("#back-section")).ToHaveTextAsync("next");

        await GoBackAsync();
        await Expect(Page.Locator("#back-section")).ToHaveTextAsync("-");
        await AssertNextBackLeavesAsync();
    }

    // The same at its worst: the navigation comes while the script's own history.go is on its way, which the delays above
    // only hit by chance. Without the Navigation API (older Firefox and Safari) the script goes by the length of the history.
    [TestMethod]
    [DataRow(-1, true)]
    [DataRow(0, true)]
    [DataRow(1, true)]
    [DataRow(3, true)]
    [DataRow(-1, false)]
    [DataRow(0, false)]
    public async Task NavigatingWhileTheEntryIsTakenOut_IsNotUndone(int delay, bool navigationApi)
    {
        if (navigationApi is false)
        {
            // Every Chromium the script supports has the API, and one without it forgets the entry (see handleBackEntryChange).
            if (await Page.EvaluateAsync<bool>("() => /Chrome/.test(navigator.userAgent)")) Assert.Inconclusive("Chromium always has the Navigation API.");

            await Page.AddInitScriptAsync("Object.defineProperty(window, 'navigation', { value: undefined });");
        }

        await OpenPageAsync();
        await ShowAsync("#btn-modal", "#modal-content");
        await Page.EvaluateAsync("""
            delay => {
                const go = history.go;
                history.go = function (delta) {
                    history.go = go;
                    history.go(delta);
                    const navigate = () => Blazor.navigateTo('/e2e/surface-back/next');
                    if (delay < 0) navigate(); else setTimeout(navigate, delay);
                };
            }
            """, delay);

        await Page.Locator("#modal-close").ClickAsync();

        await Expect(Page.Locator("#back-section")).ToHaveTextAsync("next");
        await Page.WaitForTimeoutAsync(SettleTime);
        Assert.AreEqual($"{PagePath}/next", new Uri(Page.Url).AbsolutePath);

        await GoBackAsync();
        await Expect(Page.Locator("#back-section")).ToHaveTextAsync("-");
        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    public async Task ASurfaceReplacingAnother_TakesItsEntryOver()
    {
        await OpenPageAsync();
        await ShowAsync("#btn-modal", "#modal-content");
        var length = await Page.EvaluateAsync<int>("() => history.length");

        await Page.Locator("#modal-swap").ClickAsync();
        await Expect(Page.Locator("#back-panel .bit-pnl-cnt.bit-pnl-opn")).ToBeVisibleAsync();
        await AssertPageKeptAsync();
        await WaitForDepthAsync(1);
        Assert.IsTrue(await Page.EvaluateAsync<int>("() => history.length") <= length + 1);

        await GoBackAsync();
        await Expect(Page.Locator("#back-panel .bit-pnl-cnt.bit-pnl-opn")).ToHaveCountAsync(0);
        await AssertPageKeptAsync();
        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    public async Task ReplacingTheUrlBehindASurface_IsKeptWhenBackClosesIt()
    {
        await OpenPageAsync();
        await ShowAsync("#btn-panel", "#back-panel .bit-pnl-cnt.bit-pnl-opn");
        var length = await Page.EvaluateAsync<int>("() => history.length");

        await Page.Locator("#panel-filter").ClickAsync();
        await Expect(Page.Locator("#back-query")).ToHaveTextAsync("?filter=1");
        await WaitForDepthAsync(1);
        await Page.Locator("#panel-filter").ClickAsync();
        await Expect(Page.Locator("#back-query")).ToHaveTextAsync("?filter=2");
        await WaitForDepthAsync(1);
        Assert.AreEqual(length, await Page.EvaluateAsync<int>("() => history.length"));

        await GoBackAsync();

        await Expect(Page.Locator("#back-panel .bit-pnl-cnt.bit-pnl-opn")).ToHaveCountAsync(0);
        await Page.WaitForTimeoutAsync(SettleTime);
        Assert.AreEqual("?filter=2", new Uri(Page.Url).Query);
        await Expect(Page.Locator("#back-query")).ToHaveTextAsync("?filter=2");
        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    [DataRow("#btn-panel", "#panel-section", "#back-panel .bit-pnl-cnt.bit-pnl-opn")]
    [DataRow("#btn-service-modal", "#service-modal-navigate", "#service-modal-content")]
    public async Task ASurfaceThatOutlivesANavigation_ClosesOnBackOverTheNewPage(string button, string navigate, string surface)
    {
        await OpenPageAsync();
        await ShowAsync(button, surface);
        await Page.Locator(navigate).ClickAsync();
        await Expect(Page.Locator("#back-section")).ToHaveTextAsync("next");
        await WaitForDepthAsync(1);

        await GoBackAsync();
        await Expect(Page.Locator(surface)).ToHaveCountAsync(0);
        await Page.WaitForTimeoutAsync(SettleTime);
        await Expect(Page.Locator("#back-section")).ToHaveTextAsync("next");

        await GoBackAsync();
        await Expect(Page.Locator("#back-section")).ToHaveTextAsync("-");
        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    public async Task Back_KeepsWhereThePageBehindWasScrolledTo()
    {
        await OpenPageAsync();
        await ShowAsync("#btn-modeless", "#back-modeless .bit-pnl-cnt.bit-pnl-opn");
        await Page.EvaluateAsync("() => window.scrollTo(0, 900)");
        await Page.WaitForTimeoutAsync(SettleTime);

        await GoBackAsync();

        await Expect(Page.Locator("#back-modeless .bit-pnl-cnt.bit-pnl-opn")).ToHaveCountAsync(0);
        await Page.WaitForTimeoutAsync(SettleTime);
        Assert.AreEqual(900, await Page.EvaluateAsync<double>("() => window.scrollY"), 1);
        Assert.AreEqual("auto", await Page.EvaluateAsync<string>("() => history.scrollRestoration"));
    }

    // The browser gives a page reloaded with a surface open the entry of that surface, before any script of the surfaces
    // has run. With a navigation lock, a press the router took for one of no distance would reload the page.
    [TestMethod]
    [DataRow("#link-to-page")]
    [DataRow("#link-to-locked")]
    public async Task ReloadedWhileOpen_TheNextBackLeaves(string link)
    {
        await OpenPageAsync(link);
        await ShowAsync("#btn-modal", "#modal-content");
        await ReloadAsync();
        await Expect(Page.Locator("#modal-content")).ToBeHiddenAsync();

        await GoBackAsync();

        await Expect(Page.Locator("#start-page")).ToBeVisibleAsync();
        await Page.WaitForTimeoutAsync(SettleTime);
        await Expect(Page.Locator("#start-page")).ToBeVisibleAsync();
    }

    [TestMethod]
    [DataRow("#link-to-page")]
    [DataRow("#link-to-locked")]
    public async Task GoingBackRightAfterClosing_LeavesThePage(string link)
    {
        await OpenPageAsync(link);
        await ShowAsync("#btn-modal", "#modal-content");

        await Page.Locator("#modal-save").ClickAsync();

        await Expect(Page.Locator("#start-page")).ToBeVisibleAsync();
        await Page.WaitForTimeoutAsync(SettleTime);
        await Expect(Page.Locator("#start-page")).ToBeVisibleAsync();
    }

    [TestMethod]
    [DataRow("#link-to-page")]
    [DataRow("#link-to-locked")]
    public async Task TwoQuickBacks_FromAPageOpenedInsideASurface_AreTwoPages(string link)
    {
        await OpenPageAsync(link);
        await ShowAsync("#btn-modal", "#modal-content");
        await Page.Locator("#modal-link-locked").ClickAsync();
        await Expect(Page.Locator("#lock-page")).ToBeVisibleAsync();
        await WaitForStatusAsync("Ready");
        await Page.Locator("#lock-allow").ClickAsync();
        await Expect(Page.Locator("#lock-allowed")).ToHaveTextAsync("True");

        // The second press as soon as the page is back, before the script takes the entry the surface left out itself: WebKit
        // makes one traversal of two that are asked for within the same few milliseconds.
        await Page.EvaluateAsync("""
            () => new Promise(resolve => {
                const next = () => {
                    if (!document.querySelector('#btn-modal')) return setTimeout(next, 1);
                    history.back();
                    resolve();
                };
                history.back();
                next();
            })
            """);

        await Expect(Page.Locator("#start-page")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task ASurfaceOverIt_WithoutCloseOnBack_HoldsThePress()
    {
        await OpenPageAsync();
        await ShowAsync("#btn-modal", "#modal-content");
        await Page.Locator("#modal-plain").ClickAsync();
        await Expect(Page.Locator("#plain-content")).ToBeVisibleAsync();

        for (var i = 0; i < 2; i++)
        {
            await GoBackAsync();
            await AssertPageKeptAsync();
            await WaitForDepthAsync(1);
            await Expect(Page.Locator("#plain-content")).ToBeVisibleAsync();
            await Expect(Page.Locator("#modal-content")).ToBeVisibleAsync();
        }

        await Page.Locator("#plain-close").ClickAsync();
        await Expect(Page.Locator("#plain-content")).ToBeHiddenAsync();
        await GoBackAsync();
        await Expect(Page.Locator("#modal-content")).ToBeHiddenAsync();
        await AssertPageKeptAsync();
        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    public async Task AModelessSurfaceOverIt_WithoutCloseOnBack_DoesNotHoldThePress()
    {
        await OpenPageAsync();
        await ShowAsync("#btn-modal", "#modal-content");
        await Page.Locator("#modal-loose").ClickAsync();
        await Expect(Page.Locator("#back-loose .bit-pnl-cnt.bit-pnl-opn")).ToBeVisibleAsync();

        await GoBackAsync();

        await Expect(Page.Locator("#modal-content")).ToBeHiddenAsync();
        await AssertPageKeptAsync();
    }

    // On a phone, where the nav panel is a drawer.
    private async Task OpenNavDrawerAsync()
    {
        await Page.SetViewportSizeAsync(390, 844);
        await OpenPageAsync();
        await Expect(Page.Locator("#back-nav")).ToHaveClassAsync(HasClass("bit-npn-drw"));
        await ShowAsync("#btn-nav", "#back-nav");
    }

    [TestMethod]
    public async Task Back_ClosesTheNavDrawerAndKeepsThePage()
    {
        await OpenNavDrawerAsync();

        for (var i = 0; i < 2; i++)
        {
            await GoBackAsync();
            await Expect(Page.Locator("#back-nav")).ToBeHiddenAsync();
            await Expect(Page.Locator("#nav-open")).ToHaveTextAsync("False");
            await AssertPageKeptAsync();

            // Opened again, it holds the page again.
            if (i == 0) await ShowAsync("#btn-nav", "#back-nav");
        }

        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    [DataRow("button")]
    [DataRow("escape")]
    public async Task ClosingTheNavDrawerAnotherWay_TakesTheEntryOut(string way)
    {
        await OpenNavDrawerAsync();

        var close = Page.Locator("#back-nav .bit-npn-cbn");
        if (way == "button") await close.ClickAsync();
        else await close.PressAsync("Escape");

        await Expect(Page.Locator("#back-nav")).ToBeHiddenAsync();
        await WaitForDepthAsync(0);
        await AssertPageKeptAsync();
        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    public async Task AnItemOfTheNavDrawer_NavigatesAndIsOnePressAwayFromThePage()
    {
        await OpenNavDrawerAsync();

        await Page.Locator("#back-nav .bit-nav-ict[title='Next']").ClickAsync();
        await Expect(Page.Locator("#back-section")).ToHaveTextAsync("next");
        await Expect(Page.Locator("#back-nav")).ToBeHiddenAsync();
        await Page.WaitForTimeoutAsync(SettleTime);
        Assert.AreEqual($"{PagePath}/next", new Uri(Page.Url).AbsolutePath);

        await GoBackAsync();
        await Expect(Page.Locator("#back-section")).ToHaveTextAsync("-");
        await Expect(Page.Locator("#back-nav")).ToBeHiddenAsync();

        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    public async Task Back_ClosesASurfaceOverTheNavDrawerFirst()
    {
        const string panel = "#back-panel .bit-pnl-cnt.bit-pnl-opn";

        await OpenNavDrawerAsync();
        await Page.Locator("#nav-panel-over").ClickAsync();
        await Expect(Page.Locator(panel)).ToBeVisibleAsync();
        await WaitForDepthAsync(2);

        await GoBackAsync();
        await Expect(Page.Locator(panel)).ToBeHiddenAsync();
        await AssertPageKeptAsync();
        await Expect(Page.Locator("#nav-open")).ToHaveTextAsync("True");

        await GoBackAsync();
        await Expect(Page.Locator("#back-nav")).ToBeHiddenAsync();
        await AssertPageKeptAsync();
        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    public async Task ASurfaceOverTheNavDrawer_WithoutCloseOnBack_HoldsThePress()
    {
        await OpenNavDrawerAsync();
        await Page.Locator("#nav-plain-over").ClickAsync();
        await Expect(Page.Locator("#plain-content")).ToBeVisibleAsync();

        await GoBackAsync();

        await AssertPageKeptAsync();
        await WaitForDepthAsync(1);
        await Expect(Page.Locator("#plain-content")).ToBeVisibleAsync();
        await Expect(Page.Locator("#nav-open")).ToHaveTextAsync("True");

        // The user can answer it: the overlay of the drawer is under it, along with the drawer.
        await Page.Locator("#plain-close").ClickAsync();
        await Expect(Page.Locator("#plain-content")).ToBeHiddenAsync();
        await Expect(Page.Locator("#nav-open")).ToHaveTextAsync("True");
    }

    // The navigation takes its time, and the script takes the entry of the closed drawer out meanwhile unless it waits.
    [TestMethod]
    [DataRow("Elsewhere", "https://elsewhere.test/page", 50)]
    [DataRow("Elsewhere", "https://elsewhere.test/page", 800)]
    [DataRow("Unrouted", "/unrouted/page", 50)]
    [DataRow("Unrouted", "/unrouted/page", 800)]
    public async Task AnItemOfTheNavDrawer_ToAnotherDocument_OpensItOnePressAway(string item, string url, int delay)
    {
        // The connection of the page being left goes down as it is left, which Firefox still raises there, uncaught.
        AllowConsoleErrors = true;
        AllowPageErrors = IsFirefox;

        await Page.RouteAsync(new Regex(Regex.Escape(url)), async route =>
        {
            await Task.Delay(delay);
            await route.FulfillAsync(new() { ContentType = "text/html", Body = "<!DOCTYPE html><p id='elsewhere'>Elsewhere</p>" });
        });

        await OpenNavDrawerAsync();
        await Page.Locator($"#back-nav .bit-nav-ict[title='{item}']").ClickAsync();

        await Expect(Page.Locator("#elsewhere")).ToBeVisibleAsync();
        await Page.WaitForTimeoutAsync(SettleTime);
        Assert.AreEqual(url, item == "Elsewhere" ? Page.Url : new Uri(Page.Url).PathAndQuery);

        await GoBackAsync();
        await WaitForStatusAsync("Ready");
        await Expect(Page.Locator("#btn-nav")).ToBeVisibleAsync();
        Assert.AreEqual(PagePath, new Uri(Page.Url).AbsolutePath);
    }

    [TestMethod]
    public async Task Back_ClosesAMenuInsideTheNavDrawerFirst()
    {
        await OpenNavDrawerAsync();
        await Page.Locator("#nav-menu button").First.ClickAsync();
        var menu = Page.GetByRole(AriaRole.Menuitem, new() { Name = "Two" });
        await Expect(menu).ToBeVisibleAsync();

        await GoBackAsync();
        await Expect(menu).ToBeHiddenAsync();
        await AssertPageKeptAsync();
        await Expect(Page.Locator("#nav-open")).ToHaveTextAsync("True");
        await WaitForDepthAsync(1);

        await GoBackAsync();
        await Expect(Page.Locator("#back-nav")).ToBeHiddenAsync();
        await AssertPageKeptAsync();
        await AssertNextBackLeavesAsync();
    }

    // A call sent while the connection of a circuit is down never settles.
    [TestMethod]
    public async Task APressThatIsLost_IsAskedAgainOnTheNextOne()
    {
        await OpenNavDrawerAsync();
        await Page.EvaluateAsync("""
            () => {
                const layer = BitBlazorUI.Utils._back.layers[0];
                window.heard = layer.dotnetObj;
                layer.dotnetObj = { invokeMethodAsync: () => new Promise(() => { }) };
            }
            """);

        await GoBackAsync();
        await WaitForDepthAsync(1);
        await Page.EvaluateAsync("() => { BitBlazorUI.Utils._back.layers[0].dotnetObj = window.heard; }");
        await Page.WaitForFunctionAsync("() => BitBlazorUI.Utils._back.layers[0].state === 'open'");

        await GoBackAsync();
        await Expect(Page.Locator("#back-nav")).ToBeHiddenAsync();
        await AssertPageKeptAsync();
        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    public async Task ANavDrawerThatWasAColumnForAWhile_StaysUnderWhatWasOpenedOverIt()
    {
        const string panel = "#back-panel .bit-pnl-cnt.bit-pnl-opn";

        await OpenNavDrawerAsync();
        await Page.Locator("#nav-panel-over").ClickAsync();
        await Expect(Page.Locator(panel)).ToBeVisibleAsync();
        await WaitForDepthAsync(2);

        await Page.SetViewportSizeAsync(1280, 800);
        await Expect(Page.Locator("#back-nav")).ToHaveClassAsync(HasClass("bit-npn-col"));
        await WaitForDepthAsync(1);
        await Page.SetViewportSizeAsync(390, 844);
        await Expect(Page.Locator("#back-nav")).ToHaveClassAsync(HasClass("bit-npn-drw"));
        await WaitForDepthAsync(2);

        await GoBackAsync();
        await Expect(Page.Locator(panel)).ToBeHiddenAsync();
        await AssertPageKeptAsync();
        await Expect(Page.Locator("#nav-open")).ToHaveTextAsync("True");
    }

    // The drawer covers the page whether it closes on Back or not.
    [TestMethod]
    public async Task ANavDrawerWithoutCloseOnBack_HoldsThePressForWhatIsUnderIt()
    {
        const string panel = "#back-modeless .bit-pnl-cnt.bit-pnl-opn";

        await OpenPageAsync();
        await ShowAsync("#btn-modeless", panel);
        await Page.Locator("#btn-nav-plain").ClickAsync();
        await Expect(Page.Locator("#back-nav-plain")).ToBeVisibleAsync();

        await GoBackAsync();
        await AssertPageKeptAsync();
        await Expect(Page.Locator(panel)).ToBeVisibleAsync();
        await Expect(Page.Locator("#nav-plain-open")).ToHaveTextAsync("True");
        await WaitForDepthAsync(1);
    }

    // At an url with a fragment, a browser takes a move between the entries of the page for a visit to that part of it.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task AtAPartOfThePage_TheFocusAndTheScrollStay(bool held)
    {
        await OpenNavDrawerAsync();
        await Page.Locator("#back-nav .bit-nav-ict[title='Part']").ClickAsync();
        await Page.WaitForFunctionAsync("() => location.hash === '#back-part'");
        await Expect(Page.Locator("#back-nav")).ToBeHiddenAsync();
        await Page.WaitForTimeoutAsync(SettleTime);

        // Away from that part, to where what opens the drawer is on the screen, so the focus handed back to it scrolls nothing.
        await Page.EvaluateAsync("() => window.scrollTo({ top: 0, behavior: 'instant' })");

        // By the keyboard: Safari does not focus a button that is clicked, and there would be nothing to hand the focus back to.
        await Page.Locator("#btn-nav").PressAsync("Enter");
        await WaitForDepthAsync(1);
        await Page.WaitForFunctionAsync("() => document.querySelector('#back-nav').contains(document.activeElement)");
        var scroll = await Page.EvaluateAsync<double>("() => window.scrollY");

        if (held)
        {
            await Page.Locator("#nav-plain-over").ClickAsync();
            await Expect(Page.Locator("#plain-content")).ToBeVisibleAsync();
            await Page.Locator("#plain-close").FocusAsync();
            await GoBackAsync();
            await Page.WaitForTimeoutAsync(SettleTime);
            await WaitForDepthAsync(1);
            await Expect(Page.Locator("#plain-close")).ToBeFocusedAsync();
        }
        else
        {
            await Page.Keyboard.PressAsync("Escape");
            await Expect(Page.Locator("#back-nav")).ToBeHiddenAsync();
            await WaitForDepthAsync(0);
            await Page.WaitForTimeoutAsync(SettleTime);
            await Expect(Page.Locator("#btn-nav")).ToBeFocusedAsync();
        }

        Assert.AreEqual(scroll, await Page.EvaluateAsync<double>("() => window.scrollY"), 1);
    }

    [TestMethod]
    public async Task ANavPanelThatIsAColumn_LeavesTheHistoryAlone()
    {
        await OpenNavDrawerAsync();

        // The open drawer turns into the column of a wide screen, and gives its entry up.
        await Page.SetViewportSizeAsync(1280, 800);
        await Expect(Page.Locator("#back-nav")).ToHaveClassAsync(HasClass("bit-npn-col"));
        await WaitForDepthAsync(0);
        await Expect(Page.Locator("#nav-open")).ToHaveTextAsync("True");
        await AssertPageKeptAsync();
        await Expect(Page.Locator("#back-nav")).ToBeVisibleAsync();

        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    public async Task Back_AfterALinkToAPartOfThePage_ClosesTheSurfaceFirst()
    {
        const string panel = "#back-panel .bit-pnl-cnt.bit-pnl-opn";

        await OpenPageAsync();
        await ShowAsync("#btn-panel", panel);
        await Page.Locator("#panel-anchor").ClickAsync();
        await Page.WaitForFunctionAsync("() => location.hash === '#back-part'");
        await Page.WaitForTimeoutAsync(SettleTime);

        if (await Page.EvaluateAsync<bool>("() => !window.navigation"))
        {
            // Nothing tells the script of the link here: the first press only takes the page back from it.
            await GoBackAsync();
            await Page.WaitForFunctionAsync("() => location.hash === ''");
        }

        await GoBackAsync();
        await Expect(Page.Locator(panel)).ToHaveCountAsync(0);
        await Expect(Page.Locator("#back-state")).ToHaveTextAsync("1");

        await Page.WaitForTimeoutAsync(SettleTime);
        if (await Page.EvaluateAsync<bool>("() => location.hash !== ''"))
        {
            await GoBackAsync();
            await Page.WaitForFunctionAsync("() => location.hash === ''");
        }

        await AssertNextBackLeavesAsync();
    }

    [TestMethod]
    public async Task Back_AfterARefusedOne_KeepsWhereThePageBehindWasScrolledTo()
    {
        const string panel = "#back-strict .bit-pnl-cnt.bit-pnl-opn";

        await OpenPageAsync();
        await ShowAsync("#btn-strict", panel);
        await Page.EvaluateAsync("() => window.scrollTo(0, 0)");
        await GoBackAsync();
        await Page.WaitForTimeoutAsync(SettleTime);
        await WaitForDepthAsync(1);
        await Expect(Page.Locator(panel)).ToBeVisibleAsync();

        await Page.Locator("#strict-allow").ClickAsync();
        await Page.EvaluateAsync("() => window.scrollTo(0, 900)");
        await Page.WaitForTimeoutAsync(SettleTime);
        await GoBackAsync();

        await Expect(Page.Locator(panel)).ToHaveCountAsync(0);
        await Page.WaitForTimeoutAsync(SettleTime);
        Assert.AreEqual(900, await Page.EvaluateAsync<double>("() => window.scrollY"), 1);
        Assert.AreEqual("auto", await Page.EvaluateAsync<string>("() => history.scrollRestoration"));
    }

    // An entry added while the user has not touched the page since the last press is one a browser may skip on the next: the
    // confirmation takes the entry the press has just left instead, and no press after it adds any.
    [TestMethod]
    public async Task AConfirmationClosingOnBack_AddsNoEntryAndKeepsTheSurface()
    {
        await OpenPageAsync();
        await ShowAsync("#btn-confirm", "#form-content");
        var length = await Page.EvaluateAsync<int>("() => history.length");
        await Page.EvaluateAsync("() => { const push = history.pushState; window.pushes = 0; history.pushState = function () { window.pushes++; return push.apply(this, arguments); }; }");

        for (var i = 1; i <= 2; i++)
        {
            await GoBackAsync();
            await Expect(Page.Locator("#back-confirm")).ToBeVisibleAsync();
            await Page.WaitForTimeoutAsync(SettleTime);
            await WaitForDepthAsync(1);

            await GoBackAsync();
            await Expect(Page.Locator("#back-confirm")).ToBeHiddenAsync();
            await AssertPageKeptAsync();
            await WaitForDepthAsync(1);
            await Expect(Page.Locator("#form-content")).ToBeVisibleAsync();
            await Expect(Page.Locator("#back-log")).ToHaveTextAsync(string.Join(",", Enumerable.Repeat("asked", i)));
        }

        Assert.AreEqual(0, await Page.EvaluateAsync<int>("() => window.pushes"));
        Assert.AreEqual(length, await Page.EvaluateAsync<int>("() => history.length"));

        await GoBackAsync();
        await Page.Locator("#back-confirm .bit-dlg-okb").ClickAsync();
        await Expect(Page.Locator("#form-content")).ToBeHiddenAsync();
        await AssertPageKeptAsync();
        await AssertNextBackLeavesAsync();
    }

    // The router undoes a jump by the numbers it gave the entries, which the ones of the surfaces have none of their own in.
    [TestMethod]
    public async Task ARefusedJumpOverTheEntriesOfASurface_EndsUpOnThePageItWasRefusedFor()
    {
        await OpenPageAsync();
        if (await Page.EvaluateAsync<bool>("() => !window.navigation")) Assert.Inconclusive("Needs the Navigation API.");

        await ShowAsync("#btn-modal", "#modal-content");
        await Page.Locator("#modal-link-locked").ClickAsync();
        await Expect(Page.Locator("#lock-page")).ToBeVisibleAsync();
        // The lock is in place once the page has rendered.
        await WaitForStatusAsync("Ready");

        for (var i = 1; i <= 2; i++)
        {
            await Page.EvaluateAsync("() => history.go(-3)");
            await Expect(Page.Locator("#lock-asked")).ToHaveTextAsync(i.ToString(System.Globalization.CultureInfo.InvariantCulture));
            await Page.WaitForTimeoutAsync(SettleTime);
            await Expect(Page.Locator("#lock-page")).ToBeVisibleAsync();
            Assert.AreEqual("/e2e/surface-back-lock", new Uri(Page.Url).AbsolutePath);
        }

        await Page.Locator("#lock-allow").ClickAsync();
        await Expect(Page.Locator("#lock-allowed")).ToHaveTextAsync("True");
        await Page.EvaluateAsync("() => history.go(-3)");

        await Expect(Page.Locator("#start-page")).ToBeVisibleAsync();
        await Page.WaitForTimeoutAsync(SettleTime);
        Assert.AreEqual("/e2e/surface-back-start", new Uri(Page.Url).AbsolutePath);
        await Expect(Page.Locator("#start-page")).ToBeVisibleAsync();
    }

    // As BitAppShell adds the id it keeps the scroll position under, once the page has rendered.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task WhatIsAddedToTheStateBehindASurface_IsKeptWhenBackClosesIt(bool urlReplaced)
    {
        await OpenPageAsync();
        // Without the Navigation API nothing tells of a state replaced on its own.
        if (urlReplaced is false && await Page.EvaluateAsync<bool>("() => !window.navigation")) Assert.Inconclusive("Needs the Navigation API.");

        await ShowAsync("#btn-panel", "#back-panel .bit-pnl-cnt.bit-pnl-opn");
        if (urlReplaced)
        {
            await Page.Locator("#panel-filter").ClickAsync();
            await Expect(Page.Locator("#back-query")).ToHaveTextAsync("?filter=1");
            await WaitForDepthAsync(1);
        }
        await Page.EvaluateAsync("() => history.replaceState({ ...history.state, added: 'late' }, '')");
        await Page.WaitForTimeoutAsync(SettleTime);

        await GoBackAsync();

        await Expect(Page.Locator("#back-panel .bit-pnl-cnt.bit-pnl-opn")).ToHaveCountAsync(0);
        await WaitForDepthAsync(0);
        Assert.AreEqual(urlReplaced ? "?filter=1" : "", new Uri(Page.Url).Query);
        Assert.AreEqual("late", await Page.EvaluateAsync<string>("() => history.state.added"));
    }

    // The enhanced navigation of an app without an interactive router fetches the page on a popstate it hears of.
    [TestMethod]
    public async Task WithoutAnInteractiveRouter_ClosingFetchesNothing()
    {
        await OpenAsync("/e2e/static/surface-back");
        await Page.Locator("#static-next").ClickAsync();
        await Expect(Page.Locator("#static-section")).ToHaveTextAsync("next");
        await Expect(Page.Locator("#status")).ToHaveTextAsync("Ready");
        var stamp = await Page.Locator("#static-stamp").TextContentAsync();

        foreach (var back in new[] { false, true })
        {
            await ShowAsync("#btn-island", "#island-content");
            if (back) await GoBackAsync();
            else await Page.Locator("#island-close").ClickAsync();
            await Expect(Page.Locator("#island-content")).ToBeHiddenAsync();
            await WaitForDepthAsync(0);
            await Page.WaitForTimeoutAsync(SettleTime);
            Assert.AreEqual(stamp, await Page.Locator("#static-stamp").TextContentAsync());
        }

        await GoBackAsync();
        await Expect(Page.Locator("#static-section")).ToHaveTextAsync("-");
    }

    [TestMethod]
    public async Task ReloadedWhileOpen_TheEntryIsTakenOverByTheNextSurface()
    {
        await OpenPageAsync();
        await ShowAsync("#btn-modal", "#modal-content");
        await ReloadAsync();

        await ShowAsync("#btn-modal", "#modal-content");
        await GoBackAsync();

        await Expect(Page.Locator("#modal-content")).ToBeHiddenAsync();
        await AssertNextBackLeavesAsync();
    }
}
