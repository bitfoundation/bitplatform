namespace Bit.BlazorUI.Tests.E2E.Surfaces;

/// <summary>
/// Drives the ResponsiveMode of BitCallout on a phone (/e2e/callout/responsive, a 390x844 touch viewport): the Panel
/// sliding in full height from the PanelPlacement edge (End by default, Start, and the physical Left and Right, which
/// stay put in RTL while Start and End follow it), the Top and Bottom sheets, MaxHeight lifted for the panel, the arrow
/// left out, and the panel dismissed by a swipe towards its edge, kept by a swipe the other way, and dismissed by a tap
/// outside it.
/// </summary>
[TestClass]
[E2ERetry]
public class BitCalloutResponsiveE2ETests : E2ETestBase
{
    private const string Url = "/e2e/callout/responsive";
    private const double Width = 390;
    private const double Height = 844;

    protected override BrowserNewContextOptions? ContextOptions => new()
    {
        ViewportSize = new() { Width = (int)Width, Height = (int)Height },
        HasTouch = true,
    };

    private ILocator Callout => Page.Locator(".bit-clo-cal:has(#res-body)");

    [TestMethod]
    public async Task Panel_ByDefault_SlidesInFullHeightFromTheEndEdge()
    {
        await OpenAsync($"{Url}?mode=Panel");

        await OpenPanelAsync();

        await Expect(Callout).ToHaveClassAsync(HasClass("bit-clo-res"));
        await Expect(Callout).ToHaveClassAsync(HasClass("bit-clo-end"));
        var box = await BoxAsync(Callout);
        Near(Width, box.X + box.Width, "on the right edge");
        Near(0, box.Y, "from the top");
        Near(Height, box.Height, "full height");
        Assert.IsTrue(box.X > 0, "The panel covers the whole width.");

        // A panel is sized against the screen, so there is nothing for an arrow to point at.
        await Expect(Page.Locator(".bit-clo-arw")).ToBeHiddenAsync();
    }

    [TestMethod]
    [DataRow("Start", false, "left")]
    [DataRow("End", false, "right")]
    [DataRow("Start", true, "right")]
    [DataRow("End", true, "left")]
    [DataRow("Left", true, "left")]
    [DataRow("Right", true, "right")]
    [DataRow("Left", false, "left")]
    [DataRow("Right", false, "right")]
    public async Task PanelPlacement_PutsThePanelOnItsEdge(string placement, bool rtl, string edge)
    {
        await OpenAsync($"{Url}?mode=Panel&panel={placement}&rtl={rtl.ToString().ToLowerInvariant()}");

        await OpenPanelAsync();

        var box = await BoxAsync(Callout);
        if (edge == "left")
        {
            Near(0, box.X, "on the left edge");
        }
        else
        {
            Near(Width, box.X + box.Width, "on the right edge");
        }

        Near(Height, box.Height, "full height");
    }

    [TestMethod]
    public async Task TopSheet_ComesDownFullWidthAndAsTallAsItsContent()
    {
        await OpenAsync($"{Url}?mode=Top");

        await OpenPanelAsync();

        await Expect(Callout).ToHaveClassAsync(HasClass("bit-clo-top"));
        var box = await BoxAsync(Callout);
        Near(0, box.Y, "at the top");
        Near(0, box.X, "from the left");
        Near(Width, box.Width, "full width");
        Assert.IsTrue(box.Height < Height / 2, $"The sheet is {box.Height}px tall.");
    }

    [TestMethod]
    public async Task BottomSheet_ComesUpFullWidthAndAsTallAsItsContent()
    {
        await OpenAsync($"{Url}?mode=Bottom");

        await OpenPanelAsync();

        await Expect(Callout).ToHaveClassAsync(HasClass("bit-clo-btm"));
        var box = await BoxAsync(Callout);
        Near(Height, box.Y + box.Height, "at the bottom");
        Near(Width, box.Width, "full width");
        Assert.IsTrue(box.Height < Height / 2, $"The sheet is {box.Height}px tall.");
    }

