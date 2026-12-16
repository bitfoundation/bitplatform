using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of BitResourceTimeline in a real browser, with its real stylesheet and script: the resource rows, the
/// bars and the time axis the engine lays out (through the HTML renderer, so each bar is an element of its own), the
/// selection by a click, a Ctrl+click, a marquee and the public methods, the clicks, double-clicks and right-clicks it
/// reports on the bars and on both axes, the hover tooltip, the keyboard's roving focus and what the live region says of
/// it, Escape and its claim, paging, zooming and panning by the keyboard, the wheel and the public methods, the
/// resizable resource column, the server's prerendered HTML and an axe scan. The page lays four fixed days of March 2025
/// out in UTC and en-US at 60 pixels an hour, so every position and every text is the same wherever the tests run.
/// </summary>
[TestClass]
[E2ERetry]
public class BitResourceTimelineE2ETests : BitResourceTimelineE2ETestBase
{
    private const string MainPage = "/e2e/resource-timeline";

    private ILocator Root => Page.Locator("#rtm");

    private ILocator Viewport => Root.Locator(".bit-rtm-vpt");

    private ILocator LiveRegion => Root.Locator(".bit-rtm-lvr");

    private ILocator Splitter => Root.Locator(".bit-rtm-spl");

    private ILocator Bar(string id) => BarOf(Root, id);

    private static Regex Announced(string text) => new($"^{Regex.Escape(text)} ?$");

    private async Task OpenMainAsync()
    {
        await OpenAsync(MainPage);
        await Expect(Bar("a1")).ToBeAttachedAsync();
        await WaitForLoadedAsync(Root);
        await Expect(Page.Locator("#view-count")).Not.ToHaveTextAsync("0");
    }

    private Task<(float X, float Y)> PointAsync(double hours, int row, double offsetInRow = RowHeight / 2) => ContentPointAsync(Root, hours, row, offsetInRow);

    private async Task ClickAtAsync((float X, float Y) point, string? modifier = null)
    {
        if (modifier is not null) await Page.Keyboard.DownAsync(modifier);
        await Page.Mouse.ClickAsync(point.X, point.Y);
        if (modifier is not null) await Page.Keyboard.UpAsync(modifier);
    }

    private async Task ClickBarAsync(string id, string? modifier = null)
    {
        await ClickAtAsync(await CenterAsync(Bar(id)), modifier);
    }

    // ---------------------------------------------------------------- lifecycle

    [TestMethod]
    public async Task Prerender_TheServerHtml_AlreadyHoldsTheRootAndItsNamedViewport()
    {
        var response = await Page.APIRequest.GetAsync($"{BaseUrl}{MainPage}");
        var html = await response.TextAsync();

        Assert.IsTrue(response.Ok);
        StringAssert.Contains(html, "id=\"rtm\" class=\"bit-rtm\"");
        StringAssert.Contains(html, "role=\"application\"");
        StringAssert.Contains(html, "aria-label=\"Resource timeline\"");
        // the surface is the script's: the prerendered viewport is empty until it runs
        Assert.IsFalse(html.Contains("bit-rtm-srf", StringComparison.Ordinal));
        StringAssert.Contains(html, "Loading", "The prerendered HTML is the one sent before the page is interactive.");

        await OpenMainAsync();
        await Expect(Root.Locator(".bit-rtm-srf")).ToHaveCountAsync(1);
    }

    // ---------------------------------------------------------------- rendering

