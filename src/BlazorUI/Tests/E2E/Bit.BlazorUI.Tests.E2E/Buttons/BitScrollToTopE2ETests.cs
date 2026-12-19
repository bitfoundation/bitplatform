namespace Bit.BlazorUI.Tests.E2E.Buttons;

/// <summary>
/// The end-to-end tests of BitScrollToTop against /e2e/scroll-to-top and /e2e/scroll-to-top/float: scrolling its scroller
/// back to the top by pointer and keyboard and moving the focus there (a pane it sits in, a pane ScrollTarget names, a
/// ScrollTarget that names nothing or is no selector, the page itself), the accessible name of an icon-only button, one
/// with a text and one with an AriaLabel, RevealOffset (hidden until the scroll is past it, kept while focused), Smooth
/// and reduced motion with ForceAnimation, the disabled contract, the colors and size of the real stylesheet with hover
/// and the focus ring, the public CSS variables, Style / Class / Styles / Classes / HtmlAttributes, the BitParams cascade,
/// RTL, Float / FloatAbsolute with FloatPosition and FloatOffset, the button working on a prerendered page before Blazor is
/// interactive, a runtime change of its parameters and a button mounted into a scrolled pane, and an axe-core scan of
/// each section.
/// </summary>
[TestClass]
[E2ERetry]
public class BitScrollToTopE2ETests : E2ETestBase
{
    private const string Route = "/e2e/scroll-to-top";
    private const string FloatRoute = "/e2e/scroll-to-top/float";
    private const double Tolerance = 1;

    private ILocator Stt(string id) => Page.Locator($"#{id}");

    private Task<string> Token(string token) => Page.ResolveColorAsync($"var(--bit-clr-{token})");

    // ---------- the scroll ----------

    [TestMethod]
    public async Task Basic_ClickingTheButton_ScrollsItsPaneToTheTopAndMovesTheFocusThere()
    {
        await OpenAsync(Route);

        var button = Stt("stt-basic");
        await Expect(button).ToHaveAttributeAsync("type", "button");
        await Expect(button).ToHaveClassAsync(HasClass("bit-stt"));
        await Expect(button).ToHaveAttributeAsync("data-bit-stt", "instant");

        Assert.IsTrue(await ScrollToBottomAsync("#basic-pane") > 500);

        await button.ClickAsync();

        await ExpectScrollTopAsync("#basic-pane", 0);
        var pane = Page.Locator("#basic-pane");
        await Expect(pane).ToBeFocusedAsync();
        // A tab stop only code can reach, and no ring, for as long as the pane holds the focus.
        await Expect(pane).ToHaveAttributeAsync("tabindex", "-1");
        await Expect(pane).ToHaveCSSAsync("outline-style", "none");

        // The next Tab carries on from the top of the pane, and the pane gets its own attributes back.
        await Page.Keyboard.PressAsync("Tab");
        await Expect(Page.Locator("#basic-first")).ToBeFocusedAsync();
        await Expect(pane).Not.ToHaveAttributeAsync("tabindex", new System.Text.RegularExpressions.Regex(".*"));
        Assert.AreEqual(string.Empty, await pane.EvaluateAsync<string>("el => el.style.outline"));
    }