    [TestMethod]
    public async Task MaxHeight_IsLiftedForThePanel()
    {
        await OpenAsync($"{Url}?mode=Panel&capped=true");

        await OpenPanelAsync();

        await Expect(Callout).ToHaveClassAsync(HasClass("bit-clo-mxh"));
        Near(Height, (await BoxAsync(Callout)).Height, "full height despite MaxHeight");
    }

    [TestMethod]
    [DataRow("Panel", false)]
    [DataRow("Panel", true)]
    [DataRow("Top", false)]
    [DataRow("Bottom", false)]
    public async Task AContentTallerThanTheScreen_ScrollsInThePanel(string mode, bool capped)
    {
        await OpenAsync($"{Url}?mode={mode}&capped={capped.ToString().ToLowerInvariant()}&long=true");

        await OpenPanelAsync();
        await NextFramesAsync();

        var box = await BoxAsync(Callout);
        if (mode == "Panel") Near(Height, box.Height, "full height");
        Assert.IsTrue(box.Y >= -1 && box.Y + box.Height <= Height + 1, $"The panel runs from {box.Y} to {box.Y + box.Height}.");

        await AssertTheLastRowIsReachedByTheWheelAsync(Height);
    }

    [TestMethod]
    public async Task AContentTallerThanTheWindow_ScrollsInTheCalloutOfAWiderScreen()
    {
        await Page.SetViewportSizeAsync(1280, 600);
        await OpenAsync($"{Url}?mode=Panel&long=true");

        await OpenPanelAsync();

        var box = await BoxAsync(Callout);
        Assert.IsTrue(box.Y >= 0 && box.Y + box.Height <= 600, $"The callout runs from {box.Y} to {box.Y + box.Height} in a window 600px tall.");

        await AssertTheLastRowIsReachedByTheWheelAsync(600);
    }

    // What the on-screen keyboard does to an open panel. With a header it is the body between the parts that scrolls.
    [TestMethod]
    [DataRow("Panel", false)]
    [DataRow("Top", false)]
    [DataRow("Bottom", false)]
    [DataRow("Panel", true)]
    [DataRow("Bottom", true)]
    public async Task AScrolledPanel_LaidOutAgain_StaysWhereItWasScrolledTo(string mode, bool header)
    {
        await OpenAsync($"{Url}?mode={mode}&long=true&header={header.ToString().ToLowerInvariant()}");
        await OpenPanelAsync();
        await NextFramesAsync();

        var scroller = header ? Page.Locator(".bit-clo-bdy:has(> #res-body)") : Callout;
        await scroller.EvaluateAsync("el => el.scrollTop = 300");
        Near(300, await scroller.EvaluateAsync<double>("el => el.scrollTop"), "scrolled");

        await Page.EvaluateAsync("() => { for (let i = 0; i < 2; i++) BitBlazorUI.Callouts.reposition(); }");
        await NextFramesAsync();

        Near(300, await scroller.EvaluateAsync<double>("el => el.scrollTop"), "still scrolled");

        // Read in the very task that laid it out: a list capped in a later one is painted at its top for a frame.
        Near(300, await scroller.EvaluateAsync<double>("el => { BitBlazorUI.Callouts.reposition(); return el.scrollTop; }"), "scrolled at every frame");
    }

    [TestMethod]
    public async Task APopupOpenInAScrolledPanel_LaidOutAgain_StaysAtItsFieldAndSettles()
    {
        await OpenAsync($"{Url}?mode=Panel&long=true&header=true&nested=true");
        await OpenPanelAsync();
        await NextFramesAsync();

        var field = Page.Locator("#res-nested [role=combobox]").First;
        await field.ScrollIntoViewIfNeededAsync();
        await Page.Locator(".bit-clo-bdy:has(> #res-body)").EvaluateAsync("el => el.scrollTop += 100");
        await field.ClickAsync();
        var list = Page.Locator(".bit-drp-cal:visible");
        await Expect(list).ToBeVisibleAsync();
        // Past the entry animation of the list.
        await Page.WaitForTimeoutAsync(500);
        var before = await BoxAsync(list);

        var passes = await Page.EvaluateAsync<int>("""
            async () => {
                const callouts = BitBlazorUI.Callouts;
                const position = callouts.position;
                let count = 0;
                callouts.position = (...args) => { count++; return position(...args); };
                callouts.reposition();
                await new Promise(resolve => setTimeout(resolve, 600));
                callouts.position = position;
                return count;
            }
            """);

        Assert.IsTrue(passes <= 4, $"The callouts were laid out {passes} times after one change.");
        var after = await BoxAsync(list);
        Near(before.X, after.X, "left of the list");
        Near(before.Y, after.Y, "top of the list");
    }

