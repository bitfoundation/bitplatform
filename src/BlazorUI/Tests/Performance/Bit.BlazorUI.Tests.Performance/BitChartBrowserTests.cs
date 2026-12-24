using System;
using System.Threading.Tasks;

namespace Bit.BlazorUI.Tests.Performance;

/// <summary>
/// BitChart over a long series (/perf/chart): a line of 10,000 points with the tooltip, the X zoom and OnElementHover bound
/// - rendered, rendered again by its page with the same data, swept over by the pointer and zoomed with the wheel.
/// </summary>
[TestClass]
[TestCategory("Performance")]
[TestCategory("Browser")]
[RequiresBrowser] // opt-in: RUN_BROWSER_TESTS=1 dotnet test --filter FullyQualifiedName~BitChartBrowserTests
public class BitChartBrowserTests : PerformanceTestBase
{
    private const int Points = 10_000;

    // Generous on purpose (the README's Performance Thresholds).
    private const double Threshold = 30_000;

    [TestMethod]
    [TestCategory("InitialRender")]
    public async Task BitChart_InitialRender_10kPoints()
    {
        await OpenPerformancePageAsync($"/perf/chart/{Points}");

        // The render ends when the page reports it, with the chart drawn at its default size. The chart then draws itself
        // again at the size of its container: "settled" is the time until that is on the screen, and the frames count it.
        BrowserTiming browser = null!;
        double settled = 0;
        var frames = await CountFramesAsync(async () =>
        {
            browser = await MeasureInBrowserAsync(Page.Locator("#btn-render"), "Rendered", TimeSpan.FromSeconds(60));
            await WaitForDrawnAtItsSizeAsync();
            settled = await Page.EvaluateAsync<double>("""
                () => new Promise(resolve => requestAnimationFrame(() => setTimeout(
                    () => resolve(performance.now() - performance.getEntriesByName('bit-perf:start')[0].startTime), 0)))
                """);
        });
        var renderTime = await GetRenderTime();

        Console.WriteLine($"Render - {Points} points: {renderTime:F2} ms (browser {browser.Duration:F2} ms, settled {settled:F2} ms, {browser.DomNodes} elements), {frames.ReceivedBytes:N0} B received");
        RecordInteraction("render", Points, renderTime, browser);
        Record("render.settled", settled, "ms", Points);
        RecordFrames("render", frames, Points);
        AssertWithinThreshold(renderTime, Threshold, $"Render time for {Points} points");
    }

    [TestMethod]
    [TestCategory("ReRender")]
    public async Task BitChart_ParentReRender_10kPoints()
    {
        await RenderAsync();

        BrowserTiming browser = null!;
        var frames = await CountFramesAsync(async () => browser = await MeasureInBrowserAsync(Page.Locator("#btn-rerender"), "Re-rendered", TimeSpan.FromSeconds(60)));
        var reRenderTime = await GetReRenderTime();

        Console.WriteLine($"Parent re-render - {Points} points: {reRenderTime:F2} ms (browser {browser.Duration:F2} ms), {frames.ReceivedBytes:N0} B received");
        RecordInteraction("parentRender", Points, reRenderTime, browser);
        RecordFrames("parentRender", frames, Points);
    }

    [TestMethod]
    [TestCategory("Interactions")]
    public async Task BitChart_HoverSweep_10kPoints()
    {
        await RenderAsync();

        // Past 1,000 indexes the chart draws no hit bands across the plot (BitChartRenderer.BuildHitBands), so what the
        // pointer hovers is a point's marker: 60 of them along the line, from its start to its end. The tooltip follows,
        // and the page counts the hovers it is told of.
        var points = Page.Locator("#perf-chart g.bit-cht-el");
        var count = await points.CountAsync();
        Assert.IsGreaterThan(60, count, $"The chart drew {count} point markers.");

        await MeasureGestureAsync("hoverSweep60", async () =>
        {
            for (var i = 0; i < 60; i++) await points.Nth(i * (count / 60)).HoverAsync(new() { Force = true });
        }, 60, TimeSpan.FromSeconds(60));

        var hovers = int.Parse(await Page.Locator("#hover-count").TextContentAsync() ?? "0", System.Globalization.CultureInfo.InvariantCulture);
        Record("hoverSweep60.hoverCallbacks", hovers, "calls", 60);
        Console.WriteLine($"hoverSweep60.hoverCallbacks: {hovers}");
        Assert.IsGreaterThan(0, hovers, "The sweep hovered nothing the chart reports.");
    }

    [TestMethod]
    [TestCategory("Interactions")]
    public async Task BitChart_WheelZoom_10kPoints()
    {
        await RenderAsync();
        var box = await Page.Locator("#perf-chart svg.bit-cht-svg").BoundingBoxAsync();
        Assert.IsNotNull(box);
        await Page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2);

        await MeasureGestureAsync("wheelZoom10", async () =>
        {
            for (var i = 0; i < 10; i++) await Page.Mouse.WheelAsync(0, -100);
        }, 10, TimeSpan.FromSeconds(60));
    }

    // Opens the page and renders its chart, untimed: the start of every test that times what comes after. The chart's
    // second drawing, at the size of its container, is waited for as well: it would count towards what the test measures.
    private async Task RenderAsync()
    {
        await OpenPerformancePageAsync($"/perf/chart/{Points}");
        await Page.Locator("#btn-render").ClickAsync();
        await WaitForRenderComplete();
        await WaitForDrawnAtItsSizeAsync();
    }

    // A responsive chart is first drawn at a default size, and again once the script has reported its container's.
    private Task WaitForDrawnAtItsSizeAsync() => Page.WaitForFunctionAsync("""
        () => {
            const svg = document.querySelector('#perf-chart svg.bit-cht-svg');
            return svg !== null && svg.viewBox.baseVal.width === Math.round(svg.parentElement.getBoundingClientRect().width);
        }
        """, null, new() { Timeout = 60_000 });
}
