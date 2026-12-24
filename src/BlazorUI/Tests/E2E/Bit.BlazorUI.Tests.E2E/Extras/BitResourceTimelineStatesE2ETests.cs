using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of BitResourceTimeline around its everyday use, in a real browser: nested resource groups expanded and
/// collapsed through the buttons of the ResourceTemplate, the TopStartContent, the TooltipTemplate, the disabled state and
/// its switch at runtime, localized strings and the loading overlay, the public CSS variables and a change of them while
/// the page runs, an explicit and an inherited right-to-left direction, the canvas, SVG and HTML renderers switched at
/// runtime, the Config replaced, taken away and streamed in batches, a template added and taken away, the component
/// unmounted and mounted again, the windowed loading, the names and axis labels at the edges of the axes, the prerendered
/// HTML and an axe scan of every section.
/// </summary>
[TestClass]
[E2ERetry]
public class BitResourceTimelineStatesE2ETests : BitResourceTimelineE2ETestBase
{
    private const string StatesPage = "/e2e/resource-timeline/states";

    private ILocator Timeline(string id) => Page.Locator($"#{id}");

    private static ILocator LiveRegionOf(ILocator timeline) => timeline.Locator(".bit-rtm-lvr");

    private async Task OpenStatesAsync()
    {
        await OpenAsync(StatesPage);
        await Expect(BarOf(Timeline("rtg"), "a1")).ToBeAttachedAsync();
        await WaitForLoadedAsync(Page.Locator(".bit-rtm"));
    }

    // ---------------------------------------------------------------- lifecycle

    [TestMethod]
    public async Task Prerender_TheServerHtml_HoldsTheCornerContentAndTheDisabledState()
    {
        var response = await Page.APIRequest.GetAsync($"{BaseUrl}{StatesPage}");
        var html = await response.TextAsync();

        Assert.IsTrue(response.Ok);
        StringAssert.Contains(html, "<span id=\"rtg-corner\">Crew</span>");
        StringAssert.Contains(html, "id=\"rtd\" class=\"bit-rtm bit-dis\"");
        StringAssert.Contains(html, "aria-disabled=\"true\"");
        StringAssert.Contains(html, "id=\"rtr\" class=\"bit-rtm bit-rtl\"");
        StringAssert.Contains(html, "aria-label=\"Ressourcenplan\"");

        await OpenStatesAsync();
        await Expect(Page.Locator("#rtg-corner")).ToHaveTextAsync("Crew");
    }

    // ---------------------------------------------------------------- groups and templates

    [TestMethod]
    public async Task Groups_TheResourceTemplateRendersEachVisibleRow_WithAButtonForEachGroup()
    {
        await OpenStatesAsync();
        var rtg = Timeline("rtg");

        // Team B starts collapsed, so Carol is not a row
        await Expect(rtg.Locator(".e2e-res")).ToHaveTextAsync(["Team A0", "Alice1", "Bob1", "Team B0"]);
        await Expect(rtg.Locator(".bit-rtm-rrw").Nth(1)).ToHaveCSSAsync("padding-left", "24px");

        var toggles = rtg.Locator(".bit-rtm-tgl");
        await Expect(toggles).ToHaveCountAsync(2);
        await Expect(toggles.Nth(0)).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(toggles.Nth(0)).ToHaveAttributeAsync("aria-label", "Collapse Team A");
        await Expect(toggles.Nth(1)).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(toggles.Nth(1)).ToHaveAttributeAsync("aria-label", "Expand Team B");
        await Expect(toggles.Nth(0)).ToHaveAttributeAsync("type", "button");

        // the bars of the visible rows, a group's own included, but none of a collapsed group
        await Expect(BarOf(rtg, "g1-own")).ToBeVisibleAsync();
        await Expect(BarOf(rtg, "a3")).ToBeVisibleAsync();
        await Expect(BarOf(rtg, "a4")).ToHaveCountAsync(0);

        // each template row sits on the row of its bars
        var alice = await BoxAsync(rtg.Locator(".bit-rtm-rrw").Nth(1));
        var a1 = await BoxAsync(BarOf(rtg, "a1"));
        Assert.IsTrue(a1.Y >= alice.Y && a1.Y + a1.Height <= alice.Y + alice.Height, $"a1 ({a1.Y}) is drawn on Alice's row ({alice.Y}-{alice.Y + alice.Height}).");

        // the corner holds the TopStartContent, the size of the two axes
        var corner = rtg.Locator(".bit-rtm-cnr");
        await Expect(corner).ToContainTextAsync("Crew");
        var cornerBox = await BoxAsync(corner);
        Assert.AreEqual(AxisWidth, cornerBox.Width, 1);
        Assert.AreEqual(AxisHeight, cornerBox.Height, 1);
    }

