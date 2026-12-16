namespace Bit.BlazorUI.Tests.E2E.Layouts;

/// <summary>
/// BitContainer in a real browser against /e2e/container: the width it takes in a band narrower and wider than its 80rem
/// cap and how it centers itself there, the gutters stepping with the width of the window, MaxWidth (a length, rem and
/// none), NoGutter, the --bit-Container-* variables and the parameters winning over them, a nested container taking
/// none of the outer one's parameters, Element (a landmark, an inline tag, an empty value), AriaLabel, TabIndex and the
/// keyboard, Style / Class / HtmlAttributes, the BitParams cascade, RTL (inherited and explicit), a runtime change of its
/// parameters, Visibility, unmounting, prerendering and an axe-core scan of each section.
/// </summary>
[TestClass]
[E2ERetry]
public class BitContainerE2ETests : E2ETestBase
{
    private const string Route = "/e2e/container";
    private const double Tolerance = 1;

    // The default gutter at the 1280px wide window of the tests: spacing(4), from the md breakpoint on.
    private const string WideGutter = "32px";

    private ILocator Cnt(string id) => Page.Locator($"#{id}");

    [TestMethod]
    public async Task Prerender_TheContainersAreInTheServerRenderedHtml()
    {
        var response = await Page.APIRequest.GetAsync($"{BaseUrl}{Route}");
        var html = await response.TextAsync();

        Assert.IsTrue(response.Ok);
        StringAssert.Contains(html, "<div id=\"cnt-basic\" class=\"bit-cnt\">");
        StringAssert.Contains(html, "<main id=\"cnt-main\" aria-label=\"Main content\" style=\"--bit-cnt-max-width:600px\" class=\"bit-cnt\">");
        StringAssert.Contains(html, "<span id=\"cnt-span\" style=\"--bit-cnt-max-width:400px\" class=\"bit-cnt\">");
        StringAssert.Contains(html, "class=\"bit-cnt-ngt bit-cnt\"");
        StringAssert.Contains(html, "<span id=\"status\">Loading</span>");
    }

    [TestMethod]
    public async Task Basic_InABandNarrowerThanItsCap_TakesTheWholeBandWithItsGutters()
    {
        await OpenAsync(Route);

        var container = Cnt("cnt-basic");
        await Expect(container).ToHaveClassAsync(HasClass("bit-cnt"));
        await Expect(container).ToHaveCSSAsync("display", "block");
        await Expect(container).ToHaveCSSAsync("box-sizing", "border-box");
        await Expect(container).ToHaveCSSAsync("max-width", "1280px");
        await Expect(container).ToHaveCSSAsync("padding-left", WideGutter);
        await Expect(container).ToHaveCSSAsync("padding-right", WideGutter);
        await Expect(container).ToHaveCSSAsync("padding-top", "0px");
        await Expect(container).ToHaveCSSAsync("padding-bottom", "0px");

        var band = await BoxAsync("#basic-band");
        var box = await BoxAsync("#cnt-basic");
        var content = await BoxAsync("#cnt-basic-content");

        AssertClose(band.X, box.X, "the container starts where the band does");
        AssertClose(1000, box.W, "the container takes the whole band");
        AssertClose(box.X + 32, content.X, "the content starts after the gutter");
        AssertClose(1000 - 2 * 32, content.W, "the content is the band less two gutters");
    }

    [TestMethod]
    public async Task Basic_InABandWiderThan80Rem_IsCappedAt1280pxAndCentered()
    {
        await OpenAsync(Route);

        var band = await BoxAsync("#wide-band");
        var box = await BoxAsync("#cnt-wide");
        var content = await BoxAsync("#cnt-wide-content");

        AssertClose(1280, box.W, "the default cap is 80rem, gutters included");
        AssertClose(band.X + (1500 - 1280) / 2.0, box.X, "the room left over is split on both sides");
        AssertClose(1280 - 2 * 32, content.W, "the gutters are inside the cap");
    }