    [TestMethod]
    [DataRow("Enter")]
    [DataRow(" ")]
    public async Task Keyboard_EnterOrSpaceOnTheFocusedButton_ScrollsToTheTop(string key)
    {
        await OpenAsync(Route);

        await ScrollToBottomAsync("#basic-pane");
        await Stt("stt-text").FocusAsync();
        await Expect(Stt("stt-text")).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync(key);

        await ExpectScrollTopAsync("#basic-pane", 0);
        await Expect(Page.Locator("#basic-pane")).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task Name_AnIconOnlyButton_IsNamedByBitStrings_ATextOrAnAriaLabelNamesTheOthers()
    {
        await OpenAsync(Route);

        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Scroll to top", Exact = true }).First).ToHaveAttributeAsync("id", "stt-basic");
        await Expect(Stt("stt-basic")).ToHaveClassAsync(HasClass("bit-stt-ion"));
        await Expect(Stt("stt-basic").Locator(".bit-stt-ico")).ToHaveClassAsync(HasClass("bit-icon--Up"));
        await Expect(Stt("stt-basic").Locator(".bit-stt-ico")).ToHaveAttributeAsync("aria-hidden", "true");

        // A text names the button itself: no aria-label, and no square.
        var text = Stt("stt-text");
        await Expect(text).Not.ToHaveAttributeAsync("aria-label", new System.Text.RegularExpressions.Regex(".*"));
        await Expect(text).Not.ToHaveClassAsync(HasClass("bit-stt-ion"));
        await Expect(text.Locator(".bit-stt-txt")).ToHaveTextAsync("Back to top");
        await Expect(text.Locator(".bit-stt-ico")).ToHaveClassAsync(HasClass("bit-icon--ChevronUp"));
        await Expect(Page.Locator("#basic").GetByRole(AriaRole.Button, new() { Name = "Back to top", Exact = true })).ToHaveAttributeAsync("id", "stt-text");

        // A text with no IconName draws no glyph.
        await Expect(Stt("stt-text-only").Locator(".bit-stt-ico")).ToHaveCountAsync(0);

        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Go up", Exact = true })).ToHaveAttributeAsync("id", "stt-aria");
    }

    [TestMethod]
    public async Task Window_WithNoScrollingBoxAroundIt_ScrollsThePageAndFocusesTheBody()
    {
        await OpenAsync(Route);

        await Page.EvaluateAsync("() => window.scrollTo(0, document.documentElement.scrollHeight)");
        await Page.WaitForFunctionAsync("() => window.scrollY > 1000");

        await Stt("stt-window").ClickAsync();

        await Page.WaitForFunctionAsync("() => window.scrollY === 0");
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => document.activeElement === document.body"));

        // The next Tab reaches the first control at the top of the page, and the body gives its tab stop back. Firefox
        // makes every scroll container a tab stop, so there the pane the control sits in comes first.
        await Page.Keyboard.PressAsync("Tab");
        if (IsFirefox)
        {
            await Expect(Page.Locator("#basic-pane")).ToBeFocusedAsync();
            await Page.Keyboard.PressAsync("Tab");
        }
        await Expect(Page.Locator("#basic-first")).ToBeFocusedAsync();
        Assert.IsFalse(await Page.EvaluateAsync<bool>("() => document.body.hasAttribute('tabindex')"));
    }

    [TestMethod]
    public async Task ScrollTarget_NamingAPaneTheButtonIsNotIn_ScrollsThatPane_AndLeavesAFocusablePaneAsItIs()
    {
        await OpenAsync(Route);

        var button = Stt("stt-target");
        await Expect(button).ToBeHiddenAsync();

        await Page.Locator("#target-pane").EvaluateAsync("el => el.scrollTop = 500");
        await Expect(button).ToHaveAttributeAsync("data-bit-stt-shown", "");
        await Expect(button).ToBeVisibleAsync();

        // FloatAbsolute pins it to the bottom-end corner of its positioned parent, over the pane.
        await Expect(button).ToHaveCSSAsync("position", "absolute");
        await SettledAsync("#stt-target");
        var wrap = await BoxAsync("#target-wrap");
        var box = await BoxAsync("#stt-target");
        AssertClose(wrap.X + wrap.W - 16, box.X + box.W, "16px from the end");
        AssertClose(wrap.Y + wrap.H - 16, box.Y + box.H, "16px from the bottom");

        await button.ClickAsync();

        await ExpectScrollTopAsync("#target-pane", 0);
        var pane = Page.Locator("#target-pane");
        await Expect(pane).ToBeFocusedAsync();
        // The pane is focusable of its own, so its tabindex and its ring are left alone.
        await Expect(pane).ToHaveAttributeAsync("tabindex", "0");
        Assert.AreEqual(string.Empty, await pane.EvaluateAsync<string>("el => el.style.outline"));

        // Back at the top, the button hides again.
        await Expect(button).ToBeHiddenAsync();
    }

    [TestMethod]
    [DataRow("stt-missing-target")]
    [DataRow("stt-invalid-target")]
    public async Task ScrollTarget_ThatNamesNothingOrIsNoSelector_FallsBackToThePaneAroundTheButton(string id)
    {
        await OpenAsync(Route);

        await ScrollToBottomAsync("#fallback-pane");

        await Stt(id).ClickAsync();

        await ExpectScrollTopAsync("#fallback-pane", 0);
        await Expect(Page.Locator("#fallback-pane")).ToBeFocusedAsync();
    }

    // ---------- reveal ----------

    [TestMethod]
    public async Task RevealOffset_HidesTheButtonUntilThePaneHasScrolledPastIt()
    {
        await OpenAsync(Route);

        var button = Stt("stt-reveal");
        await Expect(button).ToHaveClassAsync(HasClass("bit-stt-rvl"));
        await Expect(button).ToBeHiddenAsync();
        await Expect(button).ToHaveCSSAsync("visibility", "hidden");
        await Expect(button).ToHaveCSSAsync("opacity", "0");

        await Page.Locator("#reveal-pane").EvaluateAsync("el => el.scrollTop = 100");
        await NextFramesAsync();
        await Expect(button).Not.ToHaveAttributeAsync("data-bit-stt-shown", new System.Text.RegularExpressions.Regex(".*"));

        await Page.Locator("#reveal-pane").EvaluateAsync("el => el.scrollTop = 200");
        await Expect(button).ToHaveAttributeAsync("data-bit-stt-shown", "");
        await Expect(button).ToHaveCSSAsync("visibility", "visible");
        await Expect(button).ToHaveCSSAsync("opacity", "1");

        await Page.Locator("#reveal-pane").EvaluateAsync("el => el.scrollTop = 0");
        await Expect(button).ToBeHiddenAsync();
    }

    [TestMethod]
    public async Task RevealOffset_AFocusedButton_StaysRevealedUntilItLetsGoOfTheFocus()
    {
        await OpenAsync(Route);

        var button = Stt("stt-reveal");
        await Page.Locator("#reveal-pane").EvaluateAsync("el => el.scrollTop = 300");
        await Expect(button).ToBeVisibleAsync();

        await button.FocusAsync();
        await Page.Locator("#reveal-pane").EvaluateAsync("el => el.scrollTop = 0");
        await NextFramesAsync();
        await Expect(button).ToHaveAttributeAsync("data-bit-stt-shown", "");
        await Expect(button).ToBeFocusedAsync();

        await button.EvaluateAsync("el => el.blur()");
        await Expect(button).ToBeHiddenAsync();
    }

    [TestMethod]
    public async Task RevealOffset_OnThePage_ShowsTheButtonOnceTheWindowHasScrolled()
    {
        await OpenAsync(Route);

        var button = Stt("stt-window-reveal");
        await Expect(button).Not.ToHaveAttributeAsync("data-bit-stt-shown", new System.Text.RegularExpressions.Regex(".*"));

        await Page.EvaluateAsync("() => window.scrollTo(0, document.documentElement.scrollHeight)");
        await Expect(button).ToHaveAttributeAsync("data-bit-stt-shown", "");
        await Expect(button).ToBeVisibleAsync();

        await button.ClickAsync();
        await Page.WaitForFunctionAsync("() => window.scrollY === 0");
        await Expect(button).Not.ToHaveAttributeAsync("data-bit-stt-shown", new System.Text.RegularExpressions.Regex(".*"));
    }

    // ---------- motion ----------

    [TestMethod]
    public async Task Smooth_ByDefault_AsksForASmoothScroll_AndSmoothFalseForAnInstantOne()
    {
        await OpenAsync(Route);

        // The machine's own preference is not the subject here (Windows hands its animation setting to Chromium).
        await Page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.NoPreference });
        await RecordScrollBehaviorsAsync();