    [TestMethod]
    public async Task Groups_TheButtonsExpandAndCollapseAGroup_ByPointerAndKeyboard()
    {
        await OpenStatesAsync();
        var rtg = Timeline("rtg");
        var toggles = rtg.Locator(".bit-rtm-tgl");

        await toggles.Nth(1).ClickAsync();
        await Expect(toggles.Nth(1)).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(toggles.Nth(1)).ToHaveAttributeAsync("aria-label", "Collapse Team B");
        await Expect(rtg.Locator(".e2e-res")).ToHaveTextAsync(["Team A0", "Alice1", "Bob1", "Team B0", "Carol1"]);
        await Expect(BarOf(rtg, "a4")).ToBeVisibleAsync();
        await Expect(LiveRegionOf(rtg)).ToHaveTextAsync(new Regex("^Expanded group ?$"));

        await toggles.Nth(0).ClickAsync();
        await Expect(rtg.Locator(".e2e-res")).ToHaveTextAsync(["Team A0", "Team B0", "Carol1"]);
        await Expect(BarOf(rtg, "a1")).ToHaveCountAsync(0);
        await Expect(BarOf(rtg, "g1-own")).ToBeVisibleAsync();
        await Expect(LiveRegionOf(rtg)).ToHaveTextAsync(new Regex("^Collapsed group ?$"));

        // the button is a native one: Enter and Space press it
        await toggles.Nth(0).FocusAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(toggles.Nth(0)).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(BarOf(rtg, "a1")).ToBeVisibleAsync();
        await Page.Keyboard.PressAsync(" ");
        await Expect(toggles.Nth(0)).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [TestMethod]
    public async Task TooltipTemplate_HoveringABar_RendersTheTemplate_InsteadOfTheBuiltInTooltip()
    {
        await OpenStatesAsync();
        var rtt = Timeline("rtt");
        await rtt.ScrollIntoViewIfNeededAsync();

        var bar = await CenterAsync(BarOf(rtt, "a2"));
        await Page.Mouse.MoveAsync(bar.X - 10, bar.Y);
        await Page.Mouse.MoveAsync(bar.X, bar.Y, new() { Steps = 3 });

        var overlay = rtt.Locator(".bit-rtm-tov");
        await Expect(overlay).ToBeVisibleAsync();
        await Expect(overlay.Locator(".e2e-tip")).ToHaveTextAsync("a2: Review");
        await Expect(Page.Locator("body > .bit-rtm-ttp")).ToBeHiddenAsync();

        // placed beside the pointer, within the timeline's viewport
        var box = await BoxAsync(overlay);
        var root = await BoxAsync(rtt);
        Assert.IsTrue(box.X >= root.X && box.X + box.Width <= root.X + root.Width, "The tooltip stays within the timeline.");

        var empty = await ContentPointAsync(rtt, 10, 2);
        await Page.Mouse.MoveAsync(empty.X, empty.Y, new() { Steps = 3 });
        await Expect(overlay).ToHaveCountAsync(0);
    }

    // ---------------------------------------------------------------- disabled

    [TestMethod]
    public async Task Disabled_TheTimelineSaysSo_AndTakesNoClickSelectionOrFocusMove()
    {
        await OpenStatesAsync();
        var rtd = Timeline("rtd");
        await rtd.ScrollIntoViewIfNeededAsync();
        var viewport = rtd.Locator(".bit-rtm-vpt");

        await Expect(rtd).ToHaveClassAsync(HasClass("bit-dis"));
        await Expect(viewport).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(viewport).ToHaveAttributeAsync("aria-keyshortcuts", "PageUp PageDown");
        await Expect(rtd.Locator(".bit-rtm-spl")).ToHaveAttributeAsync("tabindex", "-1");
        await Expect(rtd.Locator(".bit-rtm-spl")).ToHaveAttributeAsync("aria-disabled", "true");
        var toggle = rtd.Locator(".bit-rtm-tgl").First;
        await Expect(toggle).ToBeDisabledAsync();
        await Expect(toggle).ToHaveAttributeAsync("aria-disabled", "true");

        // a click reports nothing and selects nothing
        var a1 = await CenterAsync(BarOf(rtd, "a1"));
        await Page.Mouse.ClickAsync(a1.X, a1.Y);
        await NextFramesAsync();
        await Expect(Page.Locator("#rtd-clicks")).ToHaveTextAsync("0");
        await Expect(Page.Locator("#rtd-sel")).ToHaveTextAsync("");
        await Expect(viewport).Not.ToHaveAttributeAsync("data-bit-esc", "claim");

        // the keyboard moves no focus over the bars and selects nothing (an arrow is left to the browser, which would
        // scroll the viewport natively: the rows fit, so ArrowDown has nothing to scroll here)
        await viewport.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowDown");
        await Page.Keyboard.PressAsync("Enter");
        await NextFramesAsync();
        await Expect(LiveRegionOf(rtd)).ToHaveTextAsync("");
        await Expect(Page.Locator("#rtd-sel")).ToHaveTextAsync("");

        // but it still pages: 90% of the 750 pixels of content, eleven and a quarter hours on
        await Expect(Page.Locator("#rtd-view")).ToHaveTextAsync("2025-03-10 00:00");
        await Page.Keyboard.PressAsync("PageDown");
        await Expect(Page.Locator("#rtd-view")).ToHaveTextAsync("2025-03-10 11:15");
    }

    [TestMethod]
    public async Task Disabled_SwitchedAtRuntime_TheTimelineWorksAgain_AndGivesUpItsEscapeWhenDisabledOnceMore()
    {
        await OpenStatesAsync();
        var rtd = Timeline("rtd");
        var viewport = rtd.Locator(".bit-rtm-vpt");

        await Page.Locator("#btn-toggle-disabled").ClickAsync();
        await Expect(rtd).Not.ToHaveClassAsync(HasClass("bit-dis"));
        await Expect(viewport).Not.ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(viewport).ToHaveAttributeAsync("aria-keyshortcuts", "ArrowLeft ArrowRight ArrowUp ArrowDown Home End PageUp PageDown Enter Escape");
        await Expect(rtd.Locator(".bit-rtm-spl")).ToHaveAttributeAsync("tabindex", "0");
        await Expect(rtd.Locator(".bit-rtm-tgl").First).ToBeEnabledAsync();

        await rtd.ScrollIntoViewIfNeededAsync();
        var a1 = await CenterAsync(BarOf(rtd, "a1"));
        await Page.Mouse.ClickAsync(a1.X, a1.Y);
        await Expect(Page.Locator("#rtd-sel")).ToHaveTextAsync("a1");
        await Expect(Page.Locator("#rtd-clicks")).ToHaveTextAsync("1");
        await Expect(viewport).ToHaveAttributeAsync("data-bit-esc", "claim");

        // disabled again: an Escape there would do nothing, so it is no longer claimed
        await Page.Locator("#btn-toggle-disabled").ClickAsync();
        await Expect(rtd).ToHaveClassAsync(HasClass("bit-dis"));
        await Expect(viewport).Not.ToHaveAttributeAsync("data-bit-esc", "claim");
        await Expect(rtd.Locator(".bit-rtm-tgl").First).ToBeDisabledAsync();
    }

    // ---------------------------------------------------------------- strings and loading

    [TestMethod]
    public async Task Strings_NameTheTimelineItsControlsAndEverythingItAnnounces()
    {
        await OpenStatesAsync();
        var rts = Timeline("rts");
        await Expect(BarOf(rts, "a1")).ToBeAttachedAsync();
        var viewport = rts.Locator(".bit-rtm-vpt");

        await Expect(viewport).ToHaveAttributeAsync("aria-label", "Ressourcenplan");
        await Expect(viewport).ToHaveAttributeAsync("aria-roledescription", "Zeitplan");
        await Expect(rts.Locator(".bit-rtm-spl")).ToHaveAttributeAsync("aria-label", "Ressourcenspalte ändern");
        await Expect(rts.Locator(".bit-rtm-tgl")).ToHaveCountAsync(2);
        await Expect(rts.Locator(".bit-rtm-tgl").Nth(0)).ToHaveAttributeAsync("aria-label", "Team A zuklappen");
        await Expect(rts.Locator(".bit-rtm-tgl").Nth(1)).ToHaveAttributeAsync("aria-label", "Team B aufklappen");

        await viewport.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowUp");
        await Expect(LiveRegionOf(rts)).ToHaveTextAsync(new Regex("^Team A: leer ?$"));
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(LiveRegionOf(rts)).ToHaveTextAsync(new Regex("^Alice – Entwurf ?$"));
        await Page.Keyboard.PressAsync("Enter");
        await Expect(LiveRegionOf(rts)).ToHaveTextAsync(new Regex(@"^Alice – Entwurf \(ausgewählt\) ?$"));
        await Page.Keyboard.PressAsync("Escape");
        await Expect(LiveRegionOf(rts)).ToHaveTextAsync(new Regex("^Auswahl aufgehoben ?$"));

        await rts.Locator(".bit-rtm-tgl").Nth(1).ClickAsync();
        await Expect(LiveRegionOf(rts)).ToHaveTextAsync(new Regex("^Gruppe aufgeklappt ?$"));
        await Expect(rts.Locator(".bit-rtm-tgl").Nth(1)).ToHaveAttributeAsync("aria-label", "Team B zuklappen");
    }

    [TestMethod]
    public async Task Loading_ANewConfig_ShowsTheLoadingOverlayForItsMinimumDuration_InTheGivenLanguage()
    {
        await OpenStatesAsync();
        var rts = Timeline("rts");
        await Expect(BarOf(rts, "a1")).ToBeAttachedAsync();
        await Expect(rts.Locator(".bit-rtm-ldg")).ToHaveCountAsync(0);
        await Expect(rts).Not.ToHaveAttributeAsync("aria-busy", "true");

        await Page.Locator("#btn-strings-reload").ClickAsync();

        var overlay = rts.Locator(".bit-rtm-ldg");
        await Expect(overlay).ToBeVisibleAsync();
        await Expect(overlay).ToHaveAttributeAsync("role", "status");
        await Expect(overlay).ToHaveAttributeAsync("aria-live", "polite");
        await Expect(overlay.Locator(".bit-rtm-ldt")).ToHaveTextAsync("Wird geladen…");
        await Expect(overlay.Locator(".bit-rtm-spn")).ToBeVisibleAsync();
        await Expect(rts).ToHaveAttributeAsync("aria-busy", "true");

        // gone once the new data is drawn and the 1.5 seconds are over
        await Expect(overlay).ToHaveCountAsync(0);
        await Expect(rts).Not.ToHaveAttributeAsync("aria-busy", "true");
        await Expect(BarOf(rts, "a1")).ToBeVisibleAsync();
    }

    // ---------------------------------------------------------------- theme

    [TestMethod]
    public async Task Theme_ThePublicVariablesPaintTheBarsAndTheAxes_AndAChangeOfThemIsFollowed()
    {
        await OpenStatesAsync();
        var rtc = Timeline("rtc");
        await Expect(BarOf(rtc, "t1")).ToBeAttachedAsync();

        await Expect(BarOf(rtc, "t1")).ToHaveCSSAsync("background-color", "rgb(0, 128, 0)");
        // a bar's own Color wins over the variable
        await Expect(BarOf(rtc, "t2")).ToHaveCSSAsync("background-color", "rgb(255, 165, 0)");
        await Expect(rtc.Locator(".bit-rtm-cnr")).ToHaveCSSAsync("background-color", "rgb(240, 230, 140)");

        // the script watches the Style of the root, and draws again in the new colours
        await Page.Locator("#btn-theme-swap").ClickAsync();
        await Expect(BarOf(rtc, "t1")).ToHaveCSSAsync("background-color", "rgb(128, 0, 128)");
        await Expect(rtc.Locator(".bit-rtm-cnr")).ToHaveCSSAsync("background-color", "rgb(173, 216, 230)");
        await Expect(BarOf(rtc, "t2")).ToHaveCSSAsync("background-color", "rgb(255, 165, 0)");
    }

    // ---------------------------------------------------------------- direction

    [TestMethod]
    [DataRow("rtr", true)]
    [DataRow("rti", false)]
    public async Task Rtl_TheTemplatesReadRightToLeft_WhileTheAxesStayLeftToRight(string id, bool explicitDir)
    {
        await OpenStatesAsync();
        var timeline = Timeline(id);
        await timeline.ScrollIntoViewIfNeededAsync();
        await Expect(BarOf(timeline, "a1")).ToBeAttachedAsync();

        if (explicitDir)
        {
            await Expect(timeline).ToHaveAttributeAsync("dir", "rtl");
            await Expect(timeline).ToHaveClassAsync(HasClass("bit-rtl"));
        }
        else
        {
            Assert.IsNull(await timeline.GetAttributeAsync("dir"));
        }

        await Expect(timeline).ToHaveCSSAsync("direction", "rtl");
        await Expect(timeline.Locator(".bit-rtm-vpt")).ToHaveCSSAsync("direction", "ltr");
        await Expect(timeline.Locator(".bit-rtm-rct").First).ToHaveCSSAsync("direction", "rtl");

        // the resource column is on the left and the time runs to the right, as in a left-to-right page
        var root = await BoxAsync(timeline);
        var overlay = await BoxAsync(timeline.Locator(".bit-rtm-rov"));
        Assert.AreEqual(root.X, overlay.X, 1);
        var a1 = await BoxAsync(BarOf(timeline, "a1"));
        var a2 = await BoxAsync(BarOf(timeline, "a2"));
        Assert.AreEqual(root.X + AxisWidth + PixelsPerHour, a1.X, 1);
        Assert.IsTrue(a2.X > a1.X, "The later bar is to the right.");

        // and ArrowRight goes to the later bar
        await timeline.Locator(".bit-rtm-vpt").FocusAsync();
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(LiveRegionOf(timeline)).ToHaveTextAsync(new Regex("^Alice: Design, "));
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(LiveRegionOf(timeline)).ToHaveTextAsync(new Regex("^Alice: Review, "));
    }

    // ---------------------------------------------------------------- renderers

    [TestMethod]
    public async Task Renderers_TheCanvasSvgAndHtmlRenderers_DrawTheSameBars_AndEachSelectsByAClick()
    {
        await OpenStatesAsync();
        var rtv = Timeline("rtv");
        await rtv.ScrollIntoViewIfNeededAsync();

        // the canvas draws pixels: no element per bar, but a click still hits a1
        await Expect(rtv.Locator("canvas.bit-rtm-srf")).ToHaveCountAsync(1);
        await Expect(rtv.Locator("[data-bar-id]")).ToHaveCountAsync(0);
        var a1 = await ContentPointAsync(rtv, 2, 0);
        await WaitForCanvasBarAsync(a1, "Design");
        await Page.Mouse.ClickAsync(a1.X, a1.Y);
        await Expect(Page.Locator("#rtv-sel")).ToHaveTextAsync("a1");

        await Page.Locator("#btn-svg").ClickAsync();
        await Expect(rtv.Locator("svg.bit-rtm-srf")).ToHaveCountAsync(1);
        await Expect(rtv.Locator("canvas")).ToHaveCountAsync(0);
        await Expect(BarOf(rtv, "a3")).ToBeAttachedAsync();
        var root = await BoxAsync(rtv);
        await WaitForCloseToAsync(async () => (await BoxAsync(BarOf(rtv, "a1"))).X - root.X, AxisWidth + PixelsPerHour);
        await WaitForCloseToAsync(async () => (await BoxAsync(BarOf(rtv, "a1"))).Width, 2 * PixelsPerHour);
        var a3 = await CenterAsync(BarOf(rtv, "a3"));
        await Page.Mouse.ClickAsync(a3.X, a3.Y);
        await Expect(Page.Locator("#rtv-sel")).ToHaveTextAsync("a3");

        await Page.Locator("#btn-html").ClickAsync();
        await Expect(rtv.Locator("div.bit-rtm-srf")).ToHaveCountAsync(1);
        await Expect(rtv.Locator("svg.bit-rtm-srf")).ToHaveCountAsync(0);
        await Expect(BarOf(rtv, "a2")).ToBeVisibleAsync();
        var a2 = await CenterAsync(BarOf(rtv, "a2"));
        await Page.Mouse.ClickAsync(a2.X, a2.Y);
        await Expect(Page.Locator("#rtv-sel")).ToHaveTextAsync("a2");

        await Page.Locator("#btn-canvas").ClickAsync();
        await Expect(rtv.Locator("canvas.bit-rtm-srf")).ToHaveCountAsync(1);
        await Expect(rtv.Locator("[data-bar-id]")).ToHaveCountAsync(0);
    }

    /// <summary>
    /// Waits for a canvas timeline to have its allocations at a point. The canvas renders no element per bar, and its
    /// loading overlay says nothing about whether its own allocations arrived, so the only proof is the engine hit-testing
    /// the bar there: the pointer is moved onto the point until the built-in tooltip names the bar.
    /// </summary>
    private async Task WaitForCanvasBarAsync((float X, float Y) point, string label)
    {
        var tooltip = Page.Locator("body > .bit-rtm-ttp").Filter(new() { HasText = label });
        var watch = Stopwatch.StartNew();

        while (true)
        {
            await Page.Mouse.MoveAsync(point.X - 10, point.Y);
            await Page.Mouse.MoveAsync(point.X, point.Y, new() { Steps = 3 });

            try
            {
                await Expect(tooltip).ToBeVisibleAsync(new() { Timeout = 500 });
                return;
            }
            catch (PlaywrightException) when (watch.ElapsedMilliseconds < DefaultTimeout)
            {
                // not loaded yet: move off the point and onto it again, so the engine hit-tests it afresh
            }
        }
    }

    // ---------------------------------------------------------------- runtime

    [TestMethod]
    public async Task Runtime_ANewConfig_ReplacesTheRowsAndBars_StreamedInBatches()
    {
        await OpenStatesAsync();
        var rtx = Timeline("rtx");

        // three bars in batches of two
        await Expect(rtx.Locator("[data-bar-id]")).ToHaveCountAsync(3);
        await Expect(rtx.GetByText("Alice", new() { Exact = true })).ToBeVisibleAsync();

        await Page.Locator("#btn-swap-config").ClickAsync();
        await Expect(rtx.Locator("[data-bar-id]")).ToHaveCountAsync(5);
        await Expect(BarOf(rtx, "x5")).ToBeAttachedAsync();
        await Expect(BarOf(rtx, "a1")).ToHaveCountAsync(0);
        await Expect(rtx.GetByText("Eve", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(rtx.GetByText("Alice", new() { Exact = true })).ToHaveCountAsync(0);

        await Page.Locator("#btn-swap-config").ClickAsync();
        await Expect(BarOf(rtx, "a1")).ToBeAttachedAsync();
        await Expect(rtx.Locator("[data-bar-id]")).ToHaveCountAsync(3);

        // a Config taken away empties the timeline
        await Page.Locator("#btn-clear-config").ClickAsync();
        await Expect(rtx.Locator("[data-bar-id]")).ToHaveCountAsync(0);
        // (the renderer keeps the nodes it drew in a pool, hidden while unused)
        await Expect(rtx.GetByText("Alice", new() { Exact = true })).ToBeHiddenAsync();

        await Page.Locator("#btn-swap-config").ClickAsync();
        await Expect(BarOf(rtx, "a1")).ToBeAttachedAsync();
    }

    [TestMethod]
    public async Task Runtime_AResourceTemplateAddedAndTakenAway_TakesOverTheLabelsAndGivesThemBack()
    {
        await OpenStatesAsync();
        var rtx = Timeline("rtx");
        await Expect(rtx.GetByText("Alice", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(rtx.Locator(".bit-rtm-rov")).ToHaveCountAsync(0);

        await Page.Locator("#btn-toggle-template").ClickAsync();
        await Expect(rtx.Locator(".e2e-res")).ToHaveTextAsync(["Alice0", "Bob0", "Carol0"]);
        // the engine's own label is no longer drawn (its pooled node is hidden)
        await Expect(rtx.GetByText("Alice", new() { Exact = true })).ToBeHiddenAsync();

        await Page.Locator("#btn-toggle-template").ClickAsync();
        await Expect(rtx.Locator(".bit-rtm-rov")).ToHaveCountAsync(0);
        await Expect(rtx.GetByText("Alice", new() { Exact = true })).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task Runtime_UnmountingTheTimeline_TakesEverythingItAddedAway_AndAMountStartsItAgain()
    {
        await OpenStatesAsync();
        var rtx = Timeline("rtx");
        await rtx.ScrollIntoViewIfNeededAsync();

        // a hover puts the built-in tooltip on the body
        var bar = await CenterAsync(BarOf(rtx, "a1"));
        await Page.Mouse.MoveAsync(bar.X - 10, bar.Y);
        await Page.Mouse.MoveAsync(bar.X, bar.Y, new() { Steps = 3 });
        await Expect(Page.Locator("body > .bit-rtm-ttp")).ToBeVisibleAsync();

        await Page.Locator("#btn-toggle-mount").ClickAsync();
        await Expect(rtx).ToHaveCountAsync(0);
        await Expect(Page.Locator("#runtime .bit-rtm-lvr, #runtime .bit-rtm-spl")).ToHaveCountAsync(0);
        await Expect(Page.Locator("body > .bit-rtm-ttp")).ToHaveCountAsync(0);

        await Page.Locator("#btn-toggle-mount").ClickAsync();
        await Expect(BarOf(rtx, "a1")).ToBeVisibleAsync();
        await Expect(rtx.Locator(".bit-rtm-spl")).ToHaveCountAsync(1);
        await Expect(rtx.Locator(".bit-rtm-lvr")).ToHaveCountAsync(1);
    }

    // ---------------------------------------------------------------- windowed loading

    [TestMethod]
    public async Task Windowed_TheBarsOfTheVisibleWindowAreAskedFor_AndMoreAsTheViewMoves()
    {
        await OpenStatesAsync();
        var rtw = Timeline("rtw");

        await Expect(BarOf(rtw, "w-r1-20250301")).ToBeAttachedAsync();
        await Expect(BarOf(rtw, "w-r3-20250301")).ToBeAttachedAsync();
        await Expect(Page.Locator("#rtw-window")).ToHaveTextAsync(new Regex(@"^2025-03-01 00:00\|2025-03-0\d "));
        var requests = int.Parse(await Page.Locator("#rtw-requests").InnerTextAsync(), System.Globalization.CultureInfo.InvariantCulture);
        Assert.IsTrue(requests >= 1);

        await Page.Locator("#btn-rtw-pan").ClickAsync();
        await Expect(BarOf(rtw, "w-r2-20250321")).ToBeAttachedAsync();
        await Expect(Page.Locator("#rtw-window")).ToHaveTextAsync(new Regex(@"^2025-03-(19|2\d) "));
        await Expect(Page.Locator("#rtw-requests")).Not.ToHaveTextAsync(requests.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await Expect(BarOf(rtw, "w-r1-20250301")).ToHaveCountAsync(0);
    }

    // ---------------------------------------------------------------- edge labels

    [TestMethod]
    [DataRow("rte-html")]
    [DataRow("rte-svg")]
    public async Task EdgeLabels_TheNamesAndTheFirstAndLastAxisLabels_AreShownWholeInsideTheirAxis(string id)
    {
        await OpenStatesAsync();
        var timeline = Timeline(id);
        await timeline.ScrollIntoViewIfNeededAsync();
        var root = await BoxAsync(timeline);
        var axisStart = root.X + AxisWidth;

        // the long name ends in an ellipsis within the resource column, and is whole in the page; the short one is left alone
        await Expect(timeline.GetByText("Checkout and payment confirmation", new() { Exact = true })).ToHaveCountAsync(1);
        var drawn = id == "rte-svg"
            ? timeline.Locator("text", new() { HasTextRegex = new Regex("^Checkout.*…") })
            : timeline.GetByText("Checkout and payment confirmation", new() { Exact = true });
        if (id == "rte-html")
        {
            Assert.IsTrue(await drawn.EvaluateAsync<bool>("e => e.scrollWidth > e.clientWidth && getComputedStyle(e).textOverflow === 'ellipsis'"));
        }
        var name = await BoxAsync(drawn);
        Assert.IsTrue(name.X + name.Width <= axisStart, $"The name ends at {name.X + name.Width}, past the column's end at {axisStart}.");
        await Expect(timeline.GetByText("Search", new() { Exact = true })).ToBeVisibleAsync();

        // an hour of the first day is in the range: its title is the short date, and its first hour is moved inside
        foreach (var text in new[] { "Mar 9", "23" })
        {
            var first = await BoxAsync(timeline.GetByText(text, new() { Exact = true }).First);
            Assert.IsTrue(first.X >= axisStart, $"\"{text}\" starts at {first.X}, before the axis at {axisStart}.");
        }

        // at the end of the range the last hour, its midnight, is moved inside as well
        var viewport = timeline.Locator(".bit-rtm-vpt");
        await viewport.EvaluateAsync("e => { e.scrollLeft = e.scrollWidth; }");
        await Expect(timeline.GetByText("Mar 9", new() { Exact = true })).ToHaveCountAsync(0);
        var end = root.X + await viewport.EvaluateAsync<double>("e => e.clientWidth");
        await WaitForCloseToAsync(async () =>
        {
            var last = await BoxAsync(timeline.GetByText("00", new() { Exact = true }).Last);
            return Math.Max(0, last.X + last.Width - end) + Math.Max(0, end - 40 - last.X);
        }, 0);
    }

    [TestMethod]
    public async Task EdgeLabels_WithFontsAndSpacingOfThePage_AreMeasuredAsTheyAreDrawn()
    {
        await OpenStatesAsync();
        var timeline = Timeline("rte-page");
        await timeline.ScrollIntoViewIfNeededAsync();

        // the variable of the font is resolved in the page, so the name that fits in it is whole
        var name = timeline.GetByText("Quality control", new() { Exact = true });
        await Expect(name).ToHaveCSSAsync("font-family", "Arial");
        await Expect(name).ToHaveCSSAsync("letter-spacing", "normal");
        await Expect(name).ToHaveCSSAsync("text-transform", "none");
        Assert.IsTrue(await name.EvaluateAsync<bool>("e => e.scrollWidth <= e.clientWidth"), "A name that fits its column is cut off.");

        // the midnight the range starts at is labelled within the axis, clear of the label after it
        var root = await BoxAsync(timeline);
        var first = await BoxAsync(timeline.GetByText(new Regex(@"^12\sAM$")).First);
        var second = await BoxAsync(timeline.GetByText(new Regex(@"^2\sAM$")).First);
        Assert.IsTrue(first.X >= root.X + AxisWidth, $"The first label starts at {first.X}, before the axis at {root.X + AxisWidth}.");
        Assert.IsTrue(first.X + first.Width + 3 <= second.X, $"The first label ends at {first.X + first.Width}, too close to the next at {second.X}.");
    }

    // ---------------------------------------------------------------- accessibility

    [TestMethod]
    public async Task Axe_EachSection_HasNoWcagAOrAAViolation()
    {
        await OpenStatesAsync();
        await Expect(BarOf(Timeline("rts"), "a1")).ToBeAttachedAsync();
        await Expect(BarOf(Timeline("rtw"), "w-r1-20250301")).ToBeAttachedAsync();

        foreach (var section in new[] { "#groups", "#tooltip-template", "#disabled", "#strings", "#theme", "#rtl", "#renderers", "#runtime", "#windowed", "#edge-labels" })
        {
            await AssertNoAxeViolationsAsync(section);
        }
    }
}
