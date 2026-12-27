namespace Bit.BlazorUI.Tests.E2E.Utilities;

/// <summary>
/// What the BitSwipeTrap E2E tests, the mouse's and the touch's, share.
/// </summary>
internal static class SwipeTrapE2EHelpers
{
    /// <summary>
    /// Gives the pointer and touch events of the page a clock of their own, 10ms from each to the next.
    /// </summary>
    /// <remarks>
    /// The velocity of a swipe comes from the timestamps of its events, and is zero for a release more than 100ms after the
    /// last move. Playwright sends each event on its own, so on a slow page the time between them is the machine's rather
    /// than the swipe's. A test that expects a velocity calls this after OpenAsync and before the swipe.
    /// </remarks>
    public static Task StampPointerEventsAsync(this IPage page)
    {
        return page.EvaluateAsync(@"() => {
            let at = 0;
            const stamp = e => {
                at = at === 0 ? e.timeStamp : at + 10;
                Object.defineProperty(e, 'timeStamp', { value: at });
            };
            for (const type of ['pointerdown', 'pointermove', 'pointerup', 'touchstart', 'touchmove', 'touchend']) {
                window.addEventListener(type, stamp, true);
            }
        }");
    }
}
