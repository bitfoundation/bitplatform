using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Utilities;

/// <summary>
/// BitEmbed in a real browser against /e2e/embed: the frame taking the width of its container and the height of its
/// aspect ratio (the default 16 / 9, AspectRatio, MaxWidth), the --bit-Embed-* variables and the parameters winning over
/// them, the private variables of an ancestor never reaching it, what the iframe is given (title, loading, allow,
/// allowfullscreen, referrerpolicy, sandbox - a sandboxed frame's document out of the page's reach), the click-to-load
/// placeholder (nothing requested before it is activated, by pointer, Enter or Space, the focus handed to the iframe
/// and on into its content, its name, its focus ring, Disabled), a new Src waiting for its own click, the unsafe
/// addresses that render nothing, the BitParams cascade, RTL, a lazy frame loaded only once it is scrolled to, a runtime
/// change of its parameters (a new address replacing the iframe without a history entry), unmounting, prerendering and
/// an axe-core scan of each section.
/// </summary>
[TestClass]
[E2ERetry]
public class BitEmbedE2ETests : E2ETestBase
{
    private const string Route = "/e2e/embed";
    private const double Tolerance = 1;

    private readonly ConcurrentQueue<string> _requests = new();

    private ILocator Emb(string id) => Page.Locator($"#{id}");

    private ILocator Frame(string id) => Page.Locator($"#{id} iframe");

    // Every address the pages of the test request, the iframes' navigations included.
    private void RecordRequests()
    {
        Page.Request += (_, request) => _requests.Enqueue(request.Url);
    }

    private bool Requested(string query) => _requests.Any(url => url.Contains($"embed-frame.html?{query}", StringComparison.Ordinal));

    [TestMethod]
    public async Task Prerender_TheServerHtmlCarriesTheFramesAndThePlaceholders()
    {
        var response = await Page.APIRequest.GetAsync($"{BaseUrl}{Route}");
        var html = await response.TextAsync();

        Assert.IsTrue(response.Ok);
        StringAssert.Contains(html, "src=\"samples/embed-frame.html?basic\" title=\"Sample page\" loading=\"eager\"");
        StringAssert.Contains(html, "<span class=\"bit-emb-lbl\"> Load Getting started video</span>");
        Assert.IsFalse(html.Contains("embed-frame.html?facade\"", StringComparison.Ordinal), "The placeholder's address is in no iframe.");
        Assert.IsFalse(html.Contains("javascript:", StringComparison.Ordinal), "An unsafe address is never rendered.");
        StringAssert.Contains(html, "<span id=\"status\">Loading</span>");
    }

    [TestMethod]
    public async Task Basic_TheFrameTakesTheWidthOfItsContainer_AndTheHeightOf16By9_AndTheIframeFillsIt()
    {
        await OpenAsync(Route);

        var root = Emb("emb-basic");
        await Expect(root).ToHaveClassAsync(HasClass("bit-emb"));
        await Expect(root).ToHaveCSSAsync("background-color", await Page.ResolveColorAsync("var(--bit-clr-bg-sec)"));

        var box = await BoxAsync("#emb-basic");
        AssertClose((await BoxAsync("#basic-band")).X, box.X, "it starts where its container does");
        AssertClose(640, box.W, "the width of its container");
        AssertClose(360, box.H, "16 / 9 of that width");

        var frame = Frame("emb-basic");
        await Expect(frame).ToHaveAttributeAsync("title", "Sample page");
        await Expect(frame).ToHaveAttributeAsync("loading", "eager");
        await Expect(frame).ToHaveAttributeAsync("src", "samples/embed-frame.html?basic");
        await Expect(frame).ToHaveCSSAsync("border-top-width", "0px");
        var frameBox = await BoxAsync("#emb-basic iframe");
        AssertClose(box.X, frameBox.X, "the iframe fills the frame");
        AssertClose(box.W, frameBox.W, "the iframe fills the frame");
        AssertClose(box.H, frameBox.H, "the iframe fills the frame");

        // The embedded page itself has loaded into it.
        await Expect(Page.FrameLocator("#emb-basic iframe").Locator("#inner")).ToHaveTextAsync("Inside the frame");
    }