    [TestMethod]
    public async Task Swipe_TheEndPanelTowardsItsEdge_DismissesIt()
    {
        await OpenAsync($"{Url}?mode=Panel");
        await OpenPanelAsync();
        await SkipWithoutTouchEventsAsync();

        var box = await BoxAsync(Callout);
        await SwipeAsync(box.Width * 0.6, 0);

        await Expect(Page.Locator("#res-dismissed")).ToHaveTextAsync("1");
        await Expect(Page.Locator("#res")).Not.ToHaveClassAsync(HasClass("bit-clo-opn"));
        await PollAsync(async () => (await BoxAsync(Callout)).X, x => x >= Width - 1, "the panel did not slide out");
    }

    [TestMethod]
    public async Task Swipe_TheEndPanelAwayFromItsEdge_KeepsItOpen()
    {
        await OpenAsync($"{Url}?mode=Panel");
        await OpenPanelAsync();
        await SkipWithoutTouchEventsAsync();

        var before = await BoxAsync(Callout);
        await SwipeAsync(-before.Width * 0.6, 0);
        await NextFramesAsync();

        await Expect(Page.Locator("#res-dismissed")).ToHaveTextAsync("0");
        await Expect(Page.Locator("#res")).ToHaveClassAsync(HasClass("bit-clo-opn"));
        await PollAsync(async () => (await BoxAsync(Callout)).X, x => Math.Abs(x - before.X) < 1, "the panel did not settle back");
    }

    [TestMethod]
    public async Task Swipe_TheBottomSheetDown_DismissesIt()
    {
        await OpenAsync($"{Url}?mode=Bottom");
        await OpenPanelAsync();
        await SkipWithoutTouchEventsAsync();

        var box = await BoxAsync(Callout);
        await SwipeAsync(0, box.Height * 0.8);

        await Expect(Page.Locator("#res-dismissed")).ToHaveTextAsync("1");
        await PollAsync(async () => (await BoxAsync(Callout)).Y, y => y >= Height - 1, "the sheet did not slide out");
    }

    [TestMethod]
    public async Task Tap_OutsideThePanel_DismissesIt()
    {
        await OpenAsync($"{Url}?mode=Panel");
        await OpenPanelAsync();

        var box = await BoxAsync(Callout);
        await Page.Touchscreen.TapAsync((float)(box.X / 2), (float)(Height / 2));

        await Expect(Page.Locator("#res-dismissed")).ToHaveTextAsync("1");
        await Expect(Page.Locator("#res")).Not.ToHaveClassAsync(HasClass("bit-clo-opn"));
    }

    [TestMethod]
    public async Task Panel_WhileClosed_IsOutOfTheAccessibilityTree()
    {
        await OpenAsync($"{Url}?mode=Panel");

        var active = Page.Locator("#res-active");

        // A closed panel is laid out beside the screen for the slide that brings it in, and it is out of reach of a
        // screen reader and of the keyboard there, not only out of sight.
        await Expect(Callout).ToBeHiddenAsync();
        await Expect(active).ToBeHiddenAsync();

        await OpenPanelAsync();
        await Expect(active).ToBeVisibleAsync();

        var box = await BoxAsync(Callout);
        await Page.Touchscreen.TapAsync((float)(box.X / 2), (float)(Height / 2));

        // The dismissal hides it at once; the closed state it is handed back to once it has slid out hides it too.
        await Expect(Page.Locator("#res")).Not.ToHaveClassAsync(HasClass("bit-clo-opn"));
        await Expect(Callout).ToHaveCSSAsync("visibility", "hidden");
        await Expect(Callout).ToBeHiddenAsync();
        await Expect(active).ToBeHiddenAsync();
    }

