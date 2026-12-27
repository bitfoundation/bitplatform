namespace Bit.BlazorUI.Tests.E2E.Navs;

/// <summary>
/// Drives a Responsive BitDropMenu whose content is taller than the screen (/e2e/drop-menu/responsive), with no
/// ScrollContainerId: on a phone the panel runs from one edge of the screen to the other and scrolls, by the wheel and by
/// a finger, without the scroll dismissing it, while a swipe still does once there is nothing left to scroll that way; on
/// a wider screen, where it is an ordinary callout, it is kept inside the window and scrolls there. It stays where it was
/// scrolled to when the visible part of the screen changes, a scroll past its end does not go on to the page, and its
/// scrollbar scrolls it rather than dragging the panel.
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

    // What the on-screen keyboard does to an open panel: the visual viewport changes, and the callout is laid out again.
    [TestMethod]
    [DataRow("End", false)]
    [DataRow("Top", false)]
    [DataRow("Bottom", false)]
    [DataRow("Bottom", true)]
    public async Task Panel_LaidOutAgain_StaysWhereItWasScrolledTo(string placement, bool capped)
    {
        await OpenMenuAsync($"?panel={placement}&capped={capped.ToString().ToLowerInvariant()}");
        await Callout.EvaluateAsync("el => el.scrollTop = 300");

        // Twice in a row, as the keyboard sliding in reports it, the second before the first has settled.
        await Page.EvaluateAsync("() => { for (let i = 0; i < 2; i++) BitBlazorUI.Callouts.reposition(); }");
        await NextFramesAsync();

        Assert.AreEqual(300, await Callout.EvaluateAsync<double>("el => el.scrollTop"), 1);
        await Expect(Button).ToHaveAttributeAsync("aria-expanded", "true");
    }

    [TestMethod]
    [DataRow(1280, 600, false)]
    [DataRow(1280, 600, true)]
    [DataRow(390, Height, false)]
    public async Task ScrollPastTheLastRow_DoesNotMoveThePage(int width, int height, bool capped)
    {
        if (await Page.EvaluateAsync<bool>("() => CSS.supports('overscroll-behavior', 'contain')") is false)
        {
            Assert.Inconclusive("This engine does not implement overscroll-behavior.");
        }

        await Page.SetViewportSizeAsync(width, height);
        await OpenMenuAsync($"?capped={capped.ToString().ToLowerInvariant()}", tallPage: true);
        await AssertTheWheelReachesTheLastRowAsync(height);

        // A wheel turned right after another goes on scrolling what that one scrolled, so a new one is waited for.
        await Page.WaitForTimeoutAsync(1000);
        await Page.Mouse.WheelAsync(0, 300);
        await Page.WaitForTimeoutAsync(500);

        Assert.AreEqual(0, await Page.EvaluateAsync<double>("() => window.scrollY"), "The page was scrolled.");
        await Expect(Button).ToHaveAttributeAsync("aria-expanded", "true");
    }

    [TestMethod]
    public async Task MouseMovingWithNothingPressed_DoesNotDragThePanel()
    {
        await OpenMenuAsync("?panel=Start");

        // The press whose release never reached the page, and the mouse moved across the panel after it.
        var transform = await Callout.EvaluateAsync<string>(@"async el => {
            const box = el.getBoundingClientRect();
            const fire = (type, x, buttons) => el.dispatchEvent(new PointerEvent(type,
                { pointerId: 1, pointerType: 'mouse', isPrimary: true, bubbles: type !== 'pointerleave', cancelable: true, clientX: x, clientY: 300, buttons }));
            const right = box.right - 20;
            fire('pointerdown', right, 1);
            fire('pointermove', right - box.width * 0.5, 0);
            const dragged = el.style.transform;
            fire('pointerleave', right - box.width * 0.6, 0);
            return dragged;
        }");
        await CatchUpWithThePageAsync();

        Assert.IsFalse(transform.Contains('-'), $"The panel followed the mouse: {transform}");
        await Expect(Button).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(Page.Locator("#res-dismissed")).ToHaveTextAsync("0");
    }

    [TestMethod]
    public async Task Scrollbar_DraggedWithAMouse_ScrollsThePanel_WithoutDraggingIt()
    {
        if (BrowserName != "chromium") Assert.Inconclusive("Only Chromium is launched here with the scrollbars a headless browser hides.");

        await using var browser = await Page.Context.Browser!.BrowserType.LaunchAsync(new() { IgnoreDefaultArgs = ["--hide-scrollbars"] });
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 390, Height = Height } });
        await page.GotoAsync($"{BaseUrl}{Url}?panel=Start");
        await Expect(page.Locator("#status")).ToHaveTextAsync("Ready");
        var button = page.Locator("#res > .bit-drm-btn");
        var callout = page.Locator(".bit-drm-cal");
        await button.ClickAsync();
        await Expect(callout).ToHaveCSSAsync("transform", new System.Text.RegularExpressions.Regex(@"^(none|matrix\(1, 0, 0, 1, 0, 0\))$"));

        var box = await BoxAsync(callout);
        var scrollbar = await callout.EvaluateAsync<double>("el => el.offsetWidth - el.clientWidth");
        Assert.IsTrue(scrollbar > 0, "The panel has no scrollbar to drag.");

        var x = (float)(box.X + box.Width - scrollbar / 2);
        await page.Mouse.MoveAsync(x, 60);
        await page.Mouse.DownAsync();
        // Down the scrollbar, and sideways off it, the way a hand drags one.
        await page.Mouse.MoveAsync(x, 200, new() { Steps = 5 });
        await page.Mouse.MoveAsync((float)(box.X + box.Width * 0.4), 260, new() { Steps = 5 });
        Assert.AreEqual(0, (await BoxAsync(callout)).X, 1, "The panel was dragged by its scrollbar.");
        await page.Mouse.UpAsync();
        await page.Mouse.MoveAsync((float)(box.X + box.Width * 0.1), 300, new() { Steps = 5 });
        await page.Mouse.MoveAsync((float)(box.X + box.Width + 30), 300, new() { Steps = 5 });
        await page.EvaluateAsync("() => new Promise(resolve => setTimeout(resolve, 100))");

        Assert.IsTrue(await callout.EvaluateAsync<double>("el => el.scrollTop") > 0, "The scrollbar did not scroll the panel.");
        Assert.AreEqual(0, (await BoxAsync(callout)).X, 1, "The panel followed the mouse once the scrollbar was let go.");
        await Expect(button).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(page.Locator("#res-dismissed")).ToHaveTextAsync("0");
    }

    private static void SkipWithoutRealTouches()
    {
        if (IsChromium is false) Assert.Inconclusive("Only Chromium's protocol sends the touches a browser scrolls by.");
    }

    private async Task OpenMenuAsync(string query, bool tallPage = false)
    {
        await OpenAsync(Url + query);
        if (tallPage) await Page.EvaluateAsync("() => { document.body.style.minHeight = '4000px'; }");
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
