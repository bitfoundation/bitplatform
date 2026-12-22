using System;
using System.Threading.Tasks;

namespace Bit.BlazorUI.Tests.Performance;

/// <summary>
/// A page of the leaf and layout components a page has the most of (/perf/mixed): 84 rows of a BitStack holding a BitText,
/// a BitIcon, a BitButton, a BitLink and a BitBadge - 504 components - rendered, and rendered again with nothing changed.
/// What phase 1 of docs/plans/Performance (the base class, the generated parameter code) changes shows here first.
/// </summary>
[TestClass]
[TestCategory("Performance")]
[TestCategory("Browser")]
[RequiresBrowser] // opt-in: RUN_BROWSER_TESTS=1 dotnet test --filter FullyQualifiedName~BitMixedComponentsBrowserTests
public class BitMixedComponentsBrowserTests : PerformanceTestBase
{
    private const int Rows = 84;
    private const int Components = Rows * 6;

    // Generous on purpose (the README's Performance Thresholds).
    private const double Threshold = 5_000;

    [TestMethod]
    [TestCategory("InitialRender")]
    public async Task MixedComponents_InitialRender_504()
    {
        await OpenPerformancePageAsync($"/perf/mixed/{Rows}");

        BrowserTiming browser = null!;
        var frames = await CountFramesAsync(async () => browser = await MeasureInBrowserAsync(Page.Locator("#btn-render"), "Rendered"));
        var renderTime = await GetRenderTime();

        Console.WriteLine($"Render - {Components} components: {renderTime:F2} ms (browser {browser.Duration:F2} ms), {frames.Received} frames received ({frames.ReceivedBytes:N0} B)");
        RecordInteraction("render", Components, renderTime, browser);
        RecordFrames("render", frames, Components);

        Assert.AreEqual(Components, await GetComponentCount());
        AssertWithinThreshold(renderTime, Threshold, $"Render time for {Components} components");
    }

    [TestMethod]
    [TestCategory("ReRender")]
    public async Task MixedComponents_ReRenderNothingChanged_504()
    {
        await OpenPerformancePageAsync($"/perf/mixed/{Rows}");
        await Page.Locator("#btn-render").ClickAsync();
        await WaitForRenderComplete();

        BrowserTiming browser = null!;
        var frames = await CountFramesAsync(async () => browser = await MeasureInBrowserAsync(Page.Locator("#btn-rerender"), "Re-rendered"));
        var reRenderTime = await GetReRenderTime();

        Console.WriteLine($"Re-render - {Components} components: {reRenderTime:F2} ms (browser {browser.Duration:F2} ms), {frames.Received} frames received ({frames.ReceivedBytes:N0} B)");
        RecordInteraction("rerender", Components, reRenderTime, browser);
        RecordFrames("rerender", frames, Components);

        AssertWithinThreshold(reRenderTime, Threshold, $"Re-render time for {Components} components");
    }
}
