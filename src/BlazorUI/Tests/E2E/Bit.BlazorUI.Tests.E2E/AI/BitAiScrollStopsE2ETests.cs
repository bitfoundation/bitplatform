using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.AI;

/// <summary>
/// Drives BitAiScrollStops.ts, the watch that gives the scrolling boxes of the AI components (data-bit-ai-scroll) a tab
/// stop while they have something to scroll, in a real browser: a page with no such box is not watched at all, the watch
/// starts once the first box is drawn into a page that had none, a box whose content grows past it takes its stop, and a
/// box the server rendered takes it with no app running in the page.
/// </summary>
[TestClass]
[E2ERetry]
public class BitAiScrollStopsE2ETests : E2ETestBase
{
    // Counts what the AI package's mutation observers that watch for the boxes are handed: the ones of its script that
    // observe the document or a box. The script is told apart by the stack its observers are created on.
    private const string ObserverCounter = """
        (() => {
            const Native = window.MutationObserver;
            const counts = window.__bitAiScrollWatch = { observers: 0, records: 0 };
            const Counted = function (callback) {
                const ofTheAiPackage = (new Error().stack || '').includes('bit.blazorui.ai');
                let counted = false;
                const observer = new Native((records, o) => {
                    if (counted) counts.records += records.length;
                    return callback(records, o);
                });
                const observe = observer.observe.bind(observer);
                observer.observe = (target, options) => {
                    if (ofTheAiPackage && counted === false
                        && (target === document.documentElement || (target instanceof Element && target.matches('[data-bit-ai-scroll]')))) {
                        counted = true;
                        counts.observers++;
                    }
                    return observe(target, options);
                };
                return observer;
            };
            Counted.prototype = Native.prototype;
            window.MutationObserver = Counted;
        })();
        """;

    private async Task<(int Observers, int Records)> WatchAsync()
    {
        var counts = await Page.EvaluateAsync<int[]>("() => [window.__bitAiScrollWatch.observers, window.__bitAiScrollWatch.records]");
        return (counts[0], counts[1]);
    }

    [TestMethod]
    public async Task APageWithNoBox_IsNotWatched()
    {
        await Page.Context.AddInitScriptAsync(ObserverCounter);
        await OpenAsync("/e2e/basic-list");

        // The page changes, a good deal, and none of it reaches the script.
        await Page.EvaluateAsync("""
            async () => {
                const host = document.createElement('div');
                document.body.appendChild(host);
                for (let i = 0; i < 200; i++) host.appendChild(document.createElement('span')).textContent = 'x';
                for (const span of host.children) span.firstChild.data = 'y';
                await new Promise(r => setTimeout(r, 50));
                host.remove();
                await new Promise(r => setTimeout(r, 50));
            }
            """);

        Assert.AreEqual((0, 0), await WatchAsync(), "A page without a box was watched.");
    }

    [TestMethod]
    public async Task TheFirstBoxDrawnIntoAPageWithNone_StartsTheWatch()
    {
        await Page.Context.AddInitScriptAsync(ObserverCounter);
        await OpenAsync("/e2e/aierrorview");

        await Expect(Page.Locator("[data-bit-ai-scroll]")).ToHaveCountAsync(0);
        Assert.AreEqual(0, (await WatchAsync()).Observers, "The page was watched before it had a box.");

        // The detail is the first box of the page, reported by its view as it is drawn: it takes its stop.
        await Page.Locator("#erv-long").GetByRole(AriaRole.Button, new() { Name = "Show details" }).ClickAsync();
        var detail = Page.Locator("#erv-long-dtl");
        await Expect(detail).ToHaveAttributeAsync("tabindex", "0");
        Assert.IsTrue((await WatchAsync()).Observers > 0, "The watch did not start with the first box.");

        // Hidden and shown again, the detail is a box of its own, which the view reports no more: the watch finds it.
        await Page.Locator("#erv-long").GetByRole(AriaRole.Button, new() { Name = "Hide details" }).ClickAsync();
        await Expect(detail).ToHaveCountAsync(0);
        await Page.Locator("#erv-long").GetByRole(AriaRole.Button, new() { Name = "Show details" }).ClickAsync();
        await Expect(detail).ToHaveAttributeAsync("tabindex", "0");
    }

    [TestMethod]
    public async Task ABoxWhoseContentOutgrowsIt_TakesItsStop()
    {
        await OpenAsync("/e2e/aicodeblockview");

        var body = Page.Locator("#cbv-grow .bit-aicbv-bdy");
        await Expect(body).Not.ToHaveAttributeAsync("tabindex", new Regex(".*"));
        var width = await body.EvaluateAsync<double>("e => e.getBoundingClientRect().width");

        // The line grows longer than the box is wide, and the box stays as wide as it was: what changed is what it holds.
        await Page.Locator("#cbv-grow-append").ClickAsync();
        await Expect(body).ToHaveAttributeAsync("tabindex", "0");
        Assert.IsTrue(await body.EvaluateAsync<bool>("e => e.scrollWidth > e.clientWidth"), "The line does not overflow the box.");
        Assert.AreEqual(width, await body.EvaluateAsync<double>("e => e.getBoundingClientRect().width"), 0.5);
    }

    // The page as the server rendered it, with Blazor's script held back so no app ever runs in it: the script finds the
    // boxes that are there as the page loads.
    [TestMethod]
    public async Task ABoxTheServerRendered_TakesItsStopWithNoAppRunning()
    {
        AllowConsoleErrors = true;
        await Page.RouteAsync("**/_framework/blazor.web.js", route => route.AbortAsync());

        await Page.GotoAsync($"{BaseUrl}/e2e/aicodeblockview");

        await Expect(Page.Locator("#cbv-long .bit-aicbv-bdy")).ToHaveAttributeAsync("tabindex", "0");
        await Expect(Page.Locator("#cbv-plain .bit-aicbv-bdy")).Not.ToHaveAttributeAsync("tabindex", new Regex(".*"));
    }
}
