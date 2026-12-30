using System.Globalization;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// Large filters (BL-57 §11) on <c>/e2e/filterbuilder-large</c>, against the targets of the spec: a builder of 50 conditions in
/// 10 groups drawn; a change to one of its conditions, which touches nothing of the others in the page; a filter of 10
/// conditions in 3 groups run over 100,000 rows in memory, and written as the expression of an <c>IQueryable</c>; and a grid of
/// those rows filtered by it.
/// </summary>
/// <remarks>
/// What is drawn is timed in the page: from the click, heard in the capture phase before Blazor hears it, to the DOM that shows
/// the result, so the round trip to the server is counted and the frames that paint it are not; the fastest of a few is the one
/// taken, since whatever else the machine does only adds to it. The filter is timed where it runs, by the page's own code: the
/// median of a few runs. The targets are of a quiet machine, on Blazor Server: 50 ms to draw the builder and to filter the rows,
/// and 1 ms to write the expression. What draws is let go to twice its target here, and WebAssembly, whose code is interpreted,
/// to bounds of its own. The class is not run beside others (<c>[DoNotParallelize]</c>): a page booting in the next
/// context over takes the same cores, and its time would be counted with the filter builder's.
/// </remarks>
[TestClass]
[E2ERetry]
[DoNotParallelize]
public class BitFilterBuilderLargeE2ETests : E2ETestBase
{
    private const string Route = "/e2e/filterbuilder-large";

    // Times what a click on the element starts until the condition holds in the page, in milliseconds: the click is heard in
    // the capture phase, and the condition is read on every change of the DOM under the root.
    private async Task<double> TimeAsync(string clickSelector, string rootSelector, string condition)
    {
        await Page.EvaluateAsync(@"([click, root, condition]) => {
            const host = document.querySelector(root);
            const done = new Function('root', 'return (' + condition + ')(root);');
            window.__flbStart = 0;
            window.__flbDone = 0;
            document.querySelector(click).addEventListener('click', () => { window.__flbStart = performance.now(); }, { capture: true, once: true });
            new MutationObserver((_, observer) => {
                if (window.__flbStart && done(host)) {
                    window.__flbDone = performance.now();
                    observer.disconnect();
                }
            }).observe(host, { childList: true, subtree: true, attributes: true, characterData: true });
        }", new object[] { clickSelector, rootSelector, condition });

        await Page.Locator(clickSelector).ClickAsync();
        await Page.WaitForFunctionAsync("() => window.__flbDone > 0", null, new() { Timeout = 30_000 });

        return await Page.EvaluateAsync<double>("() => window.__flbDone - window.__flbStart");
    }

    private void Check(string what, double time, double server, double wasm)
    {
        var bound = IsWasm ? wasm : server;
        Console.WriteLine(FormattableString.Invariant($"{what}: {time:0.###} ms ({RenderMode}, {BrowserName})."));
        Assert.IsTrue(time < bound, FormattableString.Invariant($"{what} took {time:0.###} ms ({RenderMode}; it may take {bound} ms)."));
    }

    [TestMethod]
    public async Task FiftyConditionsInTenGroups_AreDrawnInTime()
    {
        await OpenAsync(Route);

        var times = new List<double>();
        for (var k = 0; k < 7; k++)
        {
            times.Add(await TimeAsync("#flb-fifty-show", "#flb-fifty-host", "root => root.querySelectorAll('.bit-flb-cnd').length === 50"));
            await Expect(Page.Locator("#flb-fifty .bit-flb-grp")).ToHaveCountAsync(10);
            await NextFramesAsync();
            await Page.Locator("#flb-fifty-show").ClickAsync();
            await Expect(Page.Locator("#flb-fifty")).ToHaveCountAsync(0);
        }

        Check("Drawing 50 conditions in 10 groups", times.Min(), server: 100, wasm: 500);
    }

    [TestMethod]
    public async Task AChange_TouchesItsOwnConditionAlone()
    {
        await OpenAsync(Route);
        await Page.Locator("#flb-fifty-show").ClickAsync();
        await Expect(Page.Locator("#flb-fifty .bit-flb-cnd")).ToHaveCountAsync(50);
        await NextFramesAsync();

        // What of the builder changes in the page, by the condition it is in, and the parts that are in none.
        await Page.EvaluateAsync(@"() => {
            const root = document.querySelector('#flb-fifty');
            const conditions = [...root.querySelectorAll('.bit-flb-cnd')];
            window.__flbTouched = new Set();
            new MutationObserver(records => {
                for (const record of records) {
                    const element = record.target.nodeType === 1 ? record.target : record.target.parentElement;
                    const condition = element?.closest('.bit-flb-cnd');
                    window.__flbTouched.add(condition ? 'condition ' + conditions.indexOf(condition)
                        : element?.closest('.bit-flb-ghd') ? 'a header'
                        : element?.closest('.bit-flb-dsc') ? 'the sentence' : 'something else');
                }
            }).observe(root, { childList: true, subtree: true, attributes: true, characterData: true });
        }");

        var price = Page.Locator("#flb-fifty .bit-flb-cnd").Nth(11).GetByRole(AriaRole.Spinbutton, new() { Name = "Value" });
        await price.FillAsync("321");
        await Expect(Page.Locator("#flb-fifty .bit-flb-dsc")).ToContainTextAsync("Price is less than 321");
        await NextFramesAsync();

        CollectionAssert.AreEquivalent(new[] { "condition 11", "the sentence" }, await Page.EvaluateAsync<string[]>("() => [...window.__flbTouched]"));
    }

    [TestMethod]
    public async Task AHundredThousandRows_AreFilteredInTime_AndTheExpressionWritten()
    {
        await OpenAsync(Route);

        await Page.Locator("#flb-rows-filter").ClickAsync();
        await Expect(Page.Locator("#flb-rows-kept")).ToHaveTextAsync("21226", new() { Timeout = 60_000 });
        Check("Filtering 100,000 rows by 10 conditions", await MillisecondsAsync("#flb-rows-time"), server: 50, wasm: 2_000);

        await Page.Locator("#flb-rows-build").ClickAsync();
        await Expect(Page.Locator("#flb-rows-build-time")).Not.ToBeEmptyAsync(new() { Timeout = 60_000 });
        Check("Writing the expression of 10 conditions", await MillisecondsAsync("#flb-rows-build-time"), server: 1, wasm: 5);
    }

    private async Task<double> MillisecondsAsync(string selector) =>
        double.Parse((await Page.Locator(selector).TextContentAsync())!, CultureInfo.InvariantCulture);

    [TestMethod]
    public async Task AGridOfAHundredThousandRows_IsFilteredAndBack()
    {
        await OpenAsync(Route);
        var first = Page.Locator("#flb-grid").GetByRole(AriaRole.Cell, new() { Name = "Floor lamp 1", Exact = true });
        await Expect(first).ToBeVisibleAsync();

        const string shown = "[...root.querySelectorAll('[role=cell], td')].some(c => c.textContent.trim() === 'Floor lamp 1')";
        var filtered = await TimeAsync("#flb-grid-filter", "#flb-grid", $"root => !{shown}");
        await Expect(first).ToHaveCountAsync(0);
        await Expect(Page.Locator("#flb-grid").GetByRole(AriaRole.Cell, new() { Name = "Wall lamp 2", Exact = true })).ToBeVisibleAsync();
        await Page.Locator("#flb-grid-filter").ClickAsync();
        await Expect(first).ToBeVisibleAsync();

        Check("A grid of 100,000 rows filtered by 10 conditions", filtered, server: 500, wasm: 4_000);
    }
}