        await Expect(Stt("stt-smooth")).ToHaveAttributeAsync("data-bit-stt", "smooth");

        await ScrollToBottomAsync("#smooth-pane");
        var inFlight = await ClickAndReadScrollTopAsync("stt-smooth", "#smooth-pane");
        await ExpectScrollTopAsync("#smooth-pane", 0);
        Assert.AreEqual("smooth", await LastScrollBehaviorAsync());

        // Where the browser animates a smooth scroll at all, it has only just set off when the click returns.
        if (await BrowserAnimatesSmoothScrollsAsync())
        {
            Assert.IsTrue(inFlight > 0, "A smooth scroll has not arrived when the click returns.");
        }

        await ScrollToBottomAsync("#instant-pane");
        Assert.AreEqual(0, await ClickAndReadScrollTopAsync("stt-instant", "#instant-pane"), "An instant scroll is at the top when the click returns.");
        Assert.AreEqual("instant", await LastScrollBehaviorAsync());
    }

    [TestMethod]
    public async Task ReducedMotion_TurnsTheSmoothScrollInstant_UnlessForceAnimationIsSet()
    {
        await OpenAsync(Route);

        await Page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        await RecordScrollBehaviorsAsync();

        await ScrollToBottomAsync("#smooth-pane");
        Assert.AreEqual(0, await ClickAndReadScrollTopAsync("stt-smooth", "#smooth-pane"), "Less motion: the scroll jumps.");
        Assert.AreEqual("instant", await LastScrollBehaviorAsync());

        await Expect(Stt("stt-forced")).ToHaveClassAsync(HasClass("bit-fam"));
        await ScrollToBottomAsync("#forced-pane");
        var inFlight = await ClickAndReadScrollTopAsync("stt-forced", "#forced-pane");
        await ExpectScrollTopAsync("#forced-pane", 0);
        Assert.AreEqual("smooth", await LastScrollBehaviorAsync(), "ForceAnimation keeps the smooth scroll.");

        if (await BrowserAnimatesSmoothScrollsAsync())
        {
            Assert.IsTrue(inFlight > 0, "ForceAnimation's smooth scroll has not arrived when the click returns.");
        }
    }

    // ---------- disabled ----------

    [TestMethod]
    public async Task Disabled_ScrollsNothing_AndRunsNoHandlerOfThePage_WhateverDeliversTheClick()
    {
        await OpenAsync(Route);

        var button = Stt("stt-disabled");
        await Expect(button).ToBeDisabledAsync();
        await Expect(button).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(button).ToHaveClassAsync(HasClass("bit-dis"));

        var bottom = await ScrollToBottomAsync("#disabled-pane");

        await button.ClickAsync(new() { Force = true });
        // A screen reader activates what it announces with a click of its own, which a disabled button still receives.
        await button.DispatchEventAsync("click");
        await NextFramesAsync();

        Assert.AreEqual(bottom, await ScrollTopAsync("#disabled-pane"), 1);
        await Expect(Page.Locator("#disabled-page-clicks")).ToHaveTextAsync("0");
        await Expect(button).Not.ToBeFocusedAsync();
    }

    // ---------- look ----------

    [TestMethod]
    public async Task Look_AnIconOnlyButtonIsASquareOfTheControlHeight_PaintedInThePrimaryRole()
    {
        await OpenAsync(Route);

        var button = Stt("stt-look");
        var box = await BoxAsync("#stt-look");
        AssertClose(40, box.W, "the large control height, square");
        AssertClose(40, box.H, "the large control height");
        await Expect(button).ToHaveCSSAsync("background-color", await Token("pri"));
        await Expect(button).ToHaveCSSAsync("color", await Token("pri-text"));
        await Expect(button).ToHaveCSSAsync("cursor", "pointer");

        // A text button is as tall, and as wide as its text and its padding.
        var text = await BoxAsync("#stt-look-text");
        AssertClose(40, text.H, "the large control height");
        Assert.IsTrue(text.W > 60, $"a text button is wider than a square ({text.W})");
    }

    [TestMethod]
    public async Task Look_HoverAndTheKeyboardFocus_RepaintTheButtonAndRingIt()
    {
        await OpenAsync(Route);

        var button = Stt("stt-look");
        await Expect(button).ToHaveCSSAsync("box-shadow", "none");

        await button.HoverAsync();
        await Expect(button).ToHaveCSSAsync("background-color", await Token("pri-hover"));

        await Page.Mouse.MoveAsync(0, 0);
        await Expect(button).ToHaveCSSAsync("background-color", await Token("pri"));

        await Page.Locator("#stt-look-text").FocusAsync();
        await Page.Keyboard.PressAsync("Shift+Tab");
        await Expect(button).ToBeFocusedAsync();
        await Expect(button).Not.ToHaveCSSAsync("box-shadow", "none");
    }

    [TestMethod]
    public async Task Look_ThePublicVariablesAndTheDisabledState_RestyleTheButton()
    {
        await OpenAsync(Route);

        var vars = Stt("stt-look-vars");
        var box = await BoxAsync("#stt-look-vars");
        AssertClose(56, box.W, "--bit-ScrollToTop-size");
        AssertClose(56, box.H, "--bit-ScrollToTop-size");
        await Expect(vars).ToHaveCSSAsync("border-top-left-radius", "50%");
        await Expect(vars).ToHaveCSSAsync("background-color", "rgb(0, 100, 0)");
        await Expect(vars).ToHaveCSSAsync("color", "rgb(255, 255, 255)");

        var disabled = Stt("stt-look-disabled");
        await Expect(disabled).ToHaveCSSAsync("background-color", await Token("pri-dis"));
        await Expect(disabled).ToHaveCSSAsync("color", await Token("pri-dis-text"));
        await Expect(disabled).ToHaveCSSAsync("cursor", "default");

        // A disabled button ignores the hover.
        await disabled.HoverAsync(new() { Force = true });
        await NextFramesAsync();
        await Expect(disabled).ToHaveCSSAsync("background-color", await Token("pri-dis"));
    }

    [TestMethod]
    public async Task StyleClassStylesClassesAndHtmlAttributes_ReachTheirParts()
    {
        await OpenAsync(Route);

        var button = Stt("stt-look-classes");
        await Expect(button).ToHaveClassAsync(HasClass("stt-custom"));
        await Expect(button).ToHaveCSSAsync("outline-color", "rgb(0, 128, 0)");
        await Expect(button).ToHaveAttributeAsync("data-test", "scroll-to-top");
        await Expect(button).ToHaveAttributeAsync("title", "Back up");
        await Expect(button).ToHaveAttributeAsync("data-own", "yes");

        var icon = button.Locator(".bit-stt-ico");
        await Expect(icon).ToHaveClassAsync(HasClass("stt-icon-class"));
        await Expect(icon).ToHaveCSSAsync("color", "rgb(255, 0, 0)");
    }

    [TestMethod]
    public async Task Params_TheCascadeHandsDownItsDefaults_AndTheButtonsOwnWin()
    {
        await OpenAsync(Route);

        await Expect(Stt("stt-casc")).ToHaveAttributeAsync("data-bit-stt", "instant");
        await Expect(Stt("stt-casc").Locator(".bit-stt-ico")).ToHaveClassAsync(HasClass("bit-icon--DoubleChevronUp"));
        await Expect(Stt("stt-casc-own").Locator(".bit-stt-txt")).ToHaveTextAsync("Own");
        await Expect(Stt("stt-casc-own").Locator(".bit-stt-ico")).ToHaveClassAsync(HasClass("bit-icon--DoubleChevronUp"));

        await ScrollToBottomAsync("#params-pane");
        Assert.AreEqual(0, await ClickAndReadScrollTopAsync("stt-casc", "#params-pane"), "Smooth=false came from the cascade.");
    }

    [TestMethod]
    public async Task Rtl_InheritedOrExplicit_PutsTheIconOnTheRightOfTheText()
    {
        await OpenAsync(Route);

        foreach (var id in new[] { "stt-rtl", "stt-rtl-dir" })
        {
            await Expect(Stt(id)).ToHaveCSSAsync("direction", "rtl");
            var icon = await BoxAsync($"#{id} .bit-stt-ico");
            var text = await BoxAsync($"#{id} .bit-stt-txt");
            Assert.IsTrue(icon.X > text.X + text.W - Tolerance, $"{id}: the icon reads first, on the right");
        }

        await Expect(Stt("stt-rtl-dir")).ToHaveAttributeAsync("dir", "rtl");
    }

    // ---------- float ----------

    [TestMethod]
    public async Task Float_ByDefault_IsPinnedToTheBottomEndOfTheViewport_OnceThePageHasScrolled()
    {
        await OpenAsync(FloatRoute);

        var button = Stt("stt-float");
        await Expect(button).ToHaveClassAsync(HasClass("bit-stt-ffx"));
        await Expect(button).ToHaveClassAsync(HasClass("bit-stt-ben"));
        await Expect(button).ToBeHiddenAsync();

        await Page.EvaluateAsync("() => window.scrollTo(0, 1000)");
        await Expect(button).ToBeVisibleAsync();
        await Expect(button).ToHaveCSSAsync("position", "fixed");
        await Expect(button).Not.ToHaveCSSAsync("box-shadow", "none");

        var (width, height) = await ViewportAsync();
        await SettledAsync("#stt-float");
        var box = await BoxAsync("#stt-float");
        AssertClose(width - 16, box.X + box.W, "16px from the right of the viewport");
        AssertClose(height - 16, box.Y + box.H, "16px from the bottom of the viewport");

        await button.ClickAsync();
        await Page.WaitForFunctionAsync("() => window.scrollY === 0");
        await Expect(button).ToBeHiddenAsync();
    }

    [TestMethod]
    public async Task FloatOffset_ANumberIsPixels_AndACssLengthIsTakenAsItIs()
    {
        await OpenAsync(FloatRoute);

        await Page.EvaluateAsync("() => window.scrollTo(0, 1000)");

        var number = Stt("stt-float-offset");
        await Expect(number).ToBeVisibleAsync();
        await Expect(number).ToHaveAttributeAsync("style", new System.Text.RegularExpressions.Regex("--bit-stt-flo:40px"));
        await SettledAsync("#stt-float-offset");
        var topLeft = await BoxAsync("#stt-float-offset");
        AssertClose(40, topLeft.X, "FloatOffset=40, from the left");
        AssertClose(40, topLeft.Y, "FloatOffset=40, from the top");

        await Expect(Stt("stt-float-css")).ToBeVisibleAsync();
        var (width, _) = await ViewportAsync();
        await SettledAsync("#stt-float-css");
        var topRight = await BoxAsync("#stt-float-css");
        AssertClose(48, topRight.Y, "FloatOffset=3rem, from the top");
        AssertClose(width - 48, topRight.X + topRight.W, "FloatOffset=3rem, from the right");
    }

    [TestMethod]
    public async Task Float_InARightToLeftPage_PinsTheStartToTheRightAndTheEndToTheLeft()
    {
        await OpenAsync(FloatRoute);

        await Page.EvaluateAsync("() => window.scrollTo(0, 1000)");
        var (width, height) = await ViewportAsync();

        await Expect(Stt("stt-float-rtl")).ToBeVisibleAsync();
        await SettledAsync("#stt-float-rtl");
        var start = await BoxAsync("#stt-float-rtl");
        AssertClose(width - 16, start.X + start.W, "CenterStart of an inherited rtl is the right");
        AssertClose(height / 2.0, start.Y + start.H / 2, "centered vertically");

        await Expect(Stt("stt-float-dir")).ToBeVisibleAsync();
        await Expect(Stt("stt-float-dir")).ToHaveAttributeAsync("dir", "rtl");
        await SettledAsync("#stt-float-dir");
        var end = await BoxAsync("#stt-float-dir");
        AssertClose(16, end.X, "CenterEnd of an explicit rtl is the left");
        AssertClose(height / 2.0, end.Y + end.H / 2, "centered vertically");
    }

    // ---------- lifecycle ----------

    [TestMethod]
    public async Task Prerender_TheServerHtmlCarriesTheButtonsAndTheirMarkup()
    {
        var response = await Page.APIRequest.GetAsync($"{BaseUrl}{Route}");
        var html = await response.TextAsync();

        Assert.IsTrue(response.Ok);
        StringAssert.Contains(html, "<button id=\"stt-basic\" type=\"button\" data-bit-stt=\"instant\" aria-label=\"Scroll to top\" class=\"bit-stt-ion bit-stt\">");
        StringAssert.Contains(html, "data-bit-stt-offset=\"150\"");
        StringAssert.Contains(html, "data-bit-stt-target=\"#target-pane\"");
        StringAssert.Contains(html, "<span id=\"status\">Loading</span>");
    }

    [TestMethod]
    public async Task Prerender_BeforeBlazorIsInteractive_TheButtonAlreadyScrollsAndReveals()
    {
        // Blazor's own script is served empty: what works now is the markup and the library's script alone.
        await Page.RouteAsync("**/_framework/blazor.web.js", route => route.FulfillAsync(new() { Status = 200, ContentType = "text/javascript", Body = "" }));
        await OpenAsync(Route, "Loading");

        await ScrollToBottomAsync("#basic-pane");
        await Stt("stt-basic").ClickAsync();
        await ExpectScrollTopAsync("#basic-pane", 0);
        await Expect(Page.Locator("#basic-pane")).ToBeFocusedAsync();

        await Expect(Stt("stt-reveal")).ToBeHiddenAsync();
        await Page.Locator("#reveal-pane").EvaluateAsync("el => el.scrollTop = 300");
        await Expect(Stt("stt-reveal")).ToBeVisibleAsync();

        await Expect(Page.Locator("#status")).ToHaveTextAsync("Loading");
    }

    [TestMethod]
    public async Task Runtime_ChangedParameters_ReRenderTheButton()
    {
        await OpenAsync(Route);

        var button = Stt("stt-rerender");
        await Expect(button).ToHaveAttributeAsync("aria-label", "Scroll to top");
        await Expect(button).ToHaveClassAsync(HasClass("bit-stt-ion"));

        await Page.ClickAsync("#btn-text");
        await Expect(Page.Locator("#rerender-text")).ToHaveTextAsync("Up we go");
        await Expect(button.Locator(".bit-stt-txt")).ToHaveTextAsync("Up we go");
        await Expect(button).Not.ToHaveAttributeAsync("aria-label", new System.Text.RegularExpressions.Regex(".*"));
        await Expect(button).Not.ToHaveClassAsync(HasClass("bit-stt-ion"));

        // An offset given at runtime hides the button the scroll has not travelled past, and taking it away shows it.
        await Page.ClickAsync("#btn-reveal");
        await Expect(Page.Locator("#rerender-offset")).ToHaveTextAsync("5000");
        await Expect(button).ToHaveClassAsync(HasClass("bit-stt-rvl"));
        await Expect(button).ToBeHiddenAsync();

        await Page.ClickAsync("#btn-reveal");
        await Expect(button).Not.ToHaveClassAsync(HasClass("bit-stt-rvl"));
        await Expect(button).ToBeVisibleAsync();

        Assert.IsFalse(await IsCircuitDeadAsync());
        await AssertNoServerErrorsAsync();
    }

    [TestMethod]
    public async Task Mount_AButtonRenderedIntoAScrolledPane_IsRevealedAtOnceWithNoFade_AndUnmountsCleanly()
    {
        await OpenAsync(Route);

        await ScrollToBottomAsync("#rerender-pane");

        // What the button looks like on the first frame it is in the page.
        await Page.EvaluateAsync("""
            () => {
                window.__mounted = null;
                const observer = new MutationObserver(() => {
                    const button = document.getElementById('stt-mounted');
                    if (!button) return;
                    observer.disconnect();
                    requestAnimationFrame(() => {
                        window.__mounted = {
                            shown: button.hasAttribute('data-bit-stt-shown'),
                            opacity: getComputedStyle(button).opacity,
                            animations: button.getAnimations().length,
                        };
                    });
                });
                observer.observe(document.getElementById('rerender-pane'), { childList: true, subtree: true });
            }
            """);

        await Page.ClickAsync("#btn-mount");
        await Expect(Page.Locator("#rerender-mounted")).ToHaveTextAsync("True");
        await Page.WaitForFunctionAsync("() => window.__mounted !== null");

        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => window.__mounted.shown"), "revealed on its first frame");
        Assert.AreEqual("1", await Page.EvaluateAsync<string>("() => window.__mounted.opacity"), "with no fade in");
        Assert.AreEqual(0, await Page.EvaluateAsync<int>("() => window.__mounted.animations"), "and no transition running");

        await Page.ClickAsync("#btn-mount");
        await Expect(Stt("stt-mounted")).ToHaveCountAsync(0);

        Assert.IsFalse(await IsCircuitDeadAsync());
        await AssertNoServerErrorsAsync();
    }

    [TestMethod]
    [DataRow("basic")]
    [DataRow("target")]
    [DataRow("reveal")]
    [DataRow("smooth")]
    [DataRow("disabled")]
    [DataRow("look")]
    [DataRow("params")]
    [DataRow("rtl")]
    [DataRow("rerender")]
    [DataRow("window")]
    public async Task Axe_EachSection_HasNoWcagAOrAAViolation(string section)
    {
        await OpenAsync(Route);

        await AssertNoAxeViolationsAsync($"#{section}");
    }

    [TestMethod]
    public async Task Axe_TheFloatingButtons_RevealedOverThePage_HaveNoWcagAOrAAViolation()
    {
        await OpenAsync(FloatRoute);

        await Page.EvaluateAsync("() => window.scrollTo(0, 1000)");
        await Expect(Stt("stt-float")).ToBeVisibleAsync();

        await AssertNoAxeViolationsAsync("#float");
        await AssertNoAxeViolationsAsync("#float-rtl");
    }

    // ---------- helpers ----------

    // Records the behavior every scrollTo of the page asks for, which is what the button decides; whether the browser then
    // animates a smooth one is its own business (Chromium on Windows does not while the system's animations are off).
    private Task RecordScrollBehaviorsAsync()
    {
        return Page.EvaluateAsync("""
            () => {
                window.__scrollBehaviors = [];
                const record = original => function (...args) {
                    window.__scrollBehaviors.push(args[0] && typeof args[0] === 'object' ? String(args[0].behavior) : 'none');
                    return original.apply(this, args);
                };
                Element.prototype.scrollTo = record(Element.prototype.scrollTo);
                window.scrollTo = record(window.scrollTo);
            }
            """);
    }

    private Task<string> LastScrollBehaviorAsync() => Page.EvaluateAsync<string>("() => window.__scrollBehaviors.at(-1) ?? 'none'");

    // Whether a smooth scroll of this browser is still under way when the call that asked for it returns.
    private Task<bool> BrowserAnimatesSmoothScrollsAsync()
    {
        return Page.EvaluateAsync<bool>("""
            () => {
                const outer = document.createElement('div');
                outer.style.cssText = 'height: 50px; overflow: auto; position: absolute; left: -9999px;';
                outer.innerHTML = '<div style="height: 1000px"></div>';
                document.body.appendChild(outer);
                outer.scrollTop = 900;
                outer.scrollTo({ top: 0, behavior: 'smooth' });
                const animates = outer.scrollTop > 0;
                outer.remove();
                return animates;
            }
            """);
    }

    // Waits for the reveal of a button to have run: it fades and grows in, and a box read halfway is a scaled one.
    private Task SettledAsync(string selector)
    {
        return Page.WaitForFunctionAsync("s => { const el = document.querySelector(s); return !!el && el.getAnimations().length === 0 && getComputedStyle(el).opacity === '1'; }", selector);
    }

    private async Task<double> ScrollToBottomAsync(string selector)
    {
        return await Page.Locator(selector).EvaluateAsync<double>("el => { el.scrollTop = el.scrollHeight; return el.scrollTop; }");
    }

    private Task<double> ScrollTopAsync(string selector) => Page.Locator(selector).EvaluateAsync<double>("el => el.scrollTop");

    private Task ExpectScrollTopAsync(string selector, double expected)
    {
        return Page.WaitForFunctionAsync("([s, v]) => Math.abs(document.querySelector(s).scrollTop - v) < 1", new object[] { selector, expected });
    }

    // Clicks the button from a script and reads where its scroller is the moment the click returns: an instant scroll is
    // there already, a smooth one has only just set off.
    private Task<double> ClickAndReadScrollTopAsync(string buttonId, string scrollerSelector)
    {
        return Page.EvaluateAsync<double>("([b, s]) => { document.getElementById(b).click(); return document.querySelector(s).scrollTop; }",
                                          new object[] { buttonId, scrollerSelector });
    }

    private async Task<(double Width, double Height)> ViewportAsync()
    {
        var size = await Page.EvaluateAsync<double[]>("() => [document.documentElement.clientWidth, document.documentElement.clientHeight]");
        return (size[0], size[1]);
    }

    private async Task<Box> BoxAsync(string selector)
    {
        var box = await Page.Locator(selector).BoundingBoxAsync();
        Assert.IsNotNull(box, $"{selector} has no box");
        return new(box.X, box.Y, box.Width, box.Height);
    }

    private static void AssertClose(double expected, double actual, string what)
    {
        Assert.IsTrue(Math.Abs(expected - actual) <= Tolerance, $"{what}: expected {expected}, got {actual}");
    }

    private sealed record Box(double X, double Y, double W, double H);
}