    [TestMethod]
    public async Task AspectRatioAndMaxWidth_ShapeAndCapTheFrame()
    {
        await OpenAsync(Route);

        var fourByThree = await BoxAsync("#emb-4x3");
        AssertClose(640, fourByThree.W, "AspectRatio=4 / 3, full width");
        AssertClose(480, fourByThree.H, "AspectRatio=4 / 3");

        var square = await BoxAsync("#emb-square");
        AssertClose(300, square.W, "MaxWidth=300px");
        AssertClose(300, square.H, "AspectRatio=1");
        await Expect(Emb("emb-square")).ToHaveCSSAsync("max-width", "300px");
    }

    [TestMethod]
    public async Task Variables_RestyleTheDefault_TheParametersWinOverThem_AndAnAncestorsPrivateOnesNeverReachIt()
    {
        await OpenAsync(Route);

        var fromVars = await BoxAsync("#emb-var");
        AssertClose(400, fromVars.W, "--bit-Embed-max-width");
        AssertClose(200, fromVars.H, "--bit-Embed-aspect-ratio: 2 / 1");
        await Expect(Emb("emb-var")).ToHaveCSSAsync("border-top-left-radius", "12px");
        await Expect(Emb("emb-var")).ToHaveCSSAsync("background-color", "rgb(10, 20, 30)");
        await Expect(Emb("emb-var")).ToHaveCSSAsync("overflow", "hidden");

        var parameters = await BoxAsync("#emb-var-param");
        AssertClose(200, parameters.W, "MaxWidth wins");
        AssertClose(200, parameters.H, "AspectRatio wins");

        var shielded = await BoxAsync("#emb-private");
        AssertClose(640, shielded.W, "an ancestor's --bit-emb-mxw does not cap it");
        AssertClose(360, shielded.H, "an ancestor's --bit-emb-ar does not shape it");
    }

    [TestMethod]
    public async Task Frame_TheIframeIsGivenItsAttributes_AndTheRootItsStyleClassAndAttributes()
    {
        await OpenAsync(Route);

        var frame = Frame("emb-attrs");
        await Expect(frame).ToHaveAttributeAsync("allow", "autoplay; picture-in-picture");
        await Expect(frame).ToHaveAttributeAsync("allowfullscreen", "");
        await Expect(frame).ToHaveAttributeAsync("referrerpolicy", "no-referrer");
        await Expect(frame).ToHaveAttributeAsync("sandbox", "allow-scripts allow-same-origin");
        await Expect(frame).ToHaveClassAsync(HasClass("emb-frame-class"));
        await Expect(frame).ToHaveCSSAsync("opacity", "0.5");

        var root = Emb("emb-attrs");
        await Expect(root).ToHaveClassAsync(HasClass("emb-custom"));
        await Expect(root).ToHaveCSSAsync("outline-color", "rgb(0, 128, 0)");
        await Expect(root).ToHaveCSSAsync("margin-top", "4px");
        await Expect(root).ToHaveAttributeAsync("data-test", "embed");
        await Expect(root).ToHaveAttributeAsync("data-own", "yes");

        // A sandbox lifting allow-same-origin keeps the frame's document readable from the page; an empty one, which
        // applies every restriction, puts it in an origin of its own, out of the page's reach.
        await Expect(Page.FrameLocator("#emb-attrs iframe").Locator("#inner")).ToBeVisibleAsync();
        await Expect(Frame("emb-sandboxed")).ToHaveAttributeAsync("sandbox", "");
        await Page.WaitForFunctionAsync("() => document.querySelector('#emb-sandboxed iframe').contentWindow !== null");
        var errorsBeforeTheProbe = ConsoleErrors.Count;
        Assert.IsTrue(await Frame("emb-sandboxed").EvaluateAsync<bool>("el => el.contentDocument === null"), "a fully sandboxed frame is cross-origin");

        // WebKit logs the read it refused as a console error of its own: only those entries are let through, and any
        // other console error, before or after them, still fails the test.
        if (IsWebKit)
        {
            await CatchUpWithThePageAsync();
            var probeErrors = ConsoleErrors.Skip(errorsBeforeTheProbe).ToList();
            Assert.IsTrue(probeErrors.All(error => error.StartsWith("Sandbox access violation:", StringComparison.Ordinal)), string.Join(Environment.NewLine, probeErrors));
            ExpectConsoleErrors(errorsBeforeTheProbe, errorsBeforeTheProbe + probeErrors.Count);
        }
    }

    // ---------- placeholder ----------

