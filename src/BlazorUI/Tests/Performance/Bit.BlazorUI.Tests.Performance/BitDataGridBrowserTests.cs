using System;
using System.Threading.Tasks;

namespace Bit.BlazorUI.Tests.Performance;

/// <summary>
/// Performance tests of BitDataGrid over client-side rows (/perf/data-grid): 100,000 rows virtualized - rendered,
/// sorted, filtered and scrolled to the end - and 10,000 rows grouped, virtualized with their group rows.
/// What each interaction cost goes to the run's results file; the thresholds only catch what is catastrophic.
/// </summary>
[TestClass]
[TestCategory("Performance")]
[TestCategory("Browser")]
[RequiresBrowser] // opt-in: RUN_BROWSER_TESTS=1 dotnet test --filter FullyQualifiedName~BitDataGridBrowserTests
public class BitDataGridBrowserTests : PerformanceTestBase
{
    private const int LargeCount = 100_000;
    private const int GroupedCount = 10_000;

    // The page's rows fall into 20 categories in turn.
    private const int CategoryCount = 20;

    // Generous on purpose (the README's Performance Thresholds): ten times or more what a Debug run takes on the server
    // (CI's mode), and three times or more what it takes in WebAssembly, where sorting is slowest.
    private const double RenderThreshold = 15_000;
    private const double ChangeThreshold = 15_000;
    private const double ScrollThreshold = 10_000;

    // The rows the grid has in the DOM: a virtualized grid keeps a window of them, whatever the count.
    private const string RenderedRows = "#perf-grid .bit-dtg-body .bit-dtg-row[aria-rowindex]:not(.bit-dtg-group-row)";

    [TestMethod]
    [TestCategory("InitialRender")]
    public async Task BitDataGrid_InitialRender_100kRowsVirtualized()
    {
        await OpenPerformancePageAsync($"/perf/data-grid/{LargeCount}");

        var browser = await MeasureInBrowserAsync(Page.Locator("#btn-render"), "Rendered");
        var renderTime = await GetRenderTime();

        Console.WriteLine($"Render - {LargeCount} rows: {renderTime:F2} ms (browser {browser.Duration:F2} ms, {browser.DomNodes} elements)");
        RecordInteraction("render", LargeCount, renderTime, browser);

        var rendered = await Page.Locator(RenderedRows).CountAsync();
        Assert.IsTrue(rendered is > 0 and < 500, $"The virtualized grid has {rendered} of its {LargeCount} rows in the DOM.");
        AssertWithinThreshold(renderTime, RenderThreshold, $"Render time for {LargeCount} rows");
    }

    [TestMethod]
    [TestCategory("ReRender")]
    public async Task BitDataGrid_Sort_100kRows()
    {
        await RenderAsync(LargeCount);

        var browser = await MeasureInBrowserAsync(Page.Locator("#btn-sort"), "Sorted");
        var sortTime = await GetReRenderTime();

        Console.WriteLine($"Sort - {LargeCount} rows: {sortTime:F2} ms (browser {browser.Duration:F2} ms)");
        RecordInteraction("sort", LargeCount, sortTime, browser);

        // The prices are every multiple of 0.01 below 1,000 once each, so the dearest row comes first.
        var first = await Page.Locator(RenderedRows).First.TextContentAsync();
        StringAssert.Contains(first, "999.99", $"The first row after the descending sort by price is '{first}'.");
        AssertWithinThreshold(sortTime, ChangeThreshold, $"Sort time for {LargeCount} rows");
    }

    [TestMethod]
    [TestCategory("ReRender")]
    public async Task BitDataGrid_Filter_100kRows()
    {
        await RenderAsync(LargeCount);

        var browser = await MeasureInBrowserAsync(Page.Locator("#btn-filter"), "Filtered");
        var filterTime = await GetReRenderTime();

        Console.WriteLine($"Filter - {LargeCount} rows to {LargeCount / CategoryCount}: {filterTime:F2} ms (browser {browser.Duration:F2} ms)");
        RecordInteraction("filter", LargeCount, filterTime, browser);

        var first = await Page.Locator(RenderedRows).First.TextContentAsync();
        StringAssert.Contains(first, "Category 07", $"The first row after the filter is '{first}'.");
        AssertWithinThreshold(filterTime, ChangeThreshold, $"Filter time for {LargeCount} rows");
    }

    [TestMethod]
    [TestCategory("Scroll")]
    public async Task BitDataGrid_ScrollToEnd_100kRows()
    {
        await RenderAsync(LargeCount);

        // The page's own stopwatch ends with the render that asks the grid to scroll; the rows at the end come after it,
        // once the browser has reported the scroll, so only the browser's time is recorded.
        var browser = await MeasureInBrowserUntilAsync(Page.Locator("#btn-reveal-last"), "#perf-grid .perf-last-row");

        Console.WriteLine($"Scroll to the end - {LargeCount} rows: browser {browser.Duration:F2} ms");
        RecordBrowserTiming("scrollToEnd", LargeCount, browser);

        var rendered = await Page.Locator(RenderedRows).CountAsync();
        Assert.IsTrue(rendered < 500, $"The virtualized grid has {rendered} rows in the DOM after the scroll.");
        AssertWithinThreshold(browser.Duration, ScrollThreshold, $"Scroll to the end of {LargeCount} rows");
    }

