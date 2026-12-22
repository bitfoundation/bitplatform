using System;
using System.Threading.Tasks;

namespace Bit.BlazorUI.Tests.Performance;

/// <summary>
/// A long chat while one more answer streams in (/perf/ai): 60 finished messages of about 2 KB of Markdown each, then a
/// turn whose transport streams a 20 KB answer - a numbered list of 150 items and 300 lines of code - in chunks of 64
/// characters every 16 ms (docs/plans/Performance/06-ai.md, "Measurement"). Measures the time to the first token on the
/// screen, the time to the last, the circuit's frames per second of streaming on the server and the main thread's long
/// tasks per second of it in the browser.
/// </summary>
[TestClass]
[TestCategory("Performance")]
[TestCategory("Browser")]
[RequiresBrowser] // opt-in: RUN_BROWSER_TESTS=1 dotnet test --filter FullyQualifiedName~BitAiChatBrowserTests
public class BitAiChatBrowserTests : PerformanceTestBase
{
    private const int Messages = 60;

    [TestMethod]
    [TestCategory("Interactions")]
    public async Task BitAiChat_StreamA20KbAnswerAfter60Messages()
    {
        await OpenPerformancePageAsync($"/perf/ai/{Messages}");
        await Expect(Page.Locator("#perf-chat")).ToContainTextAsync($"That is all for message {Messages - 1}.");

        BrowserTiming firstToken = null!;
        var (frames, busy) = await MeasureGestureAsync("stream", async () =>
        {
            firstToken = await MeasureInBrowserUntilAsync(Page.Locator("#btn-ask"), "a[href='#perf-first-token']", TimeSpan.FromSeconds(30));
            await Page.Locator("a[href='#perf-last-token']").WaitForAsync(new() { Timeout = 120_000 });
            await Expect(Page.Locator("#status")).ToHaveTextAsync("Answered", new() { Timeout = 120_000 });
        }, Messages, TimeSpan.FromSeconds(150));

        var seconds = busy.Elapsed / 1000;
        Record("stream.msToFirstToken", firstToken.Duration, "ms", Messages);
        Record("stream.framesReceivedPerSecond", frames.Received / seconds, "frames/s", Messages);
        Record("stream.bytesReceivedPerSecond", frames.ReceivedBytes / seconds, "B/s", Messages);
        if (busy.LongTaskTime is { } longTaskTime) Record("stream.longTaskTimePerSecond", longTaskTime / seconds, "ms/s", Messages);

        Console.WriteLine($"stream: first token {firstToken.Duration:F1} ms, whole answer {busy.Elapsed:F0} ms, " +
                          $"{frames.Received / seconds:F1} frames/s ({frames.ReceivedBytes / seconds:N0} B/s) received, " +
                          $"long tasks {(busy.LongTaskTime is { } t ? $"{t / seconds:F1} ms/s" : "n/a")}");
    }
}
