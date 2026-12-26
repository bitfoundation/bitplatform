namespace Bit.BlazorUI.Tests.E2E.Navs;

/// <summary>
/// Drives a Responsive BitDropMenu whose content is taller than the screen (/e2e/drop-menu/responsive), with no
/// ScrollContainerId: on a phone the panel runs from one edge of the screen to the other and scrolls, by the wheel and by
/// a finger, without the scroll dismissing it, while a swipe still does once there is nothing left to scroll that way; on
/// a wider screen, where it is an ordinary callout, it is kept inside the window and scrolls there.
/// </summary>
[TestClass]
[E2ERetry]
public class BitDropMenuResponsiveE2ETests : E2ETestBase
{
    private const string Url = "/e2e/drop-menu/responsive";
    private const int Height = 844;

    protected override BrowserNewContextOptions? ContextOptions => new()
    {
        ViewportSize = new() { Width = 390, Height = Height },
        HasTouch = true
    };

    private ILocator Button => Page.Locator("#res > .bit-drm-btn");
    private ILocator Callout => Page.Locator(".bit-drm-cal");

    [TestMethod]
    [DataRow("End", false)]
    [DataRow("Start", false)]
    [DataRow("Top", false)]
    [DataRow("Bottom", false)]
    [DataRow("End", true)]
    public async Task Panel_RunsTheFullHeightOfTheScreen_AndScrollsToItsLastRow(string placement, bool capped)
    {
        await OpenMenuAsync($"?panel={placement}&capped={capped.ToString().ToLowerInvariant()}");

        var box = await BoxAsync(Callout);
        Assert.AreEqual(0, box.Y, 1.5, "From the top of the screen.");
        Assert.AreEqual(Height, box.Height, 1.5, "To the bottom of it.");

        await AssertTheWheelReachesTheLastRowAsync(Height);
    }

    [TestMethod]
    public async Task Callout_OfAWiderScreen_IsKeptInsideTheWindow_AndScrollsToItsLastRow()
    {
        await Page.SetViewportSizeAsync(1280, 600);
        await OpenMenuAsync("");

        var box = await BoxAsync(Callout);
        Assert.IsTrue(box.Y >= 0 && box.Y + box.Height <= 600, $"The callout runs from {box.Y} to {box.Y + box.Height} in a window 600px tall.");

        await AssertTheWheelReachesTheLastRowAsync(600);
    }

    [TestMethod]
    [DataRow("End")]
    [DataRow("Top")]
    [DataRow("Bottom")]
    public async Task Panel_IsScrolledByAFinger_WithoutBeingDismissed(string placement)
    {
        SkipWithoutRealTouches();
        await OpenMenuAsync($"?panel={placement}");

        await DragFingerAsync(600, -400);
        await WaitForScrollTopAsync("top > 200");
        var before = await Callout.EvaluateAsync<double>("el => el.scrollTop");

        // Back further than it was scrolled: the drag that brings a sheet back to its top does not go on to dismiss it.
        await DragFingerAsync(150, 600);
        await WaitForScrollTopAsync($"top < {before.ToString(System.Globalization.CultureInfo.InvariantCulture)} - 100");

        await CatchUpWithThePageAsync();
        await Expect(Button).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(Page.Locator("#res-dismissed")).ToHaveTextAsync("0");
        Assert.AreEqual(0, (await BoxAsync(Callout)).Y, 1.5, "The panel was dragged along with the scroll.");
    }

    [TestMethod]
    public async Task BottomSheet_SwipedDownFromItsTop_IsDismissed()
    {
        SkipWithoutRealTouches();
        await OpenMenuAsync("?panel=Bottom");

        await DragFingerAsync(150, 500);

        await Expect(Button).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Page.Locator("#res-dismissed")).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task TopSheet_SwipedUpFromItsEnd_IsDismissed()
    {
        SkipWithoutRealTouches();
        await OpenMenuAsync("?panel=Top");
        await Callout.EvaluateAsync("el => el.scrollTop = el.scrollHeight");
        await NextFramesAsync();

        await DragFingerAsync(700, -500);

        await Expect(Button).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Page.Locator("#res-dismissed")).ToHaveTextAsync("1");
    }

    private static void SkipWithoutRealTouches()
    {
        if (IsChromium is false) Assert.Inconclusive("Only Chromium's protocol sends the touches a browser scrolls by.");
    }

    private async Task OpenMenuAsync(string query)
    {
        await OpenAsync(Url + query);
        await Button.TapAsync();

        await Expect(Button).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(Callout).ToHaveCSSAsync("opacity", "1");
        await Expect(Callout).ToHaveCSSAsync("transform", new System.Text.RegularExpressions.Regex(@"^(none|matrix\(1, 0, 0, 1, 0, 0\))$"));
        await NextFramesAsync();
    }

    // Reached the way a user does, since a script can scroll a box the user cannot (overflow: hidden).
    private async Task AssertTheWheelReachesTheLastRowAsync(double screenHeight)
    {
        var box = await BoxAsync(Callout);
        await Page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
        await Page.Mouse.WheelAsync(0, 5000);

        await WaitForScrollTopAsync("top > 0 && top >= el.scrollHeight - el.clientHeight - 1");

        var row = await BoxAsync(Callout.GetByText("Row 40", new() { Exact = true }));
        Assert.IsTrue(row.Y >= 0 && row.Y + row.Height <= screenHeight + 1, $"The last row is at {row.Y} to {row.Y + row.Height}.");
        await Expect(Button).ToHaveAttributeAsync("aria-expanded", "true");
    }

    private Task WaitForScrollTopAsync(string condition)
    {
        return Callout.EvaluateAsync($@"async el => {{
            const until = performance.now() + 5000;
            for (;;) {{
                const top = el.scrollTop;
                if ({condition}) return;
                if (performance.now() > until) throw new Error('The panel is scrolled to ' + top + ', not {condition}');
                await new Promise(resolve => requestAnimationFrame(resolve));
            }}
        }}");
    }

    // A one-finger drag down (or up, for a negative distance) the middle of the panel, through the browser's own touch
    // pipeline: the touch events a script dispatches scroll nothing.
    private async Task DragFingerAsync(double y, double distance)
    {
        var box = await BoxAsync(Callout);
        var x = (double)(box.X + box.Width / 2);
        var cdp = await Page.Context.NewCDPSessionAsync(Page);

        await SendAsync("touchStart", y);
        const int steps = 20;
        for (var i = 1; i <= steps; i++)
        {
            await SendAsync("touchMove", y + distance * i / steps);
            await NextFramesAsync();
        }
        await SendAsync("touchEnd", null);
        await cdp.DetachAsync();

        Task SendAsync(string type, double? at) => cdp.SendAsync("Input.dispatchTouchEvent", new Dictionary<string, object>
        {
            ["type"] = type,
            ["touchPoints"] = at is null ? Array.Empty<object>() : new object[] { new Dictionary<string, object> { ["x"] = x, ["y"] = at.Value, ["id"] = 1 } }
        });
    }

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator)
    {
        var box = await locator.BoundingBoxAsync();
        Assert.IsNotNull(box, "The element has no box.");
        return box;
    }
}