    [TestMethod]
    [TestCategory("ReRender")]
    public async Task BitDataGrid_Group_10kRows()
    {
        await RenderAsync(GroupedCount);

        var browser = await MeasureInBrowserAsync(Page.Locator("#btn-group"), "Grouped");
        var groupTime = await GetReRenderTime();

        Console.WriteLine($"Group - {GroupedCount} rows in {CategoryCount} groups: {groupTime:F2} ms (browser {browser.Duration:F2} ms, {browser.DomNodes} elements)");
        RecordInteraction("group", GroupedCount, groupTime, browser);

        // A grouped view is virtualized like a flat one, its group rows among its rows: a window of them is in the DOM.
        var groupRows = await Page.Locator("#perf-grid .bit-dtg-group-row").CountAsync();
        Assert.IsTrue(groupRows is > 0 and < CategoryCount, $"{groupRows} of the {CategoryCount} group rows are in the DOM.");
        var rendered = await Page.Locator(RenderedRows).CountAsync();
        Assert.IsTrue(rendered is > 0 and < 500, $"The virtualized grouped view has {rendered} of its {GroupedCount} rows in the DOM.");
        AssertWithinThreshold(groupTime, ChangeThreshold, $"Group time for {GroupedCount} rows");
    }

    [TestMethod]
    [TestCategory("ReRender")]
    public async Task BitDataGrid_ParentReRenderSameRows_10kRows()
    {
        const int count = 10_000;
        await RenderAsync(count);

        BrowserTiming browser = null!;
        var frames = await CountFramesAsync(async () => browser = await MeasureInBrowserAsync(Page.Locator("#btn-parent-render"), "Re-rendered"));
        var time = await GetReRenderTime();

        Console.WriteLine($"Parent re-render - {count} rows: {time:F2} ms (browser {browser.Duration:F2} ms), {frames.ReceivedBytes:N0} B received");
        RecordInteraction("parentRender", count, time, browser);
        RecordFrames("parentRender", frames, count);
        AssertWithinThreshold(time, ChangeThreshold, $"Parent re-render time for {count} rows");
    }

    [TestMethod]
    [TestCategory("Interactions")]
    public async Task BitDataGrid_TypeInTheSearchBox_10kRows()
    {
        const int count = 10_000;
        await RenderAsync(count, interactive: true);
        var search = Page.Locator("#perf-grid .bit-dtg-search-input");
        await search.ClickAsync();

        // Ten characters at a typist's pace (60 ms apart, inside the grid's 300 ms debounce), then the search it debounces.
        await MeasureGestureAsync("searchType10", async () =>
        {
            await search.PressSequentiallyAsync("item 00012", new() { Delay = 60 });
            await Task.Delay(500);
        }, count);
    }

    [TestMethod]
    [TestCategory("Interactions")]
    public async Task BitDataGrid_ColumnResizeDrag_1kRows()
    {
        const int count = 1_000;
        await RenderAsync(count, interactive: true);
        var handle = await Page.Locator("#perf-grid .bit-dtg-resizer").Nth(1).BoundingBoxAsync();
        Assert.IsNotNull(handle);
        var x = handle.X + handle.Width / 2;
        var y = handle.Y + handle.Height / 2;

        // A drag of 150 px over about a second: 30 moves 33 ms apart.
        await MeasureGestureAsync("columnResizeDrag", async () =>
        {
            await Page.Mouse.MoveAsync(x, y);
            await Page.Mouse.DownAsync();
            for (var i = 1; i <= 30; i++)
            {
                await Page.Mouse.MoveAsync(x + i * 5, y);
                await Task.Delay(33);
            }

            await Page.Mouse.UpAsync();
        }, count);
    }

    [TestMethod]
    [TestCategory("Interactions")]
    public async Task BitDataGrid_SelectionClick_1kRows()
    {
        const int count = 1_000;
        await RenderAsync(count, interactive: true);
        var row = Page.Locator(RenderedRows).Nth(3);

        await MeasureGestureAsync("selectionClick", async () =>
        {
            await row.Locator("[role=gridcell]").Nth(2).ClickAsync();
            await Expect(row).ToHaveAttributeAsync("aria-selected", "true");
        }, count);
    }

    // Opens the page and renders its grid, untimed: the start of every test that times what comes after.
    private async Task RenderAsync(int count, bool interactive = false)
    {
        await OpenPerformancePageAsync($"/perf/data-grid/{count}{(interactive ? "?interactive=true" : "")}");
        await Page.Locator("#btn-render").ClickAsync();
        await WaitForRenderComplete();
    }
}
