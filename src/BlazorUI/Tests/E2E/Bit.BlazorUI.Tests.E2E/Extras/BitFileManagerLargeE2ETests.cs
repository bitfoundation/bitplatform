using System.Globalization;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitFileManager with large folders (BL-56 §10) on <c>/e2e/filemanager-large</c>, against the targets of the spec: a folder of
/// 10,000 files from the in-memory provider listed, with its first screen drawn, within 300 ms of the click that goes to it on
/// Blazor Server (600 ms on WebAssembly); those 10,000 files sorted by name within 100 ms on Blazor Server; a folder of 100,000
/// files scrolled from end to end with no task of the page over 50 ms; and 1,000 selected files deleted with the progress
/// shown and no task of the page over 50 ms meanwhile.
/// </summary>
/// <remarks>
/// WebAssembly, whose code is interpreted, is let go to bounds of its own where the spec has no target for it (the sort) and
/// in Firefox, which runs it several times slower than the other engines do.
/// The times are taken in the page: from the click, heard in the capture phase before Blazor hears it, to the DOM that shows
/// the result, so the round trips to the server are counted, as a user waits for them too. The frames that paint it are not:
/// the targets are of what the file manager does, and how long a frame lasts is the browser's (two of them are some 60 ms in
/// a headless Edge, more than a sort takes). Long tasks are read through the Long Tasks API, which only Chromium has. The
/// class is not run beside others (<c>[DoNotParallelize]</c>): a page booting in the next context over takes the same
/// cores, and its time would be counted with the file manager's.
/// </remarks>
[TestClass]
[E2ERetry]
[DoNotParallelize]
public class BitFileManagerLargeE2ETests : E2ETestBase
{
    private const string Route = "/e2e/filemanager-large";

    // Times what a click on the element starts until the condition holds in the page, in milliseconds: the click is heard in
    // the capture phase, and the condition is read on every change of the file manager's DOM.
    private async Task<double> TimeAsync(string clickSelector, string rootSelector, string condition)
    {
        await Page.EvaluateAsync(@"([click, root, condition]) => {
            const host = document.querySelector(root);
            const done = new Function('root', 'return (' + condition + ')(root);');
            window.__flmStart = 0;
            window.__flmDone = 0;
            const target = document.querySelector(click);
            target.addEventListener('click', () => { window.__flmStart = performance.now(); }, { capture: true, once: true });
            new MutationObserver((_, observer) => {
                if (window.__flmStart && done(host)) {
                    window.__flmDone = performance.now();
                    observer.disconnect();
                }
            }).observe(host, { childList: true, subtree: true, attributes: true, characterData: true });
        }", new object[] { clickSelector, rootSelector, condition });

        await Page.Locator(clickSelector).ClickAsync();
        await Page.WaitForFunctionAsync("() => window.__flmDone > 0", null, new() { Timeout = 30_000 });

        return await Page.EvaluateAsync<double>("() => window.__flmDone - window.__flmStart");
    }

    [TestMethod]
    public async Task AFolderOfTenThousandFiles_IsListedWithItsFirstScreenDrawn_InTime()
    {
        await OpenAsync(Route);
        await Expect(Page.Locator("#flm-ten .bit-flm-row .bit-flm-nam").First).ToHaveTextAsync("Logs");

        // Done once the grid counts every file and the first of them is drawn.
        var time = await TimeAsync("#flm-ten-open", "#flm-ten", @"root => {
            const grid = root.querySelector('[role=grid]');
            const first = root.querySelector('.bit-flm-row[aria-rowindex=""2""] .bit-flm-nam');
            return !!grid && grid.getAttribute('aria-rowcount') === '10001' && !!first && first.textContent === 'log-00001.txt';
        }");

        var target = IsWasm ? (IsFirefox ? 1_500 : 600) : 300;
        Console.WriteLine(FormattableString.Invariant($"10,000 files listed and their first screen drawn in {time:0} ms ({RenderMode})."));
        Assert.IsTrue(time < target, $"Listing 10,000 files and drawing them took {time:0} ms ({RenderMode}; the target is {target} ms).");

        await Expect(Page.Locator("#flm-ten .bit-flm-stt")).ToHaveTextAsync("10000 items");
        Assert.IsLessThan(150, await Page.Locator("#flm-ten .bit-flm-row").CountAsync(), "Only the rows in view are drawn.");
    }