    [TestMethod]
    [DataRow(500, "16px")]
    [DataRow(700, "24px")]
    [DataRow(1000, "32px")]
    public async Task Gutters_StepWithTheWidthOfTheWindow(int viewportWidth, string gutter)
    {
        await OpenAsync(Route);

        await Page.SetViewportSizeAsync(viewportWidth, 720);

        await Expect(Cnt("cnt-basic")).ToHaveCSSAsync("padding-left", gutter);
        await Expect(Cnt("cnt-basic")).ToHaveCSSAsync("padding-inline-end", gutter);

        // A nested container steps with the window too, rather than with the outer one.
        await Expect(Cnt("cnt-inner")).ToHaveCSSAsync("padding-left", gutter);

        // NoGutter is no gutter at any width.
        await Expect(Cnt("cnt-ngt")).ToHaveCSSAsync("padding-left", "0px");
    }

    [TestMethod]
    public async Task MaxWidth_ACapOfItsOwn_CentersTheContainerInTheBand()
    {
        await OpenAsync(Route);

        var band = await BoxAsync("#mw-band");

        var px = await BoxAsync("#cnt-mw-600");
        AssertClose(600, px.W, "MaxWidth=600px");
        AssertClose(band.X + 200, px.X, "600px centered in 1000px");
        await Expect(Cnt("cnt-mw-600")).ToHaveCSSAsync("max-width", "600px");
        AssertClose(600 - 2 * 32, (await BoxAsync("#cnt-mw-600-content")).W, "the gutters are inside the cap");

        var rem = await BoxAsync("#cnt-mw-rem");
        AssertClose(400, rem.W, "MaxWidth=25rem");
        AssertClose(band.X + 300, rem.X, "400px centered in 1000px");

        // none: the whole of a band wider than the default cap.
        var wide = await BoxAsync("#mw-wide-band");
        var none = await BoxAsync("#cnt-mw-none");
        AssertClose(1500, none.W, "MaxWidth=none spans the band");
        AssertClose(wide.X, none.X, "and starts where it does");
        await Expect(Cnt("cnt-mw-none")).ToHaveCSSAsync("padding-left", WideGutter);
    }

    [TestMethod]
    public async Task NoGutter_TheContentSpansTheFullWidthOfTheContainer()
    {
        await OpenAsync(Route);

        var container = Cnt("cnt-ngt");
        await Expect(container).ToHaveClassAsync(HasClass("bit-cnt-ngt"));
        await Expect(container).ToHaveCSSAsync("padding-left", "0px");
        await Expect(container).ToHaveCSSAsync("padding-right", "0px");

        var box = await BoxAsync("#cnt-ngt");
        var content = await BoxAsync("#cnt-ngt-content");

        AssertClose(box.X, content.X, "no gutter before the content");
        AssertClose(box.W, content.W, "the content is as wide as the container");
    }

    [TestMethod]
    public async Task Variables_RestyleTheDefault_AndTheParametersWinOverThem()
    {
        await OpenAsync(Route);

        var band = await BoxAsync("#var-band");

        // The variables of an ancestor reach a container with no parameter of its own.
        var fromVars = Cnt("cnt-var");
        await Expect(fromVars).ToHaveCSSAsync("max-width", "500px");
        await Expect(fromVars).ToHaveCSSAsync("padding-left", "10px");
        await Expect(fromVars).ToHaveCSSAsync("padding-right", "10px");
        await Expect(fromVars).ToHaveCSSAsync("padding-top", "6px");
        await Expect(fromVars).ToHaveCSSAsync("padding-bottom", "6px");
        AssertClose(band.X + 250, (await BoxAsync("#cnt-var")).X, "500px centered in 1000px");

        // MaxWidth and NoGutter win over the variables; the block padding is no gutter, so it stays.
        var parameters = Cnt("cnt-var-param");
        await Expect(parameters).ToHaveCSSAsync("max-width", "300px");
        await Expect(parameters).ToHaveCSSAsync("padding-left", "0px");
        await Expect(parameters).ToHaveCSSAsync("padding-top", "6px");
        AssertClose(300, (await BoxAsync("#cnt-var-param")).W, "MaxWidth=300px");

        // A variable set on the container's own Style wins over the ancestor's.
        await Expect(Cnt("cnt-var-own")).ToHaveCSSAsync("padding-left", "40px");
        await Expect(Cnt("cnt-var-own")).ToHaveCSSAsync("max-width", "500px");
    }