    // Reached the way a user does, since a script can scroll a box the user cannot (overflow: hidden).
    private async Task AssertTheLastRowIsReachedByTheWheelAsync(double screenHeight)
    {
        var box = await BoxAsync(Callout);
        await Page.Mouse.MoveAsync((float)(box.X + box.Width / 2), (float)(box.Y + box.Height / 2));
        await Page.Mouse.WheelAsync(0, 5000);

        await PollAsync(() => Callout.EvaluateAsync<bool>("el => el.scrollTop > 0 && el.scrollTop >= el.scrollHeight - el.clientHeight - 1"), done => done, "the panel did not scroll to its end");

        var row = await BoxAsync(Callout.GetByText("Row 60", new() { Exact = true }));
        Assert.IsTrue(row.Y >= 0 && row.Y + row.Height <= screenHeight + 1, $"The last row is at {row.Y} to {row.Y + row.Height}.");
    }

    private async Task OpenPanelAsync()
    {
        await Page.Locator("#res-trigger").TapAsync();

        await Expect(Page.Locator("#res")).ToHaveClassAsync(HasClass("bit-clo-opn"));
        await Expect(Page.Locator("#res-opened")).ToHaveTextAsync("1");
        await PollAsync(() => Callout.EvaluateAsync<bool>("el => el.getAnimations().length === 0 && getComputedStyle(el).opacity === '1'"), done => done, "the panel never settled");
    }

    // WebKit has a Touch constructor that refuses to construct, so a page there cannot build the touch events a swipe
    // is driven with; it is tried rather than only looked for.
    private async Task SkipWithoutTouchEventsAsync()
    {
        if (await Page.EvaluateAsync<bool>("() => { try { new TouchEvent('touchstart', { touches: [new Touch({ identifier: 1, target: document.body })] }); return true; } catch { return false; } }") is false)
        {
            Assert.Inconclusive($"{BrowserName} cannot construct the touch events a swipe is driven with.");
        }
    }

    // A touch drag across the callout, as the swipe code hears it on a touch device: touchstart, a run of touchmoves
    // a frame apart and a touchend.
    private Task SwipeAsync(double dx, double dy)
    {
        return Callout.EvaluateAsync(@"async (el, [dx, dy]) => {
            const r = el.getBoundingClientRect();
            const x0 = r.left + r.width / 2;
            const y0 = r.top + Math.min(r.height / 2, 40);
            const touch = (x, y) => new Touch({ identifier: 1, target: el, clientX: x, clientY: y, screenX: x, screenY: y, pageX: x, pageY: y });
            const fire = (type, x, y, ended) => {
                const t = touch(x, y);
                el.dispatchEvent(new TouchEvent(type, {
                    bubbles: true, cancelable: true,
                    touches: ended ? [] : [t], targetTouches: ended ? [] : [t], changedTouches: [t]
                }));
            };
            fire('touchstart', x0, y0);
            const steps = 10;
            for (let i = 1; i <= steps; i++) {
                await new Promise(resolve => requestAnimationFrame(resolve));
                fire('touchmove', x0 + dx * i / steps, y0 + dy * i / steps);
            }
            await new Promise(resolve => requestAnimationFrame(resolve));
            fire('touchend', x0 + dx, y0 + dy, true);
        }", new[] { dx, dy });
    }

    private static async Task<LayoutBox> BoxAsync(ILocator locator)
    {
        var box = await locator.EvaluateAsync<double[]>("el => { const r = el.getBoundingClientRect(); return [r.x, r.y, r.width, r.height]; }");
        return new(box[0], box[1], box[2], box[3]);
    }

    private static void Near(double expected, double actual, string what, double tolerance = 1.5)
    {
        Assert.IsTrue(Math.Abs(expected - actual) <= tolerance, $"{what}: expected {expected}, got {actual}.");
    }

    private async Task<T> PollAsync<T>(Func<Task<T>> read, Func<T, bool> done, string message)
    {
        var started = DateTime.UtcNow;
        T value;
        do
        {
            value = await read();
            if (done(value)) return value;
            await NextFramesAsync();
        } while (DateTime.UtcNow - started < TimeSpan.FromMilliseconds(DefaultTimeout));

        Assert.Fail($"{message} (last value: {value})");
        return value;
    }

    private sealed record LayoutBox(double X, double Y, double Width, double Height);
}
