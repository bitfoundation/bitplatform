using System.Globalization;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitDiffViewer with large texts (BL-55 §8) on <c>/e2e/diffviewer-large</c>, against the targets of the spec: a
/// 10,000-line C# file with 50 changes compared, highlighted and its first screen drawn within 300 ms of the click that
/// hands it over on Blazor Server (600 ms on WebAssembly), a Razor file of as many lines too, and its lines past the first
/// screen highlighted too, those drawn keeping their colors and their sideways scroll while a change is taken or the
/// language changes; a step to the next change within 100 ms; and a comparison of 100,000 lines scrolled from end to end with no task of the page over
/// 50 ms.
/// </summary>
/// <remarks>
/// The times are taken in the page: from the click, heard in the capture phase before Blazor hears it, to the DOM that
/// shows the result, so the round trips to the server are counted, as a user waits for them too. Long tasks are read
/// through the Long Tasks API, which only Chromium has. The class is not run beside others (<c>[DoNotParallelize]</c>):
/// a page booting in the next context over takes the same cores, and its time would be counted with the viewer's.
/// </remarks>
[TestClass]
[E2ERetry]
[DoNotParallelize]
public class BitDiffViewerLargeE2ETests : E2ETestBase
{
    private const string Route = "/e2e/diffviewer-large";

    private ILocator GridRow(string id, int rowIndex) =>
        Page.Locator($"#{id} .bit-dfv-row[aria-rowindex='{rowIndex.ToString(CultureInfo.InvariantCulture)}']");

    private async Task LoadAsync(string id, string rowCount)
    {
        await Page.Locator($"#{id}-load").ClickAsync();
        await Expect(Page.Locator($"#{id} [role=grid]")).ToHaveAttributeAsync("aria-rowcount", rowCount);
    }

