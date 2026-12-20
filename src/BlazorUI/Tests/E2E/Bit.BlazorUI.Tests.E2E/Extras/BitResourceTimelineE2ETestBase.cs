using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// What the BitResourceTimeline suites share: the layout every page gives its timelines (the engine's default resource
/// column, time axis and row height, at 60 pixels an hour), the points of a timeline a test presses on, a mouse drag, and
/// a wait for the geometry the engine paints on its next frame.
/// </summary>
public abstract class BitResourceTimelineE2ETestBase : E2ETestBase
{
    protected const double AxisWidth = 150;
    protected const double AxisHeight = 60;
    protected const double RowHeight = 40;
    protected const double PixelsPerHour = 60;

    protected static ILocator BarOf(ILocator timeline, string id) => timeline.Locator($"[data-bar-id='{id}']");

    /// <summary>
    /// A time as the engine's en-US formatter writes it ("Mar 10, 01:00 AM"), as a pattern: the space before the AM / PM
    /// may be the narrow no-break space ICU's data puts there.
    /// </summary>
    protected static string Clock(string text) => Regex.Escape(text).Replace(@"\ AM", "[  ]AM").Replace(@"\ PM", "[  ]PM");

    /// <summary>
    /// Waits for the timelines the locator finds to have drawn their data and taken their loading overlay away: the bars
    /// are painted a round trip before the overlay goes, and a press in between lands on the overlay.
    /// </summary>
    protected static async Task WaitForLoadedAsync(ILocator timelines)
    {
        await Expect(timelines.Locator(".bit-rtm-ldg")).ToHaveCountAsync(0);
        await Expect(timelines.And(timelines.Page.Locator("[aria-busy='true']"))).ToHaveCountAsync(0);
    }

    protected static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) => (await locator.BoundingBoxAsync())!;

    protected static async Task<(float X, float Y)> CenterAsync(ILocator locator)
    {
        var box = await BoxAsync(locator);
        return (box.X + box.Width / 2, box.Y + box.Height / 2);
    }

    /// <summary>
    /// The point of the content of a timeline at the given hour after the start of its range and the given offset into
    /// the given row, while its view is at the start of the range at 60 pixels an hour.
    /// </summary>
    protected static async Task<(float X, float Y)> ContentPointAsync(ILocator timeline, double hours, int row, double offsetInRow = RowHeight / 2)
    {
        var box = await BoxAsync(timeline);
        return ((float)(box.X + AxisWidth + hours * PixelsPerHour), (float)(box.Y + AxisHeight + row * RowHeight + offsetInRow));
    }

    /// <summary>
    /// Presses at the point, moves by the offset in steps and releases, the way a mouse user drags.
    /// </summary>
    protected async Task DragAsync((float X, float Y) from, float dx, float dy)
    {
        await Page.Mouse.MoveAsync(from.X, from.Y);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync(from.X + dx / 2, from.Y + dy / 2, new() { Steps = 5 });
        await Page.Mouse.MoveAsync(from.X + dx, from.Y + dy, new() { Steps = 5 });
        await Page.Mouse.UpAsync();
    }

    /// <summary>
    /// Waits for a measure of the page (a position or a size of a bar) to come within a pixel of the expected value: the
    /// engine paints what changed on its next frame, after the round trip that changed it.
    /// </summary>
    protected static async Task WaitForCloseToAsync(Func<Task<double>> measure, double expected, double tolerance = 1)
    {
        var watch = Stopwatch.StartNew();
        var last = double.NaN;
        while (watch.ElapsedMilliseconds < DefaultTimeout)
        {
            try
            {
                last = await measure();
                if (Math.Abs(last - expected) <= tolerance) return;
            }
            catch (NullReferenceException) { } // the element is not drawn (yet)

            await Task.Delay(50);
        }

        Assert.Fail($"Expected {expected} (within {tolerance}), but the page measured {last}.");
    }
}