    [TestMethod]
    public async Task Nested_AnInnerContainer_TakesNoneOfTheOuterOnesParameters()
    {
        await OpenAsync(Route);

        var outer = await BoxAsync("#cnt-outer");
        var inner = Cnt("cnt-inner");

        await Expect(Cnt("cnt-outer")).ToHaveCSSAsync("max-width", "700px");
        await Expect(Cnt("cnt-outer")).ToHaveCSSAsync("padding-left", "0px");

        // Neither the outer MaxWidth nor its NoGutter reaches the inner one.
        await Expect(inner).ToHaveCSSAsync("max-width", "1280px");
        await Expect(inner).ToHaveCSSAsync("padding-left", WideGutter);
        await Expect(inner).Not.ToHaveClassAsync(HasClass("bit-cnt-ngt"));

        var box = await BoxAsync("#cnt-inner");
        AssertClose(outer.X, box.X, "the inner container fills the outer one, which has no gutter");
        AssertClose(700, box.W, "the outer one is the room the inner one works from");
        AssertClose(box.X + 32, (await BoxAsync("#cnt-inner-content")).X, "the inner one adds its gutters again");
    }

    [TestMethod]
    public async Task Element_RendersTheTagItIsGiven_AndStaysACenteredBlock()
    {
        await OpenAsync(Route);

        Assert.AreEqual("MAIN", await Cnt("cnt-main").EvaluateAsync<string>("el => el.tagName"));
        await Expect(Page.GetByRole(AriaRole.Main, new() { Name = "Main content" })).ToHaveAttributeAsync("id", "cnt-main");

        // An inline tag is still a capped, centered block.
        var span = Cnt("cnt-span");
        Assert.AreEqual("SPAN", await span.EvaluateAsync<string>("el => el.tagName"));
        await Expect(span).ToHaveCSSAsync("display", "block");
        var band = await BoxAsync("#cnt-main");
        var spanBox = await BoxAsync("#cnt-span");
        AssertClose(400, spanBox.W, "MaxWidth=400px on a span");
        AssertClose((await Cnt("cnt-span").Locator("..").BoundingBoxAsync())!.X + 300, spanBox.X, "400px centered in 1000px");
        Assert.IsTrue(spanBox.Y >= band.Y + band.H - Tolerance, "the span container starts on a line of its own");

        // An empty Element falls back to a div.
        Assert.AreEqual("DIV", await Cnt("cnt-empty-element").EvaluateAsync<string>("el => el.tagName"));
    }