    [TestMethod]
    public async Task Placeholder_NothingIsRequestedUntilItIsClicked_ThenTheIframeLoadsAndTakesTheFocus()
    {
        RecordRequests();
        await OpenAsync(Route);

        var root = Emb("emb-facade");
        var placeholder = root.Locator(".bit-emb-plh");
        await Expect(placeholder).ToHaveAttributeAsync("type", "button");
        // Named by what it shows, then what it does: the words a user sees start the name (WCAG 2.5.3, Label in Name).
        await Expect(placeholder).Not.ToHaveAttributeAsync("aria-label", new Regex(".*"));
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Play video Load Getting started video", Exact = true })).ToHaveClassAsync(HasClass("bit-emb-plh"));
        await Expect(root.Locator("iframe")).ToHaveCountAsync(0);

        // The placeholder fills the frame.
        var box = await BoxAsync("#emb-facade");
        var placeholderBox = await BoxAsync("#emb-facade .bit-emb-plh");
        AssertClose(box.W, placeholderBox.W, "as wide as the frame");
        AssertClose(box.H, placeholderBox.H, "as tall as the frame");

        // The rest of the page has loaded its frames, and this one has asked for nothing.
        await Expect(Page.FrameLocator("#emb-basic iframe").Locator("#inner")).ToBeVisibleAsync();
        Assert.IsFalse(Requested("facade"), "Nothing of the embedded page is requested before the click.");

        await placeholder.ClickAsync();

        await Expect(placeholder).ToHaveCountAsync(0);
        var frame = Frame("emb-facade");
        await Expect(frame).ToHaveAttributeAsync("src", "samples/embed-frame.html?facade");
        await Expect(Page.FrameLocator("#emb-facade iframe").Locator("#inner")).ToBeVisibleAsync();
        Assert.IsTrue(Requested("facade"));
        await Expect(frame).ToBeFocusedAsync();

        // The next Tab carries the keyboard on into the embedded page.
        await Page.Keyboard.PressAsync("Tab");
        await Expect(Page.FrameLocator("#emb-facade iframe").Locator("#inner")).ToBeFocusedAsync();
    }

