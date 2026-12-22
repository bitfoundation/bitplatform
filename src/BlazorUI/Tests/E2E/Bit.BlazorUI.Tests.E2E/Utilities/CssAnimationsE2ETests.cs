namespace Bit.BlazorUI.Tests.E2E.Utilities;

/// <summary>
/// The looping animations moved by translate or transform rather than an inset, a size or a background position - which
/// the browser would lay out or paint again on every frame - on <c>/e2e/css-animations</c>: each one, paused at the
/// start and the end of its cycle, is where the keyframes it replaced put it - the progress sweep across the track and
/// down a vertical one, in either direction; the bars of the loader, scaled about their centers; the calendar's loading
/// sweep in either direction; the grid placeholder's shimmer band; the OTP input's loading sweep; and the progress
/// bar's moving stripes.
/// </summary>
/// <remarks>
/// A pseudo-element has no box to read, so where the animation is on one its offset is read off its computed translate
/// and width. One pixel of tolerance covers the rounding of the layout.
/// </remarks>
[TestClass]
[E2ERetry]
public class CssAnimationsE2ETests : E2ETestBase
{
    private const string Route = "/e2e/css-animations";

    // Pauses the animation of an element (or of its pseudo-element) at a fraction of its cycle, whatever its delay.
    private const string Pause = @"([selector, pseudo, fraction]) => {
        const host = document.querySelector(selector);
        const animation = host.getAnimations({ subtree: true })
            .find(a => a.effect.target === host && (a.effect.pseudoElement ?? null) === pseudo);
        animation.pause();
        const timing = animation.effect.getTiming();
        animation.currentTime = timing.delay + timing.duration * fraction;
    }";

    // The horizontal offset of a pseudo-element's translate, in pixels, and its width.
    private const string PseudoOffset = @"([selector, pseudo]) => {
        const style = getComputedStyle(document.querySelector(selector), pseudo);
        const width = parseFloat(style.width);
        const x = (style.translate === 'none' ? '0px' : style.translate).split(' ')[0];
        return [x.endsWith('%') ? parseFloat(x) / 100 * width : parseFloat(x), width];
    }";

    private const string Box = "e => { const r = e.getBoundingClientRect(); return [r.left, r.right, r.top, r.bottom, r.width, r.height]; }";

    private async Task PauseAsync(string selector, string? pseudo, double fraction)
        => await Page.EvaluateAsync(Pause, new object?[] { selector, pseudo, fraction });

    private async Task<double[]> BoxAsync(string selector) => await Page.Locator(selector).EvaluateAsync<double[]>(Box);

    [TestMethod]
    public async Task EveryLoop_AnimatesWhatTheCompositorMovesAlone()
    {
        await OpenAsync(Route);

        // Every property a keyframe of these loops sets, by animation: an inset, a size or a background position there
        // would be laid out or painted on every frame again.
        var properties = await Page.EvaluateAsync<string[]>(@"() => document.getAnimations()
            .filter(a => a.effect.target.closest('#progress, #loading, #calendar, #grid, #otp'))
            .flatMap(a => a.effect.getKeyframes().flatMap(k => Object.keys(k)
                .filter(p => ['offset', 'computedOffset', 'easing', 'composite'].includes(p) === false)
                .map(p => a.animationName + ': ' + p)))");

        Assert.IsTrue(properties.Length > 0, "The page runs no animation.");
        var allowed = new[] { "transform", "translate", "scale", "rotate", "opacity" };
        CollectionAssert.AreEqual(Array.Empty<string>(), properties.Where(p => allowed.Contains(p.Split(": ")[1]) is false).Distinct().ToArray(),
                                  string.Join(", ", properties.Distinct()));
    }

    [TestMethod]
    [DataRow("prb-ltr", false)]
    [DataRow("prb-rtl", true)]
    public async Task TheProgressSweep_RunsFromTwoThirdsOfTheTrackBeforeItsStartToItsEnd(string id, bool rtl)
    {
        await OpenAsync(Route);
        var track = await BoxAsync($"#{id} .bit-prb-bcn");
        var width = track[4];

        await PauseAsync($"#{id} .bit-prb-ind", null, 0);
        var start = await BoxAsync($"#{id} .bit-prb-ind");
        await PauseAsync($"#{id} .bit-prb-ind", null, 0.9999);
        var end = await BoxAsync($"#{id} .bit-prb-ind");

        if (rtl)
        {
            Assert.AreEqual(track[1] + 0.67 * width, start[1], 1, "starts two thirds of the track past its right edge");
            Assert.AreEqual(track[0], end[1], 1, "ends at its left edge");
        }
        else
        {
            Assert.AreEqual(track[0] - 0.67 * width, start[0], 1, "starts two thirds of the track before its left edge");
            Assert.AreEqual(track[1], end[0], 1, "ends at its right edge");
        }
    }

    [TestMethod]
    public async Task TheVerticalProgressSweep_RunsFromTwoThirdsOfTheTrackAboveItToItsBottom()
    {
        await OpenAsync(Route);
        var track = await BoxAsync("#prb-ver .bit-prb-bcn");
        var height = track[5];

        await PauseAsync("#prb-ver .bit-prb-ind", null, 0);
        var start = await BoxAsync("#prb-ver .bit-prb-ind");
        await PauseAsync("#prb-ver .bit-prb-ind", null, 0.9999);
        var end = await BoxAsync("#prb-ver .bit-prb-ind");

        Assert.AreEqual(track[2] - 0.67 * height, start[2], 1);
        Assert.AreEqual(track[3], end[2], 1);
    }

    [TestMethod]
    public async Task TheLoadingBars_ShrinkToHalfAboutTheirCenters()
    {
        await OpenAsync(Route);
        var unit = (await BoxAsync("#bars .bit-ldn-bar-ccn"))[5] / 80;

        foreach (var bar in new[] { "bit-ldn-bar-ch1", "bit-ldn-bar-ch2", "bit-ldn-bar-ch3" })
        {
            await PauseAsync($"#bars .{bar}", null, 0);
            var tall = await BoxAsync($"#bars .{bar}");
            await PauseAsync($"#bars .{bar}", null, 0.5);
            var short_ = await BoxAsync($"#bars .{bar}");

            Assert.AreEqual(64 * unit, tall[5], 1, bar);
            Assert.AreEqual(32 * unit, short_[5], 1, bar);
            Assert.AreEqual((tall[2] + tall[3]) / 2, (short_[2] + short_[3]) / 2, 1, $"{bar} keeps its center");
        }
    }

    [TestMethod]
    [DataRow("bfc-ltr", false)]
    [DataRow("bfc-rtl", true)]
    public async Task TheCalendarLoadingSweep_RunsFromItsOwnWidthBeforeTheStartToTheEnd(string id, bool rtl)
    {
        await OpenAsync(Route);
        var selector = $"#{id} .bit-bfc-loading";
        var width = (await BoxAsync(selector))[4];

        await PauseAsync(selector, "::after", 0);
        var start = await Page.EvaluateAsync<double[]>(PseudoOffset, new object?[] { selector, "::after" });
        await PauseAsync(selector, "::after", 0.9999);
        var end = await Page.EvaluateAsync<double[]>(PseudoOffset, new object?[] { selector, "::after" });

        Assert.AreEqual(0.4 * width, start[1], 1, "the sweep is 40% of the bar");
        Assert.AreEqual(rtl ? 0.4 * width : -0.4 * width, start[0], 1);
        Assert.AreEqual(rtl ? -width : width, end[0], 1);
    }

    [TestMethod]
    [DataRow("otp-ltr", false)]
    [DataRow("otp-rtl", true)]
    public async Task TheOtpLoadingSweep_RunsFromItsOwnWidthBeforeTheStartToTheEnd(string id, bool rtl)
    {
        await OpenAsync(Route);
        var selector = $"#{id} .bit-otp-ldr";
        var width = (await BoxAsync(selector))[4];

        await PauseAsync(selector, "::after", 0);
        var start = await Page.EvaluateAsync<double[]>(PseudoOffset, new object?[] { selector, "::after" });
        await PauseAsync(selector, "::after", 0.9999);
        var end = await Page.EvaluateAsync<double[]>(PseudoOffset, new object?[] { selector, "::after" });

        Assert.AreEqual(0.33 * width, start[1], 1, "the sweep is a third of the bar");
        Assert.AreEqual(rtl ? 0.33 * width : -0.33 * width, start[0], 1);
        Assert.AreEqual(rtl ? -width : width, end[0], 1);
    }

    [TestMethod]
    public async Task TheGridPlaceholderShimmer_CrossesFromTwoWidthsBeforeTheBarToItsEnd()
    {
        await OpenAsync(Route);
        var width = (await BoxAsync("#dtg"))[4];

        await PauseAsync("#dtg", "::after", 0);
        var start = await Page.EvaluateAsync<double[]>(PseudoOffset, new object?[] { "#dtg", "::after" });
        await PauseAsync("#dtg", "::after", 0.9999);
        var end = await Page.EvaluateAsync<double[]>(PseudoOffset, new object?[] { "#dtg", "::after" });

        Assert.AreEqual(1.52 * width, start[1], 1);
        Assert.AreEqual(-2 * width, start[0], 1);
        Assert.AreEqual(width, end[0], 1);
    }

    [TestMethod]
    public async Task TheProgressStripes_MoveBackByOneStripeACycle_OnALayerOneStripeWiderThanTheBar()
    {
        await OpenAsync(Route);
        var bar = await BoxAsync("#prb-str .bit-prb-bar");
        await PauseAsync("#prb-str .bit-prb-bar", "::before", 0);
        var start = await Page.EvaluateAsync<double[]>(PseudoOffset, new object?[] { "#prb-str .bit-prb-bar", "::before" });
        await PauseAsync("#prb-str .bit-prb-bar", "::before", 0.9999);
        var end = await Page.EvaluateAsync<double[]>(PseudoOffset, new object?[] { "#prb-str .bit-prb-bar", "::before" });

        var stripe = start[1] - bar[4];
        Assert.IsTrue(stripe > 2, $"The layer is {start[1]}px wide over a bar of {bar[4]}px.");
        Assert.AreEqual(0, start[0], 1);
        Assert.AreEqual(-stripe, end[0], 1);
    }
}