    [TestMethod]
    public async Task TenThousandFiles_AreSortedByName_InTime()
    {
        await OpenAsync(Route);
        await Expect(Page.Locator("#flm-ten .bit-flm-row .bit-flm-nam").First).ToHaveTextAsync("Logs");
        await Page.Locator("#flm-ten-open").ClickAsync();
        await Expect(Page.Locator("#flm-ten [role=grid]")).ToHaveAttributeAsync("aria-rowcount", "10001");

        // The Name header turns the order around, and back, five times each way. The current item (the first file) stays
        // current where the sort takes it - the last row, then the first - and the list scrolls to it: done once it is drawn
        // there.
        var header = "#flm-ten .bit-flm-hdr .bit-flm-cnm .bit-flm-srt";
        var times = new List<double>();
        for (var k = 0; k < 10; k++)
        {
            var rowIndex = k % 2 == 0 ? "10001" : "2";
            times.Add(await TimeAsync(header, "#flm-ten", $@"root => [...root.querySelectorAll('.bit-flm-row')].some(r =>
                r.getAttribute('aria-rowindex') === '{rowIndex}' && r.querySelector('.bit-flm-nam')?.textContent === 'log-00001.txt')"));
            await Expect(Page.Locator($"#flm-ten .bit-flm-row[aria-rowindex='{rowIndex}'] .bit-flm-nam")).ToHaveTextAsync("log-00001.txt");
        }

        var sorted = times.OrderBy(t => t).ToArray();
        var median = sorted[sorted.Length / 2];
        var target = IsWasm ? (IsFirefox ? 3_000 : 1_000) : 100;
        Console.WriteLine($"Sorts of 10,000 files by name: {string.Join(", ", sorted.Select(t => t.ToString("0", CultureInfo.InvariantCulture)))} ms ({RenderMode}).");
        Assert.IsTrue(median < target, $"A sort of 10,000 files by name took {median:0} ms (median; {RenderMode}; the target is {target} ms).");
    }

    [TestMethod]
    public async Task ScrollingAFolderOfAHundredThousandFiles_RunsNoTaskOver50Ms()
    {
        if (IsChromium is false)
        {
            Assert.Inconclusive($"Long tasks are read through the Long Tasks API, which {BrowserName} does not have.");
        }

        await OpenAsync(Route);
        await Page.Locator("#flm-huge-show").ClickAsync();
        await Expect(Page.Locator("#flm-huge .bit-flm-row .bit-flm-nam").First).ToHaveTextAsync("Archive");
        await Page.Locator("#flm-huge-open").ClickAsync();
        await Expect(Page.Locator("#flm-huge [role=grid]")).ToHaveAttributeAsync("aria-rowcount", "100001", new() { Timeout = 30_000 });

        var grid = Page.Locator("#flm-huge [role=grid]");

        // Forty jumps from the top to the end, each waiting for the rows it lands on to be drawn, every task of the page
        // meanwhile recorded - up to the drawing of the last one, whose entries the observer may not have delivered yet. A jump
        // whose rows are not drawn within two seconds fails the test rather than going on to the next.
        var longest = await grid.EvaluateAsync<double>(@"async grid => {
            const tasks = [];
            const record = entries => { for (const entry of entries) tasks.push(entry.duration); };
            const observer = new PerformanceObserver(list => record(list.getEntries()));
            observer.observe({ type: 'longtask' });
            const frame = () => new Promise(r => requestAnimationFrame(() => r()));
            try {
                for (let i = 1; i <= 40; i++) {
                    grid.scrollTop = (grid.scrollHeight - grid.clientHeight) * i / 40;
                    const row = Math.floor(grid.scrollTop / 36) + 2;
                    const start = performance.now();
                    let near = false;
                    while (!near) {
                        if (performance.now() - start >= 2000) throw new Error(`The rows near row ${row} were not drawn within 2 s (jump ${i} of 40).`);
                        await frame();
                        near = [...grid.querySelectorAll('.bit-flm-row')].some(r => Math.abs(parseInt(r.getAttribute('aria-rowindex'), 10) - row) < 5);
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

        Console.WriteLine(FormattableString.Invariant($"The longest task while scrolling 100,000 files: {longest:0} ms ({RenderMode})."));
        Assert.IsTrue(longest < 50, $"A task ran {longest:0} ms while the folder was scrolled.");
        await Expect(Page.Locator("#flm-huge .bit-flm-row[aria-rowindex='100001']")).ToBeAttachedAsync();
    }

    [TestMethod]
    public async Task AThousandSelectedFilesAreDeleted_WithTheProgressShown_AndThePageResponsive()
    {
        await OpenAsync(Route);
        await Expect(Page.Locator("#flm-del .bit-flm-stt")).ToHaveTextAsync("1000 items");

        await Page.Locator("#flm-del .bit-flm-row[aria-rowindex='2']").ClickAsync();
        await Page.Keyboard.PressAsync("Control+A");
        await Expect(Page.Locator("#flm-del .bit-flm-stt")).ToHaveTextAsync("1000 items, 1000 selected (489 KB)");

        // Every task of the page recorded from the key on, and whether the progress bar was seen with how far it went.
        await Page.EvaluateAsync(@"() => {
            window.__flmTasks = [];
            window.__flmProgress = [];
            if (window.PerformanceObserver && PerformanceObserver.supportedEntryTypes.includes('longtask')) {
                window.__flmObserver = new PerformanceObserver(list => { for (const entry of list.getEntries()) window.__flmTasks.push(entry.duration); });
                window.__flmObserver.observe({ type: 'longtask' });
            }
            const root = document.querySelector('#flm-del');
            new MutationObserver(() => {
                const bar = root.querySelector('[role=progressbar]');
                if (bar) window.__flmProgress.push(parseInt(bar.getAttribute('aria-valuenow'), 10));
            }).observe(root, { childList: true, subtree: true, attributes: true });
        }");

        await Page.Keyboard.PressAsync("Delete");

        await Expect(Page.Locator("#flm-del-done")).ToHaveTextAsync("Delete 1000, 0 failed", new() { Timeout = 60_000 });
        await Expect(Page.Locator("#flm-del .bit-flm-emp")).ToBeVisibleAsync();

        var progress = await Page.EvaluateAsync<int[]>("() => window.__flmProgress");
        Assert.IsTrue(progress.Length > 0, "The progress bar was shown.");
        Assert.IsTrue(progress.Any(p => p is > 0 and < 1000), $"The progress bar moved on as the files went ({string.Join(", ", progress.Take(20))}).");

        if (IsChromium)
        {
            var longest = await Page.EvaluateAsync<double>("() => { window.__flmObserver.takeRecords().forEach(e => window.__flmTasks.push(e.duration)); window.__flmObserver.disconnect(); return window.__flmTasks.length ? Math.max(...window.__flmTasks) : 0; }");
            Console.WriteLine(FormattableString.Invariant($"The longest task while 1,000 files were deleted: {longest:0} ms ({RenderMode})."));
            Assert.IsTrue(longest < 50, $"A task ran {longest:0} ms while the files were deleted.");
        }
    }
}