    [TestMethod]
    [DataRow("Enter")]
    [DataRow(" ")]
    public async Task Placeholder_EnterOrSpace_LoadsTheFrame(string key)
    {
        await OpenAsync(Route);

        var placeholder = Emb("emb-facade-label").Locator(".bit-emb-plh");
        await Expect(placeholder).ToHaveAttributeAsync("aria-label", "Play the second video");
        await Expect(placeholder).ToHaveClassAsync(HasClass("emb-plh-class"));
        await Expect(placeholder).ToHaveCSSAsync("color", "rgb(0, 0, 139)");

        await placeholder.FocusAsync();
        await Page.Keyboard.PressAsync(key);

        await Expect(Frame("emb-facade-label")).ToBeFocusedAsync();
        await Expect(Page.FrameLocator("#emb-facade-label iframe").Locator("#inner")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task Placeholder_ReachedWithTheKeyboard_DrawsAnInsetFocusRing()
    {
        await OpenAsync(Route);

        var placeholder = Emb("emb-facade").Locator(".bit-emb-plh");
        await Expect(placeholder).ToHaveCSSAsync("outline-style", "none");

        await Page.Locator("#before-facade").FocusAsync();
        await Page.Keyboard.PressAsync("Tab");

        await Expect(placeholder).ToBeFocusedAsync();
        await Expect(placeholder).ToHaveCSSAsync("outline-style", "solid");
        // Drawn inwards, since the frame clips everything outside it.
        var offset = await ComputedStyleAsync("#emb-facade .bit-emb-plh", "outline-offset");
        Assert.IsTrue(offset.StartsWith('-'), $"The ring is inset: {offset}");
    }

    [TestMethod]
    public async Task Placeholder_Disabled_IsNeverActivated_WhateverDeliversTheClick()
    {
        RecordRequests();
        await OpenAsync(Route);

        var root = Emb("emb-facade-disabled");
        var placeholder = root.Locator(".bit-emb-plh");
        await Expect(root).ToHaveClassAsync(HasClass("bit-dis"));
        await Expect(placeholder).ToBeDisabledAsync();
        await Expect(placeholder).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(placeholder).ToHaveCSSAsync("cursor", "default");

        await placeholder.ClickAsync(new() { Force = true });
        // A screen reader activates what it announces with a click of its own, which a disabled button still receives.
        await placeholder.DispatchEventAsync("click");

        // A round trip later, the placeholder is still there and nothing was loaded.
        await Page.ClickAsync("#btn-aspect");
        await Expect(Page.Locator("#rerender-aspect")).ToHaveTextAsync("1");
        await Expect(placeholder).ToHaveCountAsync(1);
        await Expect(root.Locator("iframe")).ToHaveCountAsync(0);
        Assert.IsFalse(Requested("facade-disabled"));
    }

    // ---------- src ----------

    [TestMethod]
    public async Task Src_ANewAddress_WaitsForItsOwnClick()
    {
        RecordRequests();
        await OpenAsync(Route);

        var root = Emb("emb-switch");
        await root.Locator(".bit-emb-plh").ClickAsync();
        await Expect(Frame("emb-switch")).ToHaveAttributeAsync("src", "samples/embed-frame.html?switch-one");

        await Page.ClickAsync("#btn-switch-src");
        await Expect(Page.Locator("#switch-src")).ToHaveTextAsync("samples/embed-frame.html?switch-two");
        await Expect(root.Locator(".bit-emb-plh")).ToBeVisibleAsync();
        await Expect(root.Locator("iframe")).ToHaveCountAsync(0);
        Assert.IsFalse(Requested("switch-two"), "The new address is not loaded on the old click.");

        await root.Locator(".bit-emb-plh").ClickAsync();
        await Expect(Frame("emb-switch")).ToHaveAttributeAsync("src", "samples/embed-frame.html?switch-two");
        await Expect(Page.FrameLocator("#emb-switch iframe").Locator("#inner")).ToBeVisibleAsync();
    }

    [TestMethod]
    [DataRow("emb-js")]
    [DataRow("emb-data")]
    [DataRow("emb-tab")]
    public async Task Src_AnUnsafeAddress_RendersAnEmptyFrame(string id)
    {
        await OpenAsync(Route);

        var root = Emb(id);
        await Expect(root).ToHaveClassAsync(HasClass("bit-emb"));
        await Expect(root.Locator("iframe")).ToHaveCountAsync(0);
        // Nor is a placeholder offered for an address there is nothing to load from.
        await Expect(root.Locator(".bit-emb-plh")).ToHaveCountAsync(0);

        var box = await BoxAsync($"#{id}");
        AssertClose(640, box.W, "the frame keeps its room");
        AssertClose(360, box.H, "the frame keeps its room");
        Assert.AreEqual("BitEmbed E2E", await Page.TitleAsync());
    }

    [TestMethod]
    public async Task Src_AColonInTheQueryOfARelativeAddress_IsNoScheme()
    {
        await OpenAsync(Route);

        await Expect(Frame("emb-colon")).ToHaveAttributeAsync("src", "samples/embed-frame.html?time=10:30");
        await Expect(Page.FrameLocator("#emb-colon iframe").Locator("#inner")).ToBeVisibleAsync();
    }

    // ---------- the rest ----------

    [TestMethod]
    public async Task Params_TheCascadeHandsDownItsDefaults_AndTheEmbedsOwnWin()
    {
        await OpenAsync(Route);

        var cascaded = await BoxAsync("#emb-casc");
        AssertClose(200, cascaded.W, "the cascaded MaxWidth");
        AssertClose(200, cascaded.H, "the cascaded AspectRatio");
        await Expect(Frame("emb-casc")).ToHaveAttributeAsync("loading", "eager");
        await Expect(Frame("emb-casc")).ToHaveClassAsync(HasClass("emb-casc-frame"));

        var own = await BoxAsync("#emb-casc-own");
        AssertClose(200, own.W, "the cascaded MaxWidth");
        AssertClose(100, own.H, "its own AspectRatio=2");
    }

    [TestMethod]
    public async Task Rtl_ACappedFrame_SitsAtTheStartOfItsContainer()
    {
        await OpenAsync(Route);

        var band = await BoxAsync("#rtl-band");
        var inherited = await BoxAsync("#emb-rtl");
        AssertClose(band.X + band.W, inherited.X + inherited.W, "at the right of a right-to-left container");
        AssertClose(300, inherited.W, "MaxWidth=300px");

        // An explicit Dir turns the frame's own content around; where it sits is its container's direction.
        var root = Emb("emb-rtl-dir");
        await Expect(root).ToHaveAttributeAsync("dir", "rtl");
        await Expect(root).ToHaveClassAsync(HasClass("bit-rtl"));
        AssertClose((await BoxAsync("#rtl-dir-band")).X, (await BoxAsync("#emb-rtl-dir")).X, "at the left of a left-to-right container");
    }

    [TestMethod]
    public async Task Loading_ALazyFrameFarBelowTheFold_IsOnlyRequestedOnceItIsScrolledTo()
    {
        RecordRequests();
        await OpenAsync(Route);

        await Expect(Frame("emb-lazy")).ToHaveAttributeAsync("loading", "lazy");

        // The eager frames above have loaded, and the lazy one has not been asked for.
        await Expect(Page.FrameLocator("#emb-basic iframe").Locator("#inner")).ToBeVisibleAsync();
        await NextFramesAsync();
        Assert.IsFalse(Requested("lazy"), "A lazy frame far below the fold is not loaded with the page.");

        await Frame("emb-lazy").ScrollIntoViewIfNeededAsync();

        await Expect(Page.FrameLocator("#emb-lazy iframe").Locator("#inner")).ToBeVisibleAsync();
        Assert.IsTrue(Requested("lazy"));
    }

    [TestMethod]
    public async Task Runtime_ChangedParameters_ReRenderTheEmbed_AndANewAddressReplacesTheIframeWithoutAHistoryEntry()
    {
        await OpenAsync(Route);

        AssertClose(360, (await BoxAsync("#emb-rerender")).H, "16 / 9");

        await Page.ClickAsync("#btn-aspect");
        await Expect(Page.Locator("#rerender-aspect")).ToHaveTextAsync("1");
        await Page.WaitForFunctionAsync("() => Math.abs(document.getElementById('emb-rerender').getBoundingClientRect().height - 640) < 1");

        await Page.ClickAsync("#btn-aspect");
        await Page.WaitForFunctionAsync("() => Math.abs(document.getElementById('emb-rerender').getBoundingClientRect().height - 360) < 1");

        await Expect(Page.FrameLocator("#emb-rerender iframe").Locator("#inner")).ToBeVisibleAsync();
        var historyBefore = await Page.EvaluateAsync<int>("() => history.length");
        var oldFrame = await Frame("emb-rerender").ElementHandleAsync();

        await Page.ClickAsync("#btn-rerender-src");

        await Expect(Frame("emb-rerender")).ToHaveAttributeAsync("src", "samples/embed-frame.html?rerender-two");
        await Expect(Page.FrameLocator("#emb-rerender iframe").Locator("#inner")).ToBeVisibleAsync();
        Assert.IsFalse(await oldFrame.EvaluateAsync<bool>("el => el.isConnected"), "a new iframe, not the old one navigated");
        Assert.AreEqual(historyBefore, await Page.EvaluateAsync<int>("() => history.length"), "no entry added to the history");

        await Page.ClickAsync("#btn-mount");
        await Expect(Page.Locator("#rerender-mounted")).ToHaveTextAsync("False");
        await Expect(Emb("emb-rerender")).ToHaveCountAsync(0);

        await Page.ClickAsync("#btn-mount");
        await Expect(Page.FrameLocator("#emb-rerender iframe").Locator("#inner")).ToBeVisibleAsync();

        Assert.IsFalse(await IsCircuitDeadAsync());
        await AssertNoServerErrorsAsync();
    }

    [TestMethod]
    [DataRow("basic")]
    [DataRow("aspect")]
    [DataRow("variables")]
    // Of the frame section, only the embed whose frame runs scripts: axe waits for an answer from every frame it scans
    // into, and the fully sandboxed one (Sandbox="") runs no script to give it, so a scan over it never ends.
    [DataRow("emb-attrs")]
    [DataRow("placeholder")]
    [DataRow("src")]
    [DataRow("params")]
    [DataRow("rtl")]
    [DataRow("rerender")]
    [DataRow("lazy")]
    public async Task Axe_EachSection_HasNoWcagAOrAAViolation(string section)
    {
        await OpenAsync(Route);

        await Page.Locator($"#{section}").ScrollIntoViewIfNeededAsync();
        await Page.WaitForFunctionAsync(
            "s => [...document.querySelectorAll(`#${s} iframe:not([sandbox=''])`)].every(f => f.contentDocument && f.contentDocument.readyState === 'complete' && f.contentDocument.getElementById('inner'))",
            section);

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