    [TestMethod]
    public async Task Basic_DrawsTheResourceRowsTheTimeAxisAndTheBars()
    {
        await OpenMainAsync();

        await Expect(Root).ToHaveClassAsync(HasClass("bit-rtm"));
        // a Dir left unset writes none: the page's direction is inherited
        Assert.IsNull(await Root.GetAttributeAsync("dir"));
        await Expect(Root.Locator(".bit-rtm-srf")).ToBeVisibleAsync();

        // the resource column, the day and the hours of the axis are drawn as text
        foreach (var name in new[] { "Alice", "Bob", "Carol", "Mon, Mar 10", "00", "06", "12" })
        {
            await Expect(Root.GetByText(name, new() { Exact = true })).ToBeVisibleAsync();
        }

        // only the bars of the visible window are drawn: a5 is a day later
        await Expect(Root.Locator("[data-bar-id]")).ToHaveCountAsync(4);
        await Expect(Bar("a5")).ToHaveCountAsync(0);

        // every bar sits on its row, from its start to its end at the page's scale
        var root = (await Root.BoundingBoxAsync())!;
        var a1 = (await Bar("a1").BoundingBoxAsync())!;
        var a2 = (await Bar("a2").BoundingBoxAsync())!;
        var a3 = (await Bar("a3").BoundingBoxAsync())!;
        var a4 = (await Bar("a4").BoundingBoxAsync())!;

        Assert.AreEqual(root.X + AxisWidth + 1 * PixelsPerHour, a1.X, 1);
        Assert.AreEqual(2 * PixelsPerHour, a1.Width, 1);
        Assert.AreEqual(3 * PixelsPerHour, a4.Width, 1);
        Assert.AreEqual(16, a1.Height, 1, "The BarHeight of the Options.");
        Assert.AreEqual(a1.Y, a2.Y, 0.5, "Two bars of one resource share its row.");
        Assert.AreEqual(4 * PixelsPerHour, a2.X - a1.X, 1);
        Assert.AreEqual(RowHeight, a3.Y - a1.Y, 1);
        Assert.AreEqual(RowHeight, a4.Y - a3.Y, 1);
        Assert.IsTrue(a1.Y > root.Y + AxisHeight && a1.Y + a1.Height < root.Y + AxisHeight + RowHeight, "a1 is drawn in the first row.");

        // the bar colour of the Options, and the labels of the bars above them
        await Expect(Bar("a1")).ToHaveCSSAsync("background-color", "rgb(10, 100, 200)");
        await Expect(Root.GetByText("Design", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Root.GetByText("Deploy", new() { Exact = true })).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task Basic_TheViewportIsTheNamedFocusableApplication_WithItsDividerAndLiveRegion()
    {
        await OpenMainAsync();

        await Expect(Viewport).ToHaveAttributeAsync("role", "application");
        await Expect(Viewport).ToHaveAttributeAsync("tabindex", "0");
        await Expect(Viewport).ToHaveAttributeAsync("aria-label", "Resource timeline");
        await Expect(Viewport).ToHaveAttributeAsync("aria-roledescription", "Resource timeline");
        await Expect(Viewport).ToHaveAttributeAsync("aria-keyshortcuts", "ArrowLeft ArrowRight ArrowUp ArrowDown Home End PageUp PageDown Enter Escape");
        await Expect(Viewport).Not.ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(Viewport).Not.ToHaveAttributeAsync("data-bit-esc", "claim");
        await Expect(Viewport).ToHaveCSSAsync("direction", "ltr");
        await Expect(Viewport).ToHaveCSSAsync("overflow-x", "auto");

        await Expect(Splitter).ToHaveAttributeAsync("role", "separator");
        await Expect(Splitter).ToHaveAttributeAsync("aria-orientation", "vertical");
        await Expect(Splitter).ToHaveAttributeAsync("aria-label", "Resize resource column");
        await Expect(Splitter).ToHaveAttributeAsync("aria-valuenow", "150");
        await Expect(Splitter).ToHaveAttributeAsync("aria-valuemin", "80");
        await Expect(Splitter).ToHaveAttributeAsync("tabindex", "0");

        await Expect(LiveRegion).ToHaveAttributeAsync("aria-live", "polite");
        await Expect(LiveRegion).ToHaveAttributeAsync("aria-atomic", "true");
        await Expect(LiveRegion).ToHaveTextAsync("");

        // the timeline fills the box the page gives it
        var root = (await Root.BoundingBoxAsync())!;
        Assert.AreEqual(900, root.Width, 1);
        Assert.AreEqual(260, root.Height, 1);
    }

    [TestMethod]
    public async Task Basic_TheFirstView_IsReportedWithItsSpanAndScale()
    {
        await OpenMainAsync();

        // 750 pixels of content at 60 pixels an hour: twelve and a half hours from the start of the range
        await Expect(Page.Locator("#view")).ToHaveTextAsync("2025-03-10 00:00|2025-03-10 12:30|60");
    }

    // ---------------------------------------------------------------- selection

    [TestMethod]
    public async Task Selection_ClickingABar_SelectsItReportsTheClickAndClaimsEscape()
    {
        await OpenMainAsync();

        await ClickBarAsync("a1");

        await Expect(Page.Locator("#sel")).ToHaveTextAsync("a1");
        await Expect(Page.Locator("#sel-count")).ToHaveTextAsync("1");
        await Expect(Page.Locator("#click")).ToHaveTextAsync("Content|a1|r1|2025-03-10 02:00|-|-|");
        await Expect(Page.Locator("#click-count")).ToHaveTextAsync("1");
        // drawn in the selected colour of the Options, and Escape is the timeline's while there is a selection
        await Expect(Bar("a1")).ToHaveCSSAsync("background-color", "rgb(200, 50, 50)");
        await Expect(Bar("a2")).ToHaveCSSAsync("background-color", "rgb(10, 100, 200)");
        await Expect(Viewport).ToHaveAttributeAsync("data-bit-esc", "claim");
        // a press focuses the viewport, so the keyboard works right after a click
        await Expect(Viewport).ToBeFocusedAsync();

        // the same sole bar again raises no second change
        await ClickBarAsync("a1");
        await Expect(Page.Locator("#click-count")).ToHaveTextAsync("2");
        await Expect(Page.Locator("#sel-count")).ToHaveTextAsync("1");

        // another bar replaces it
        await ClickBarAsync("a3");
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("a3");
        await Expect(Bar("a1")).ToHaveCSSAsync("background-color", "rgb(10, 100, 200)");
    }

    [TestMethod]
    public async Task Selection_CtrlClick_TogglesABarInAndOutOfTheSelection()
    {
        await OpenMainAsync();

        await ClickBarAsync("a1");
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("a1");

        await ClickBarAsync("a4", "Control");
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("a1,a4");
        await Expect(Page.Locator("#click")).ToHaveTextAsync(new Regex(@"^Content\|a4\|r3\|.*\|ctrl\|-\|$"));

        await ClickBarAsync("a1", "Control");
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("a4");
        await Expect(Page.Locator("#sel-count")).ToHaveTextAsync("3");
    }

    [TestMethod]
    public async Task Selection_ClickingEmptyContent_ClearsTheSelection()
    {
        await OpenMainAsync();
        await ClickBarAsync("a2");
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("a2");

        await ClickAtAsync(await PointAsync(10, 0));

        await Expect(Page.Locator("#sel")).ToHaveTextAsync("");
        await Expect(Page.Locator("#sel-count")).ToHaveTextAsync("2");
        await Expect(Page.Locator("#click")).ToHaveTextAsync("Content|-|r1|2025-03-10 10:00|-|-|");
        await Expect(Viewport).Not.ToHaveAttributeAsync("data-bit-esc", "claim");

        // with nothing selected, clicking empty content again changes nothing
        await ClickAtAsync(await PointAsync(11, 1));
        await Expect(Page.Locator("#click")).ToHaveTextAsync("Content|-|r2|2025-03-10 11:00|-|-|");
        await Expect(Page.Locator("#sel-count")).ToHaveTextAsync("2");
    }

    [TestMethod]
    public async Task Selection_DraggingOverEmptyContent_SelectsTheBarsTheMarqueeCovers()
    {
        await OpenMainAsync();

        // from 00:30 at the top of Alice's row to 04:30 at the bottom of Bob's: a1 and a3, neither a2 (05:00) nor Carol's
        var from = await PointAsync(0.5, 0, 2);
        var to = await PointAsync(4.5, 1, RowHeight - 2);
        await Page.Mouse.MoveAsync(from.X, from.Y);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync(from.X + 40, from.Y + 20, new() { Steps = 4 });
        await Page.Mouse.MoveAsync(to.X, to.Y, new() { Steps = 8 });
        await Page.Mouse.UpAsync();

        await Expect(Page.Locator("#sel")).ToHaveTextAsync(new Regex("^(a1,a3|a3,a1)$"));
        await Expect(Page.Locator("#sel-count")).ToHaveTextAsync("1");
        // a drag is no click
        await Expect(Page.Locator("#click-count")).ToHaveTextAsync("0");
        await Expect(Bar("a2")).ToHaveCSSAsync("background-color", "rgb(10, 100, 200)");
        await Expect(Bar("a3")).ToHaveCSSAsync("background-color", "rgb(200, 50, 50)");
    }

    [TestMethod]
    public async Task Selection_ThePublicMethods_SelectAddReadAndClear()
    {
        await OpenMainAsync();

        await Page.Locator("#btn-select").ClickAsync();
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("a2,a3");
        await Expect(Bar("a2")).ToHaveCSSAsync("background-color", "rgb(200, 50, 50)");

        await Page.Locator("#btn-select-add").ClickAsync();
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("a2,a3,a4");

        await Page.Locator("#btn-get-selected").ClickAsync();
        await Expect(Page.Locator("#api")).ToHaveTextAsync("a2,a3,a4");

        await Page.Locator("#btn-clear").ClickAsync();
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("");
        await Expect(Bar("a2")).ToHaveCSSAsync("background-color", "rgb(10, 100, 200)");

        await Page.Locator("#btn-get-selected").ClickAsync();
        await Expect(Page.Locator("#api")).ToHaveTextAsync("");
    }

    // ---------------------------------------------------------------- pointer

    [TestMethod]
    public async Task Pointer_ADoubleClick_IsReportedOnceAfterItsTwoClicks()
    {
        await OpenMainAsync();

        var point = await CenterAsync(Bar("a4"));
        await Page.Mouse.DblClickAsync(point.X, point.Y);

        await Expect(Page.Locator("#dblclick-count")).ToHaveTextAsync("1");
        await Expect(Page.Locator("#dblclick")).ToHaveTextAsync("Content|a4|r3|2025-03-10 04:30|-|-|");
        await Expect(Page.Locator("#click-count")).ToHaveTextAsync("2");
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("a4");
    }

    [TestMethod]
    public async Task Pointer_ARightClick_ReportsWhatIsUnderIt_WithoutChangingTheSelection()
    {
        await OpenMainAsync();
        await ClickBarAsync("a1");
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("a1");

        var point = await CenterAsync(Bar("a3"));
        await Page.Mouse.ClickAsync(point.X, point.Y, new() { Button = MouseButton.Right });

        await Expect(Page.Locator("#ctx")).ToHaveTextAsync("Content|a3|r2|2025-03-10 03:00|-|-|");
        await Expect(Page.Locator("#ctx-count")).ToHaveTextAsync("1");
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("a1");
        await Expect(Page.Locator("#sel-count")).ToHaveTextAsync("1");

        // a row of the resource column reports its resource
        var root = (await Root.BoundingBoxAsync())!;
        await Page.Mouse.ClickAsync(root.X + 40, (float)(root.Y + AxisHeight + 2 * RowHeight + 20), new() { Button = MouseButton.Right });
        await Expect(Page.Locator("#ctx")).ToHaveTextAsync("ResourceAxis|-|r3|-|-|-|");

        // the time axis reports nothing
        await Page.Mouse.ClickAsync(root.X + 400, root.Y + 30, new() { Button = MouseButton.Right });
        await NextFramesAsync();
        await Expect(Page.Locator("#ctx-count")).ToHaveTextAsync("2");
    }

    [TestMethod]
    public async Task Pointer_ClicksOnTheAxesAndTheCorner_ReportTheirArea_AndClearTheSelection()
    {
        await OpenMainAsync();
        await ClickBarAsync("a2");
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("a2");
        var root = (await Root.BoundingBoxAsync())!;

        // the time axis, at 05:00
        await Page.Mouse.ClickAsync((float)(root.X + AxisWidth + 5 * PixelsPerHour), root.Y + 40);
        await Expect(Page.Locator("#click")).ToHaveTextAsync("TimeAxis|-|-|2025-03-10 05:00|-|-|");
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("");

        // Bob's row of the resource column
        await Page.Mouse.ClickAsync(root.X + 40, (float)(root.Y + AxisHeight + RowHeight + 20));
        await Expect(Page.Locator("#click")).ToHaveTextAsync("ResourceAxis|-|r2|-|-|-|");

        // the corner
        await Page.Mouse.ClickAsync(root.X + 40, root.Y + 20);
        await Expect(Page.Locator("#click")).ToHaveTextAsync("Corner|-|-|-|-|-|");
        await Expect(Page.Locator("#click-count")).ToHaveTextAsync("4");
    }

    [TestMethod]
    public async Task Tooltip_HoveringABar_ShowsItsLabelResourceAndTimes_AndLeavingItHidesIt()
    {
        await OpenMainAsync();
        var tooltip = Page.Locator("body > .bit-rtm-ttp");

        var point = await CenterAsync(Bar("a3"));
        await Page.Mouse.MoveAsync(point.X - 10, point.Y);
        await Page.Mouse.MoveAsync(point.X, point.Y, new() { Steps = 3 });

        await Expect(tooltip).ToBeVisibleAsync();
        await Expect(tooltip).ToHaveTextAsync(new Regex($"^Build\\s*Bob\\s*{Clock("Mar 10, 02:00 AM")} – {Clock("Mar 10, 04:00 AM")}$"));
        await Expect(tooltip).ToHaveCSSAsync("pointer-events", "none");

        // over empty content it goes away
        var empty = await PointAsync(10, 1);
        await Page.Mouse.MoveAsync(empty.X, empty.Y, new() { Steps = 3 });
        await Expect(tooltip).ToBeHiddenAsync();
    }

    // ---------------------------------------------------------------- keyboard

    [TestMethod]
    public async Task Keyboard_TheArrowsMoveARovingFocusOverTheBars_AndTheLiveRegionSaysWhere()
    {
        await OpenMainAsync();
        await Viewport.FocusAsync();

        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(LiveRegion).ToHaveTextAsync(new Regex($"^Alice: Design, {Clock("Mar 10, 01:00 AM")} to {Clock("Mar 10, 03:00 AM")} ?$"));

        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(LiveRegion).ToHaveTextAsync(new Regex($"^Alice: Review, {Clock("Mar 10, 05:00 AM")} to {Clock("Mar 10, 07:00 AM")} ?$"));

        // the row below, at the bar nearest in time
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(LiveRegion).ToHaveTextAsync(new Regex($"^Bob: Build, {Clock("Mar 10, 02:00 AM")} to {Clock("Mar 10, 04:00 AM")} ?$"));

        // Home and End go to the ends of the row: Bob's last bar is a day later, scrolled into view
        await Page.Keyboard.PressAsync("End");
        await Expect(LiveRegion).ToHaveTextAsync(new Regex($"^Bob: Deploy, {Clock("Mar 11, 02:00 PM")} to {Clock("Mar 11, 04:00 PM")} ?$"));
        await Expect(Bar("a5")).ToBeVisibleAsync();
        await Expect(Page.Locator("#view")).ToHaveTextAsync(new Regex(@"^2025-03-11 "));

        await Page.Keyboard.PressAsync("Home");
        await Expect(LiveRegion).ToHaveTextAsync(new Regex("^Bob: Build, "));
        await Expect(Bar("a3")).ToBeVisibleAsync();

        // moving the focus selects nothing
        await Expect(Page.Locator("#sel-count")).ToHaveTextAsync("0");
        await Expect(Viewport).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task Keyboard_EnterAndSpaceSelect_AndEscapeClearsTheSelectionOnlyWhileThereIsOne()
    {
        await OpenMainAsync();
        await Viewport.FocusAsync();
        await Expect(Viewport).Not.ToHaveAttributeAsync("data-bit-esc", "claim");

        await Page.Keyboard.PressAsync("ArrowRight");
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("a1");
        await Expect(LiveRegion).ToHaveTextAsync(new Regex("^Alice: Design, .*, selected ?$"));
        await Expect(Viewport).ToHaveAttributeAsync("data-bit-esc", "claim");

        // Space toggles the focused bar into the selection
        await Page.Keyboard.PressAsync("ArrowDown");
        await Page.Keyboard.PressAsync(" ");
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("a1,a3");

        // Enter alone replaces it
        await Page.Keyboard.PressAsync("ArrowDown");
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("a4");

        await Page.Keyboard.PressAsync("Escape");
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("");
        await Expect(LiveRegion).ToHaveTextAsync(Announced("Selection cleared"));
        await Expect(Viewport).Not.ToHaveAttributeAsync("data-bit-esc", "claim");

        // an Escape with nothing selected is left alone: nothing is announced or raised
        await Page.Keyboard.PressAsync("ArrowUp");
        await Expect(LiveRegion).ToHaveTextAsync(new Regex("^Bob: "));
        await Page.Keyboard.PressAsync("Escape");
        await NextFramesAsync();
        await Expect(LiveRegion).ToHaveTextAsync(new Regex("^Bob: "));
        await Expect(Page.Locator("#sel-count")).ToHaveTextAsync("4");
    }

    [TestMethod]
    public async Task Keyboard_PageDownAndPageUp_PanTheTimeAxisByMostOfAView()
    {
        await OpenMainAsync();
        await Viewport.FocusAsync();

        // 90% of the 750 pixels of content: eleven and a quarter hours
        await Page.Keyboard.PressAsync("PageDown");
        await Expect(Page.Locator("#view")).ToHaveTextAsync("2025-03-10 11:15|2025-03-10 23:45|60");
        await Expect(Root.GetByText("18", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Bar("a1")).ToHaveCountAsync(0);

        await Page.Keyboard.PressAsync("PageUp");
        await Expect(Page.Locator("#view")).ToHaveTextAsync("2025-03-10 00:00|2025-03-10 12:30|60");
        await Expect(Bar("a1")).ToBeVisibleAsync();

        // the start of the range holds it
        await Page.Keyboard.PressAsync("PageUp");
        await NextFramesAsync();
        await Expect(Page.Locator("#view")).ToHaveTextAsync("2025-03-10 00:00|2025-03-10 12:30|60");
    }

    [TestMethod]
    public async Task Keyboard_CtrlPlusMinusAndZero_ZoomAroundTheView_AndBackToTheConfiguredScale()
    {
        await OpenMainAsync();
        await Viewport.FocusAsync();
        var a1Width = (await Bar("a1").BoundingBoxAsync())!.Width;

        await Page.Keyboard.PressAsync("Control+Equal");
        await Expect(Page.Locator("#view")).Not.ToHaveTextAsync(new Regex(@"\|60$"));
        Assert.IsTrue((await Bar("a1").BoundingBoxAsync())!.Width > a1Width, "Zooming in widens the bars.");

        await Page.Keyboard.PressAsync("Control+0");
        await Expect(Page.Locator("#view")).ToHaveTextAsync(new Regex(@"\|60$"));
        await WaitForCloseToAsync(async () => (await BoxAsync(Bar("a1"))).Width, a1Width);

        await Page.Keyboard.PressAsync("Control+Minus");
        await Expect(Page.Locator("#view")).Not.ToHaveTextAsync(new Regex(@"\|60$"));
        Assert.IsTrue((await Bar("a1").BoundingBoxAsync())!.Width < a1Width, "Zooming out narrows the bars.");
    }

    [TestMethod]
    public async Task Wheel_CtrlWheelZoomsTheContent_WhereAPlainWheelLeavesTheScale()
    {
        await OpenMainAsync();
        var point = await PointAsync(6, 1);
        await Page.Mouse.MoveAsync(point.X, point.Y);

        await Page.Keyboard.DownAsync("Control");
        await Page.Mouse.WheelAsync(0, -100);
        await Page.Keyboard.UpAsync("Control");

        // one notch in is a tenth more pixels an hour
        await Expect(Page.Locator("#view")).ToHaveTextAsync(new Regex(@"\|66$"));

        await Page.Keyboard.DownAsync("Control");
        await Page.Mouse.WheelAsync(0, 100);
        await Page.Keyboard.UpAsync("Control");
        await Expect(Page.Locator("#view")).ToHaveTextAsync(new Regex(@"\|60$"));
    }

    // ---------------------------------------------------------------- public methods

    [TestMethod]
    public async Task Zoom_ThePublicMethods_SetTheScaleAndReportIt()
    {
        await OpenMainAsync();

        await Page.Locator("#btn-pph").ClickAsync();
        await Expect(Page.Locator("#api")).ToHaveTextAsync("120");
        await Expect(Page.Locator("#view")).ToHaveTextAsync(new Regex(@"\|120$"));
        // zoomed around the centre of the view (06:15), where a2 is: two hours are 240 pixels now
        await WaitForCloseToAsync(async () => (await BoxAsync(Bar("a2"))).Width, 240);

        // two days in the 750 pixels of content
        await Page.Locator("#btn-zoom-days").ClickAsync();
        await Expect(Page.Locator("#api")).ToHaveTextAsync("15.63");
        await Expect(Page.Locator("#view")).ToHaveTextAsync(new Regex(@"\|15\.63$"));

        await Page.Locator("#btn-zoom-in").ClickAsync();
        await Expect(Page.Locator("#api")).Not.ToHaveTextAsync("15.63");
        var zoomedIn = double.Parse(await Page.Locator("#api").InnerTextAsync(), System.Globalization.CultureInfo.InvariantCulture);
        Assert.IsTrue(zoomedIn > 15.63);

        await Page.Locator("#btn-zoom-out").ClickAsync();
        await Expect(Page.Locator("#api")).ToHaveTextAsync("15.63");

        await Page.Locator("#btn-reset-zoom").ClickAsync();
        await Expect(Page.Locator("#api")).ToHaveTextAsync("60");
        await Expect(Page.Locator("#view")).ToHaveTextAsync(new Regex(@"\|60$"));
    }

    [TestMethod]
    public async Task Scroll_ThePublicMethods_PanByDaysAndScrollToATimeOrABar()
    {
        await OpenMainAsync();

        await Page.Locator("#btn-pan-day").ClickAsync();
        await Expect(Page.Locator("#api")).ToHaveTextAsync("True");
        await Expect(Page.Locator("#view")).ToHaveTextAsync("2025-03-11 00:00|2025-03-11 12:30|60");
        await Expect(Root.GetByText("Tue, Mar 11", new() { Exact = true })).ToBeVisibleAsync();

        await Page.Locator("#btn-pan-back").ClickAsync();
        await Expect(Page.Locator("#view")).ToHaveTextAsync("2025-03-10 00:00|2025-03-10 12:30|60");

        // already at the start: nothing to pan
        await Page.Locator("#btn-pan-back").ClickAsync();
        await Expect(Page.Locator("#api")).ToHaveTextAsync("False");

        // centred on Mar 12 12:00
        await Page.Locator("#btn-scroll-time").ClickAsync();
        await Expect(Page.Locator("#api")).ToHaveTextAsync("True");
        await Expect(Page.Locator("#view")).ToHaveTextAsync("2025-03-12 05:45|2025-03-12 18:15|60");

        await Page.Locator("#btn-scroll-alloc").ClickAsync();
        await Expect(Page.Locator("#api")).ToHaveTextAsync("True");
        await Expect(Bar("a5")).ToBeVisibleAsync();

        // the range is in the past: there is no today to go to
        await Page.Locator("#btn-today").ClickAsync();
        await Expect(Page.Locator("#api")).ToHaveTextAsync("False");
    }

    // ---------------------------------------------------------------- resource column

    [TestMethod]
    public async Task ResourceColumn_TheDividerResizesItFromTheKeyboard_AndReportsTheWidth()
    {
        await OpenMainAsync();
        var a1 = (await Bar("a1").BoundingBoxAsync())!.X;

        await Splitter.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(Splitter).ToHaveAttributeAsync("aria-valuenow", "160");
        await Expect(Page.Locator("#axis-width")).ToHaveTextAsync("160");
        await WaitForCloseToAsync(async () => (await BoxAsync(Bar("a1"))).X, a1 + 10);

        await Page.Keyboard.PressAsync("Shift+ArrowRight");
        await Expect(Splitter).ToHaveAttributeAsync("aria-valuenow", "210");

        await Page.Keyboard.PressAsync("Home");
        await Expect(Splitter).ToHaveAttributeAsync("aria-valuenow", "80");
        await Expect(Page.Locator("#axis-width")).ToHaveTextAsync("80");

        await Page.Keyboard.PressAsync("ArrowLeft");
        await NextFramesAsync();
        await Expect(Splitter).ToHaveAttributeAsync("aria-valuenow", "80");

        // the keys of the divider are its own: the viewport's focus does not move
        await Expect(Splitter).ToBeFocusedAsync();
        await Expect(LiveRegion).ToHaveTextAsync("");
    }

    [TestMethod]
    public async Task ResourceColumn_DraggingTheDivider_ResizesIt_AndReportsTheWidthOnRelease()
    {
        await OpenMainAsync();

        var start = await CenterAsync(Splitter);
        await Page.Mouse.MoveAsync(start.X, start.Y);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync(start.X + 60, start.Y, new() { Steps = 6 });

        await Expect(Splitter).ToHaveAttributeAsync("aria-valuenow", "210");
        await Expect(Page.Locator("#axis-width")).ToHaveTextAsync("");

        await Page.Mouse.UpAsync();
        await Expect(Page.Locator("#axis-width")).ToHaveTextAsync("210");
        // the content follows: the view keeps its scale on a narrower pane
        await Expect(Page.Locator("#view")).ToHaveTextAsync("2025-03-10 00:00|2025-03-10 11:30|60");
    }

    // ---------------------------------------------------------------- accessibility

    [TestMethod]
    public async Task Axe_EachSection_HasNoWcagAOrAAViolation()
    {
        await OpenMainAsync();
        await AssertNoAxeViolationsAsync("#basic");

        // and with a selection and a keyboard focus on a bar
        await ClickBarAsync("a1");
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("a1");
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(LiveRegion).Not.ToHaveTextAsync("");
        await AssertNoAxeViolationsAsync("#basic");
    }
}