    [TestMethod]
    [DataRow("dfv-big")]
    [DataRow("dfv-razor", DisplayName = "TenThousandLinesWithFiftyChanges_AreComparedAndTheirFirstScreenDrawn_InTime (Razor)")]
    public async Task TenThousandLinesWithFiftyChanges_AreComparedAndTheirFirstScreenDrawn_InTime(string id)
    {
        await OpenAsync(Route);

        // Done once the grid counts every row and the first row's comment is colored: compared, highlighted and drawn.
        await Page.EvaluateAsync(@"id => {
            const root = document.getElementById(id);
            window.__dfvStart = 0;
            window.__dfvDrawn = 0;
            document.getElementById(id + '-load').addEventListener('click', () => { window.__dfvStart = performance.now(); }, true);
            const drawn = () => {
                const grid = root.querySelector('[role=grid]');
                return !!grid && grid.getAttribute('aria-rowcount') === '10000' &&
                       !!root.querySelector('.bit-dfv-row[aria-rowindex=""1""] .bit-dfv-old .bit-dfv-cmt');
            };
            new MutationObserver((_, observer) => {
                if (window.__dfvStart && drawn()) {
                    window.__dfvDrawn = performance.now();
                    observer.disconnect();
                }
            }).observe(root, { childList: true, subtree: true, attributes: true, characterData: true });
        }", id);

        await Page.Locator($"#{id}-load").ClickAsync();
        await Page.WaitForFunctionAsync("() => window.__dfvDrawn > 0");

        var time = await Page.EvaluateAsync<double>("() => window.__dfvDrawn - window.__dfvStart");
        var target = IsWasm ? 600 : 300;
        Console.WriteLine(FormattableString.Invariant($"10,000 lines of {id} compared and drawn in {time:0} ms ({RenderMode})."));
        Assert.IsTrue(time < target, $"Comparing 10,000 lines and drawing them took {time:0} ms ({RenderMode}; the target is {target} ms).");

        await Expect(Page.Locator($"#{id} .bit-dfv-scn")).ToHaveTextAsync("50 changes");
        await Expect(Page.Locator($"#{id} .bit-dfv-ntc")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task TheLinesPastTheFirstScreen_AreHighlightedToo()
    {
        await OpenAsync(Route);
        await LoadAsync("dfv-big", "10000");

        // On WebAssembly they are highlighted after the first screen is drawn, a slice at a time, and the rows drawn plain
        // meanwhile are drawn again.
        await Page.Locator("#dfv-big [role=grid]").EvaluateAsync("grid => { grid.scrollTop = grid.scrollHeight; }");

        await Expect(GridRow("dfv-big", 10000).Locator(".bit-dfv-old .bit-dfv-cmt")).ToHaveTextAsync("// step 4", new() { Timeout = DefaultTimeout });
        await Expect(GridRow("dfv-big", 10000).Locator(".bit-dfv-new .bit-dfv-cmt")).ToHaveTextAsync("// step 4", new() { Timeout = DefaultTimeout });
    }

    [TestMethod]
    public async Task AChangeTakenRightAfterAnother_IsTaken_WhileTheirLinesAreStillHighlighted()
    {
        await OpenAsync(Route);
        await LoadAsync("dfv-bigact", "10000");
        var count = Page.Locator("#dfv-bigact .bit-dfv-scn");
        await Expect(count).ToHaveTextAsync("50 changes");

        await GridRow("dfv-bigact", 1).FocusAsync();
        await Page.Keyboard.PressAsync("F7");
        await Expect(GridRow("dfv-bigact", 100)).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Tab");
        await Page.Keyboard.PressAsync("Enter");
        await Expect(count).ToHaveTextAsync("49 changes");

        // On WebAssembly the new comparison's lines past the first screen are highlighted after it is drawn, and a step
        // pauses that: the next change is taken meanwhile all the same.
        await Page.Keyboard.PressAsync("F7");
        await Expect(GridRow("dfv-bigact", 300)).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Tab");
        await Page.Keyboard.PressAsync("Enter");
        await Expect(count).ToHaveTextAsync("48 changes");
    }

    [TestMethod]
    [DataRow("take")]
    [DataRow("language")]
    public async Task TheLinesDrawn_KeepTheirColorsAndTheirSidewaysScroll_WhileTheyAreHighlightedAgain(string what)
    {
        await OpenAsync(Route);
        await LoadAsync("dfv-tabs", "10000");

        // At the end, scrolled sideways. The last line is highlighted last: once it has its colors, its side is done.
        var last = GridRow("dfv-tabs", 10000);
        await Page.Locator("#dfv-tabs [role=grid]").EvaluateAsync("grid => { grid.scrollTop = grid.scrollHeight; }");
        await Expect(last.Locator(".bit-dfv-old .bit-dfv-cmt")).ToBeAttachedAsync(new() { Timeout = DefaultTimeout });
        await Expect(last.Locator(".bit-dfv-new .bit-dfv-cmt")).ToBeAttachedAsync(new() { Timeout = DefaultTimeout });
        var bar = Page.Locator("#dfv-tabs .bit-dfv-hso");
        await bar.EvaluateAsync("bar => { bar.scrollLeft = 100; }");

        // Every change of the page from the press on is looked at: no moment may show the row plain or the bar moved.
        await Page.EvaluateAsync(@"() => {
            const root = document.getElementById('dfv-tabs');
            const bar = root.querySelector('.bit-dfv-hso');
            window.__dfvLost = [];
            new MutationObserver(() => {
                const row = root.querySelector('.bit-dfv-row[aria-rowindex=""9999""]');
                if (row && row.querySelectorAll('.bit-dfv-cmt').length !== 2) window.__dfvLost.push('colors');
                if (bar.scrollLeft !== 100) window.__dfvLost.push('scroll ' + bar.scrollLeft);
            }).observe(root, { childList: true, subtree: true, attributes: true, characterData: true });
        }");

        if (what == "take")
        {
            await last.Locator(".bit-dfv-atk").ClickAsync();
            await Expect(Page.Locator("#dfv-tabs .bit-dfv-scn")).ToHaveTextAsync("49 changes");
            // The line taken has no older colors to keep, and as the last one it gets its own only once all the lines are
            // highlighted again, which goes on after that on WebAssembly. The other side's text is the same, and done.
            await Expect(last.Locator(".bit-dfv-old .bit-dfv-cmt")).ToBeAttachedAsync(new() { Timeout = DefaultTimeout });
        }
        else
        {
            // "var" is a type of C# and a keyword of JavaScript.
            await Page.Locator("#dfv-tabs-lang").ClickAsync();
            await Expect(last.Locator(".bit-dfv-old .bit-dfv-kwd")).ToHaveTextAsync("var", new() { Timeout = DefaultTimeout });
            await Expect(last.Locator(".bit-dfv-new .bit-dfv-kwd")).ToHaveTextAsync("var", new() { Timeout = DefaultTimeout });
        }

        var lost = await Page.EvaluateAsync<string[]>("() => window.__dfvLost");
        Assert.IsEmpty(lost, string.Join(", ", lost.Distinct()));
        Assert.AreEqual(100, await bar.EvaluateAsync<int>("bar => Math.round(bar.scrollLeft)"));
    }

    [TestMethod]
    public async Task TextSelectedOnALineStillPlain_StaysSelected_OnceTheLineIsColored()
    {
        await OpenAsync(Route);
        await LoadAsync("dfv-big", "10000");

        // The word is selected as soon as its row is drawn, which is before its colors are found on WebAssembly.
        var plain = await Page.Locator("#dfv-big [role=grid]").EvaluateAsync<bool>(@"grid => new Promise((resolve, reject) => {
            const select = () => {
                const code = grid.querySelector('.bit-dfv-row[aria-rowindex=""9990""] .bit-dfv-old .bit-dfv-cod');
                if (!code) return false;
                const texts = document.createTreeWalker(code, NodeFilter.SHOW_TEXT);
                for (let text = texts.nextNode(); text; text = texts.nextNode()) {
                    const at = text.nodeValue.indexOf('value9990');
                    if (at < 0) continue;
                    getSelection().setBaseAndExtent(text, at + 9, text, at);
                    resolve(!code.querySelector('.bit-dfv-cmt'));
                    return true;
                }
                return false;
            };
            setTimeout(() => reject(new Error('Row 9990 was not drawn.')), 10000);
            new MutationObserver((_, observer) => { if (select()) observer.disconnect(); }).observe(grid, { childList: true, subtree: true });
            grid.scrollTop = 9985 * 20;
        })");
        Console.WriteLine($"Selected on a line {(plain ? "still plain" : "in color")} ({RenderMode}).");

        await Expect(GridRow("dfv-big", 9990).Locator(".bit-dfv-old .bit-dfv-cmt")).ToBeAttachedAsync(new() { Timeout = DefaultTimeout });
        Assert.AreEqual("value9990", await Page.EvaluateAsync<string>("() => getSelection().toString()"));
        // As it was made, from its end back to its start.
        Assert.AreEqual(0, await Page.EvaluateAsync<int>("() => getSelection().focusOffset - getSelection().focusNode.nodeValue.indexOf('value9990')"));
    }

    [TestMethod]
    public async Task ANarrowerTextAfterOneScrolledSideways_IsDrawnInView()
    {
        await OpenAsync(Route);
        await LoadAsync("dfv-tabs", "10000");
        var bar = Page.Locator("#dfv-tabs .bit-dfv-hsn");
        await bar.EvaluateAsync("bar => { bar.scrollLeft = bar.scrollWidth; }");
        var wide = await bar.EvaluateAsync<int>("bar => bar.scrollWidth");

        // At the first moment the narrower text is drawn, its bar is already no wider than it ends up.
        await Page.EvaluateAsync(@"() => {
            const root = document.getElementById('dfv-tabs');
            window.__dfvWidths = [];
            new MutationObserver(() => {
                const code = root.querySelector('.bit-dfv-row[aria-rowindex=""1""] .bit-dfv-new .bit-dfv-cod');
                if (code && code.textContent.startsWith('n')) window.__dfvWidths.push(root.querySelector('.bit-dfv-hsn .bit-dfv-hsw').style.width);
            }).observe(root, { childList: true, subtree: true, attributes: true, characterData: true });
        }");
        await Page.Locator("#dfv-tabs-narrow").ClickAsync();
        await Expect(GridRow("dfv-tabs", 1).Locator(".bit-dfv-new .bit-dfv-cod")).ToHaveTextAsync("n0 = 0;");
        await Page.WaitForTimeoutAsync(500);

        var widths = await Page.EvaluateAsync<string[]>("() => window.__dfvWidths");
        Assert.IsNotEmpty(widths);
        Assert.AreEqual(1, widths.Distinct().Count(), string.Join(", ", widths.Distinct()));
        Assert.IsLessThan(wide, await bar.EvaluateAsync<int>("bar => bar.scrollWidth"));
    }

    [TestMethod]
    public async Task SteppingOnAndOn_TheLinesAreHighlightedMeanwhile()
    {
        await OpenAsync(Route);
        await LoadAsync("dfv-big", "10000");
        await GridRow("dfv-big", 1).FocusAsync();

        // A step every 100 ms or so, each of which has the highlighting wait on WebAssembly, though not for good. The steps
        // end before the last of the 50 changes: past it is the first one, among the lines colored from the start.
        var colored = false;
        for (var k = 0; k < 48 && colored is false; k++)
        {
            await Page.Keyboard.PressAsync("F7");
            await Page.WaitForTimeoutAsync(100);
            colored = k >= 10 && await Page.EvaluateAsync<bool>("() => !!document.activeElement.querySelector('.bit-dfv-cmt')");
        }

        Assert.IsTrue(colored, "Forty-eight steps on, the lines stepped to were still drawn plain.");
    }

    [TestMethod]
    public async Task AStepToTheNextChange_TakesUnder100Ms()
    {
        await OpenAsync(Route);
        await LoadAsync("dfv-big", "10000");

        await GridRow("dfv-big", 1).FocusAsync();

        // From the key, heard in the capture phase, to the focus arriving on a row of the grid.
        await Page.EvaluateAsync(@"() => {
            window.__dfvSteps = [];
            document.addEventListener('keydown', e => { if (e.key === 'F7') window.__dfvKey = performance.now(); }, true);
            document.addEventListener('focusin', e => {
                if (window.__dfvKey && e.target.closest && e.target.closest('#dfv-big .bit-dfv-row')) {
                    window.__dfvSteps.push(performance.now() - window.__dfvKey);
                    window.__dfvKey = 0;
                }
            }, true);
        }");

        // The changes' first rows: 100, 300, 500, ...
        for (var k = 0; k < 7; k++)
        {
            await Page.Keyboard.PressAsync("F7");
            await Expect(GridRow("dfv-big", 100 + 200 * k)).ToBeFocusedAsync();
        }

        var steps = await Page.EvaluateAsync<double[]>("() => window.__dfvSteps");
        Assert.HasCount(7, steps);
        var sorted = steps.OrderBy(s => s).ToArray();
        var median = sorted[sorted.Length / 2];
        Console.WriteLine($"Steps to the next change: {string.Join(", ", sorted.Select(s => s.ToString("0", CultureInfo.InvariantCulture)))} ms ({RenderMode}).");
        Assert.IsTrue(median < 100, $"A step to the next change took {median:0} ms (median of {string.Join(", ", sorted.Select(s => s.ToString("0", CultureInfo.InvariantCulture)))}).");
    }

    [TestMethod]
    public async Task ScrollingAHundredThousandLineComparison_RunsNoTaskOver50Ms()
    {
        if (IsChromium is false)
        {
            Assert.Inconclusive($"Long tasks are read through the Long Tasks API, which {BrowserName} does not have.");
        }

        await OpenAsync(Route);
        await LoadAsync("dfv-huge", "100000");

        var grid = Page.Locator("#dfv-huge [role=grid]");

        // Forty jumps from the top to the end, each waiting for the rows it lands on to be drawn, every task of the page
        // meanwhile recorded - up to the drawing of the last one, whose entries the observer may not have delivered yet. A
        // jump whose rows are not drawn within two seconds fails the test rather than going on to the next.
        var longest = await grid.EvaluateAsync<double>(@"async grid => {
            const tasks = [];
            const record = entries => { for (const entry of entries) tasks.push(entry.duration); };
            const observer = new PerformanceObserver(list => record(list.getEntries()));
            observer.observe({ type: 'longtask' });
            const frame = () => new Promise(r => requestAnimationFrame(() => r()));
            try {
                for (let i = 1; i <= 40; i++) {
                    grid.scrollTop = (grid.scrollHeight - grid.clientHeight) * i / 40;
                    const row = Math.floor(grid.scrollTop / 20) + 1;
                    const start = performance.now();
                    let near = false;
                    while (!near) {
                        if (performance.now() - start >= 2000) throw new Error(`The rows near row ${row} were not drawn within 2 s (jump ${i} of 40).`);
                        await frame();
                        near = [...grid.querySelectorAll('.bit-dfv-row')].some(r => Math.abs(parseInt(r.getAttribute('aria-rowindex'), 10) - row) < 5);
                    }
                }
                await frame();
                await frame();
                record(observer.takeRecords());
            } finally {
                observer.disconnect();
            }
            return tasks.length ? Math.max(...tasks) : 0;
        }");

        Console.WriteLine(FormattableString.Invariant($"The longest task while scrolling 100,000 lines: {longest:0} ms ({RenderMode})."));
        Assert.IsTrue(longest < 50, $"A task ran {longest:0} ms while the comparison was scrolled.");
        await Expect(GridRow("dfv-huge", 100000)).ToBeAttachedAsync();
    }
}