    [TestMethod]
    public async Task StyleClassAndHtmlAttributes_ReachTheRoot_AndTabIndexPutsItInTheTabOrder()
    {
        await OpenAsync(Route);

        var container = Cnt("cnt-attrs");
        Assert.AreEqual("SECTION", await container.EvaluateAsync<string>("el => el.tagName"));
        await Expect(container).ToHaveClassAsync(HasClass("bit-cnt"));
        await Expect(container).ToHaveClassAsync(HasClass("cnt-custom"));
        await Expect(container).ToHaveCSSAsync("background-color", "rgb(255, 250, 205)");
        await Expect(container).ToHaveCSSAsync("outline-color", "rgb(0, 128, 0)");
        await Expect(container).ToHaveAttributeAsync("data-test", "container");
        await Expect(container).ToHaveAttributeAsync("title", "A container");
        await Expect(container).ToHaveAttributeAsync("data-own", "yes");
        await Expect(container).ToHaveAttributeAsync("tabindex", "0");
        await Expect(Page.GetByRole(AriaRole.Region, new() { Name = "Focusable region" })).ToHaveAttributeAsync("id", "cnt-attrs");

        // The keyboard reaches it: Shift+Tab from the button after it lands on the container.
        await Page.Locator("#btn-after-attrs").FocusAsync();
        await Page.Keyboard.PressAsync("Shift+Tab");
        await Expect(container).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task Params_TheCascadeHandsDownItsDefaults_AndTheContainersOwnWin()
    {
        await OpenAsync(Route);

        var cascaded = Cnt("cnt-casc");
        Assert.AreEqual("SECTION", await cascaded.EvaluateAsync<string>("el => el.tagName"));
        await Expect(cascaded).ToHaveCSSAsync("max-width", "400px");
        await Expect(cascaded).ToHaveCSSAsync("padding-left", "0px");
        AssertClose(400, (await BoxAsync("#cnt-casc")).W, "the cascaded MaxWidth");

        var own = Cnt("cnt-casc-own");
        Assert.AreEqual("ARTICLE", await own.EvaluateAsync<string>("el => el.tagName"));
        await Expect(own).ToHaveCSSAsync("max-width", "800px");
        // What the container leaves unset still comes from the cascade.
        await Expect(own).ToHaveCSSAsync("padding-left", "0px");
    }

    [TestMethod]
    public async Task Rtl_AnInheritedDirection_StartsTheContentOnTheRight()
    {
        await OpenAsync(Route);

        var band = await BoxAsync("#rtl-band");
        var box = await BoxAsync("#cnt-rtl");
        var text = await BoxAsync("#cnt-rtl-text");

        AssertClose(band.X + 200, box.X, "still centered");
        AssertClose(box.X + box.W - 32, text.X + text.W, "the content starts after the gutter on the right");
        await Expect(Cnt("cnt-rtl")).ToHaveCSSAsync("direction", "rtl");
    }

    [TestMethod]
    public async Task Rtl_AnExplicitDir_TurnsTheContainerAroundInALeftToRightPage()
    {
        await OpenAsync(Route);

        var container = Cnt("cnt-rtl-dir");
        await Expect(container).ToHaveAttributeAsync("dir", "rtl");
        await Expect(container).ToHaveClassAsync(HasClass("bit-rtl"));
        await Expect(container).ToHaveCSSAsync("direction", "rtl");

        var band = await BoxAsync("#rtl-dir-band");
        var box = await BoxAsync("#cnt-rtl-dir");
        var text = await BoxAsync("#cnt-rtl-dir-text");

        AssertClose(band.X + 200, box.X, "still centered");
        AssertClose(box.X + box.W - 32, text.X + text.W, "the content starts after the gutter on the right");
    }

    [TestMethod]
    public async Task Runtime_ChangedParameters_ReRenderTheContainer_AndItHidesAndUnmountsCleanly()
    {
        await OpenAsync(Route);

        var container = Cnt("cnt-rerender");
        await Expect(container).ToHaveCSSAsync("max-width", "600px");
        await Expect(container).ToHaveCSSAsync("padding-left", WideGutter);

        await Page.ClickAsync("#btn-max-width");
        await Expect(Page.Locator("#rerender-max-width")).ToHaveTextAsync("800px");
        await Expect(container).ToHaveCSSAsync("max-width", "800px");
        AssertClose(800, (await BoxAsync("#cnt-rerender")).W, "the new MaxWidth");

        await Page.ClickAsync("#btn-no-gutter");
        await Expect(Page.Locator("#rerender-no-gutter")).ToHaveTextAsync("True");
        await Expect(container).ToHaveCSSAsync("padding-left", "0px");

        await Page.ClickAsync("#btn-no-gutter");
        await Expect(container).ToHaveCSSAsync("padding-left", WideGutter);
        await Expect(container).Not.ToHaveClassAsync(HasClass("bit-cnt-ngt"));

        // Collapsed takes it out of the layout, and the content after it moves up.
        // (Read against the section, since the page may scroll as it gets shorter.)
        var afterTop = (await BoxAsync("#after-rerender")).Y - (await BoxAsync("#rerender")).Y;
        await Page.ClickAsync("#btn-collapse");
        await Expect(container).ToBeHiddenAsync();
        await Expect(container).ToHaveCSSAsync("display", "none");
        var collapsedTop = (await BoxAsync("#after-rerender")).Y - (await BoxAsync("#rerender")).Y;
        Assert.IsTrue(collapsedTop < afterTop - 10, $"the next element moves up into the room: {afterTop} -> {collapsedTop}");
        await Page.ClickAsync("#btn-collapse");
        await Expect(container).ToBeVisibleAsync();

        await Page.ClickAsync("#btn-mount");
        await Expect(Page.Locator("#rerender-mounted")).ToHaveTextAsync("False");
        await Expect(container).ToHaveCountAsync(0);

        await Page.ClickAsync("#btn-mount");
        await Expect(container).ToHaveCSSAsync("max-width", "800px");

        Assert.IsFalse(await IsCircuitDeadAsync());
        await AssertNoServerErrorsAsync();
    }

    [TestMethod]
    [DataRow("basic")]
    [DataRow("max-width")]
    [DataRow("no-gutter")]
    [DataRow("variables")]
    [DataRow("nested")]
    [DataRow("element")]
    [DataRow("params")]
    [DataRow("rtl")]
    [DataRow("rerender")]
    public async Task Axe_EachSection_HasNoWcagAOrAAViolation(string section)
    {
        await OpenAsync(Route);

        await AssertNoAxeViolationsAsync($"#{section}");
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
