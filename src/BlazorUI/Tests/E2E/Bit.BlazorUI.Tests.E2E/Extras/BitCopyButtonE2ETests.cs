using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// Drives BitCopyButton at /e2e/copy-button in a real browser: the value put on the clipboard (read back and pasted where
/// the engine lets a page read it, recorded on its way there everywhere), the confirmation in the glyph, the tooltip, the
/// text and a polite live region and its end after the CopiedDuration, a copy that confirms nothing, the copy glyph of the
/// Extras font, the legacy copy where the Clipboard API is missing, a copy that fails, a missing value, Disabled and an
/// empty value, the keyboard and the focus, a value changed under a confirmation, Variant/Size/Color, Styles/Classes and
/// the --bit-Button-* variables, the BitParams cascade, right-to-left, prerendering, re-rendering and unmounting.
/// </summary>
[TestClass]
[E2ERetry]
public class BitCopyButtonE2ETests : E2ETestBase
{
    private const string Route = "/e2e/copy-button";

    // The name of the font this package draws its own glyphs from (fabric.mdl2.bit.blazoui.extras.scss).
    private const string ExtrasFontFamily = "Fabric MDL2 bit BlazorUI Extras";

    // Records what reaches the clipboard through either path, beside the real copy, in every engine.
    private const string ClipboardSpy =
        """
        (() => {
            window.__e2eCopied = [];
            const clipboard = navigator.clipboard;
            if (clipboard && clipboard.writeText) {
                const write = clipboard.writeText.bind(clipboard);
                clipboard.writeText = text => { window.__e2eCopied.push(text); return write(text); };
            }
            const exec = document.execCommand.bind(document);
            document.execCommand = (command, ...rest) => {
                if (command === 'copy') window.__e2eCopied.push(document.activeElement?.value ?? '');
                return exec(command, ...rest);
            };
        })();
        """;

    // A clipboard the test decides for: it takes every copy until window.__e2eRefuse is set, and then refuses both the
    // Clipboard API and the legacy command, as a browser that was denied the permission does.
    private const string SwitchableClipboard =
        """
        (() => {
            window.__e2eRefuse = false;
            window.__e2eAttempts = 0;
            if (navigator.clipboard) {
                navigator.clipboard.writeText = () => {
                    window.__e2eAttempts++;
                    return window.__e2eRefuse ? Promise.reject(new DOMException('Clipboard access denied', 'NotAllowedError')) : Promise.resolve();
                };
            }
            document.execCommand = command => command === 'copy' ? !window.__e2eRefuse : false;
        })();
        """;

    /// <summary>
    /// Chromium lets a page read the clipboard it wrote, and write it after the round trip to .NET, only with the
    /// permissions granted; Firefox and WebKit know no such permission, and a context asked for one fails to open.
    /// </summary>
    protected override BrowserNewContextOptions? ContextOptions => IsChromium
        ? new() { Permissions = ["clipboard-read", "clipboard-write"] }
        : null;

    private ILocator Root(string id) => Page.Locator($"#{id}");

    private ILocator Button(string id) => Page.Locator($"#{id} button.bit-btn");

    private ILocator Icon(string id) => Page.Locator($"#{id} i.bit-btn-icn");

    private ILocator Live(string id) => Page.Locator($"#{id} .bit-cpb-liv");

    private ILocator Text(string id) => Page.Locator($"#{id}");

    // ---------- basic ----------

    [TestMethod]
    public async Task Basic_APress_PutsTheValueOnTheClipboard_AndConfirmsIt()
    {
        await Page.AddInitScriptAsync(ClipboardSpy);
        await OpenAsync(Route);

        var button = Button("cpb-basic");
        await Expect(button).ToHaveAccessibleNameAsync("Copy");
        await Expect(button).ToHaveAttributeAsync("title", "Copy");
        await Expect(Live("cpb-basic")).ToHaveTextAsync("");

        await button.ClickAsync();

        await Expect(Text("cpb-basic-count")).ToHaveTextAsync("1");
        await Expect(Text("cpb-basic-last")).ToHaveTextAsync("Hello from the clipboard");
        await Expect(button).ToHaveAccessibleNameAsync("Copied");
        await Expect(button).ToHaveAttributeAsync("title", "Copied");
        await Expect(Icon("cpb-basic")).ToHaveClassAsync(HasClass("bit-icon--Accept"));
        await Expect(Icon("cpb-basic")).Not.ToHaveClassAsync(HasClass("bit-icon-ex--Copy"));
        await Expect(Live("cpb-basic")).ToHaveTextAsync("Copied");

        CollectionAssert.Contains(await Page.EvaluateAsync<string[]>("() => window.__e2eCopied"), "Hello from the clipboard");
    }

    [TestMethod]
    public async Task Clipboard_TheCopiedValue_ReadsBackExactly_AndPastes()
    {
        if (IsChromium is false) Assert.Inconclusive("Only Chromium lets a page read the clipboard (the clipboard-read permission); Firefox and WebKit have no permission to grant it.");

        await OpenAsync(Route);

        // Something else on the clipboard first, so the read back cannot be left over from another copy.
        await Page.EvaluateAsync("() => navigator.clipboard.writeText('something else')");

        await Button("cpb-basic").ClickAsync();
        await Expect(Text("cpb-basic-count")).ToHaveTextAsync("1");
        Assert.AreEqual("Hello from the clipboard", await Page.EvaluateAsync<string>("() => navigator.clipboard.readText()"));

        await Page.Locator("#cpb-paste-target").FocusAsync();
        await Page.Keyboard.PressAsync("ControlOrMeta+V");
        await Expect(Page.Locator("#cpb-paste-target")).ToHaveValueAsync("Hello from the clipboard");

        // A long text with an address in it is copied whole.
        await Button("cpb-text").ClickAsync();
        await Expect(Button("cpb-text")).ToHaveTextAsync("Copied");
        Assert.AreEqual("https://bitplatform.dev", await Page.EvaluateAsync<string>("() => navigator.clipboard.readText()"));
    }

    [TestMethod]
    public async Task IconButton_IsNamedCopy_ShowsTheNameAsItsTooltip_AndDrawsTheCopyGlyphOfTheExtrasFont()
    {
        await OpenAsync(Route);

        var button = Button("cpb-basic");
        await Expect(button).ToHaveClassAsync(HasClass("bit-btn-ntx"));
        await Expect(button).ToHaveRoleAsync(AriaRole.Button);
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Copy", Exact = true })).Not.ToHaveCountAsync(0);

        // The name is the button's own screen-reader-only text, not the tooltip standing in for a missing one.
        await Expect(Page.Locator("#cpb-basic .bit-btn-srl")).ToHaveTextAsync("Copy");
        var srOnly = await Page.Locator("#cpb-basic .bit-btn-srl").BoundingBoxAsync();
        Assert.IsTrue(srOnly is null || srOnly.Width <= 1, "the name of an icon button is not shown");

        // The Copy glyph comes from the subset font this package ships, which the browser fetches and draws it with.
        var icon = Icon("cpb-basic");
        await Expect(icon).ToHaveClassAsync(HasClass("bit-icon-ex"));
        await Expect(icon).ToHaveClassAsync(HasClass("bit-icon-ex--Copy"));
        await Expect(icon).ToHaveAttributeAsync("aria-hidden", "true");
        var glyph = await icon.EvaluateAsync<string[]>("e => [getComputedStyle(e).fontFamily, getComputedStyle(e, '::before').content]");
        StringAssert.Contains(glyph[0], ExtrasFontFamily);
        Assert.AreEqual("\"\"", glyph[1]);
        Assert.IsTrue(await Page.EvaluateAsync<bool>(
            $"async () => (await document.fonts.load('16px \"{ExtrasFontFamily}\"', '\\uE8C8')).length > 0"),
            "the font of the Extras glyphs did not load");

        // The check mark is one of the core font's.
        await button.ClickAsync();
        await Expect(icon).ToHaveClassAsync(HasClass("bit-icon--Accept"));
        var check = await icon.EvaluateAsync<string[]>("e => [getComputedStyle(e).fontFamily, getComputedStyle(e, '::before').content]");
        Assert.IsFalse(check[0].Contains(ExtrasFontFamily), $"the check mark is drawn from the Extras font ({check[0]})");
        Assert.IsFalse(check[1] is "none" or "normal" or "\"\"" or "", $"the check mark draws no character ({check[1]})");
    }

    // ---------- the confirmation ----------

    [TestMethod]
    public async Task Confirmation_IsAnnouncedPolitely_AndEndsAfterTheCopiedDuration()
    {
        await OpenAsync(Route);

        var button = Button("cpb-short");
        var live = Live("cpb-short");
        await Expect(live).ToHaveAttributeAsync("role", "status");
        await Expect(live).ToHaveAttributeAsync("aria-live", "polite");

        // Every change of the tooltip, timed in the page, so the round trips to .NET are on both ends of the measure.
        await button.EvaluateAsync(
            """
            b => {
              window.__e2eTitles = [];
              new MutationObserver(() => window.__e2eTitles.push([performance.now(), b.getAttribute('title')]))
                .observe(b, { attributes: true, attributeFilter: ['title'] });
            }
            """);

        await button.ClickAsync();
        await Expect(button).ToHaveAttributeAsync("title", "Copied");
        await Expect(live).ToHaveTextAsync("Copied");

        await Expect(button).ToHaveAttributeAsync("title", "Copy", new() { Timeout = 5_000 });
        await Expect(live).ToHaveTextAsync("");
        await Expect(live).ToHaveCountAsync(1);
        await Expect(Icon("cpb-short")).ToHaveClassAsync(HasClass("bit-icon-ex--Copy"));

        var titles = await Page.EvaluateAsync<double[][]>("() => window.__e2eTitles.map(([t, v]) => [t, v === 'Copied' ? 1 : 0])");
        Assert.AreEqual(2, titles.Length, "the tooltip did not change once each way");
        var shown = titles[1][0] - titles[0][0];
        TestContext.WriteLine($"the confirmation showed for {shown:0} ms");
        Assert.IsTrue(shown is >= 650 and <= 2_500, $"the confirmation of an 800 ms CopiedDuration showed for {shown:0} ms");
    }

    [TestMethod]
    public async Task Confirmation_ACopyWhileItShows_StartsItOver_AndIsAnnouncedAgain()
    {
        await OpenAsync(Route);

        var button = Button("cpb-short");
        await button.ClickAsync();
        await Expect(Live("cpb-short")).ToHaveTextAsync("Copied");
        var announced = await Page.Locator("#cpb-short .bit-cpb-liv > span").ElementHandleAsync();

        // A second copy puts a new node in the live region - the same text replaced, which is what is announced again.
        await button.ClickAsync();
        await Expect(Text("cpb-short-count")).ToHaveTextAsync("2");
        await Page.WaitForFunctionAsync("e => e.isConnected === false", announced);
        await Expect(Live("cpb-short")).ToHaveTextAsync("Copied");

        // Copies kept coming inside the duration keep the confirmation on, then it ends once.
        for (var i = 3; i <= 5; i++)
        {
            await Page.WaitForTimeoutAsync(400);
            await button.ClickAsync();
            await Expect(Text("cpb-short-count")).ToHaveTextAsync(i.ToString(System.Globalization.CultureInfo.InvariantCulture));
            await Expect(button).ToHaveAttributeAsync("title", "Copied");
        }

        await Expect(button).ToHaveAttributeAsync("title", "Copy", new() { Timeout = 5_000 });
        Assert.IsFalse(await IsCircuitDeadAsync());
    }

    [TestMethod]
    public async Task CopiedDuration_Zero_CopiesAndRaisesOnCopy_ButConfirmsNothing()
    {
        await Page.AddInitScriptAsync(ClipboardSpy);
        await OpenAsync(Route);

        await Button("cpb-zero").ClickAsync();
        await Expect(Text("cpb-zero-count")).ToHaveTextAsync("1");
        CollectionAssert.Contains(await Page.EvaluateAsync<string[]>("() => window.__e2eCopied"), "No confirmation");

        await Page.WaitForTimeoutAsync(300);
        await Expect(Button("cpb-zero")).ToHaveAttributeAsync("title", "Copy");
        await Expect(Icon("cpb-zero")).ToHaveClassAsync(HasClass("bit-icon-ex--Copy"));
        await Expect(Live("cpb-zero")).ToHaveTextAsync("");
    }

    [TestMethod]
    public async Task TextAndCopiedText_AreTheVisibleText_AndTheNameFollowsThem()
    {
        await OpenAsync(Route);

        // With a Text the button shows it beside the glyph, is named by it and carries no tooltip.
        var text = Button("cpb-text");
        await Expect(text).ToHaveTextAsync("Copy link");
        await Expect(text).ToHaveAccessibleNameAsync("Copy link");
        await Expect(text).Not.ToHaveAttributeAsync("title", new Regex(".*"));
        await Expect(text).Not.ToHaveClassAsync(HasClass("bit-btn-ntx"));
        var icon = await Icon("cpb-text").BoundingBoxAsync();
        var label = await Page.Locator("#cpb-text .bit-btn-prt").BoundingBoxAsync();
        Assert.IsTrue(icon!.X + icon.Width <= label!.X + 1, "the text does not follow the glyph");

        // The default copied text replaces it while the copy is confirmed.
        await text.ClickAsync();
        await Expect(text).ToHaveTextAsync("Copied");
        await Expect(Live("cpb-text")).ToHaveTextAsync("Copied");

        // A CopiedText of its own is shown and announced instead.
        var snippet = Button("cpb-copied-text");
        await Expect(snippet).ToHaveTextAsync("Copy the snippet");
        await snippet.ClickAsync();
        await Expect(snippet).ToHaveTextAsync("Snippet copied");
        await Expect(snippet).ToHaveAccessibleNameAsync("Snippet copied");
        await Expect(Live("cpb-copied-text")).ToHaveTextAsync("Snippet copied");

        // An AriaLabel names an icon button and is its tooltip; once copied, the tooltip says so.
        var aria = Button("cpb-aria");
        await Expect(aria).ToHaveAccessibleNameAsync("Copy the command");
        await Expect(aria).ToHaveAttributeAsync("title", "Copy the command");
        await aria.ClickAsync();
        await Expect(aria).ToHaveAttributeAsync("title", "Copied");
        await Expect(Live("cpb-aria")).ToHaveTextAsync("Copied");
    }

    [TestMethod]
    public async Task Icons_IconNameAndCopiedIconName_ReplaceTheTwoGlyphs()
    {
        await OpenAsync(Route);

        var icon = Icon("cpb-icons");
        await Expect(icon).ToHaveClassAsync(HasClass("bit-icon--Link"));
        await Expect(icon).Not.ToHaveClassAsync(HasClass("bit-icon-ex--Copy"));
        await Expect(icon).Not.ToHaveClassAsync(HasClass("bit-icon-ex"));

        await Button("cpb-icons").ClickAsync();
        await Expect(icon).ToHaveClassAsync(HasClass("bit-icon--CheckMark"));
        await Expect(icon).Not.ToHaveClassAsync(HasClass("bit-icon--Accept"));
        await Expect(icon).Not.ToHaveClassAsync(HasClass("bit-icon--Link"));
    }

    // ---------- unavailable ----------

    [TestMethod]
    public async Task NoValueOrDisabled_TheButtonIsUnavailable_CopiesNothing_AndRunsNoneOfThePagesClickHandlers()
    {
        await Page.AddInitScriptAsync(ClipboardSpy);
        await OpenAsync(Route);

        foreach (var id in new[] { "cpb-null", "cpb-dis" })
        {
            await Expect(Root(id)).ToHaveClassAsync(HasClass("bit-dis"));
            await Expect(Button(id)).ToBeDisabledAsync();
            await Expect(Button(id)).ToHaveAttributeAsync("aria-disabled", "true");
            await Button(id).ClickAsync(new() { Force = true });
            await Button(id).DispatchEventAsync("click");
            await Root(id).DispatchEventAsync("click");
        }

        // An empty value is a value: it is copied, and the page's handler on the root hears the press.
        await Expect(Root("cpb-empty")).Not.ToHaveClassAsync(HasClass("bit-dis"));
        await Button("cpb-empty").ClickAsync();
        await Expect(Text("cpb-empty-count")).ToHaveTextAsync("1");
        await Expect(Text("cpb-empty-clicks")).ToHaveTextAsync("1");
        await Expect(Button("cpb-empty")).ToHaveAttributeAsync("title", "Copied");

        // That press, answered after the others, proves they were answered with nothing.
        await Expect(Text("cpb-null-count")).ToHaveTextAsync("0");
        await Expect(Text("cpb-dis-count")).ToHaveTextAsync("0");
        await Expect(Text("cpb-null-clicks")).ToHaveTextAsync("0");
        await Expect(Text("cpb-dis-clicks")).ToHaveTextAsync("0");
        await Expect(Live("cpb-null")).ToHaveTextAsync("");
        CollectionAssert.AreEqual(new[] { "" }, (await Page.EvaluateAsync<string[]>("() => window.__e2eCopied")).Distinct().ToArray());
    }

    [TestMethod]
    public async Task ACopyThatFails_RaisesOnCopyFailed_AndTakesTheEarlierConfirmationOff()
    {
        await Page.AddInitScriptAsync(SwitchableClipboard);
        await OpenAsync(Route);

        var button = Button("cpb-fail");
        await button.ClickAsync();
        await Expect(Text("cpb-fail-count")).ToHaveTextAsync("1");
        await Expect(button).ToHaveAttributeAsync("title", "Copied");
        await Expect(Live("cpb-fail")).ToHaveTextAsync("Copied");

        // The browser refuses the next copy: the confirmation of the one before goes, rather than claim this one worked.
        await Page.EvaluateAsync("() => { window.__e2eRefuse = true; }");
        await button.ClickAsync();

        await Expect(Text("cpb-fail-failures")).ToHaveTextAsync("1");
        await Expect(Text("cpb-fail-error")).ToContainTextAsync("Clipboard access denied");
        await Expect(button).ToHaveAttributeAsync("title", "Copy");
        await Expect(button).ToHaveAccessibleNameAsync("Copy");
        await Expect(Live("cpb-fail")).ToHaveTextAsync("");
        await Expect(Icon("cpb-fail")).ToHaveClassAsync(HasClass("bit-icon-ex--Copy"));
        await Expect(Text("cpb-fail-count")).ToHaveTextAsync("1");

        // The clipboard back, the next copy is confirmed again.
        await Page.EvaluateAsync("() => { window.__e2eRefuse = false; }");
        await button.ClickAsync();
        await Expect(Text("cpb-fail-count")).ToHaveTextAsync("2");
        await Expect(button).ToHaveAttributeAsync("title", "Copied");
        Assert.AreEqual(3, await Page.EvaluateAsync<int>("() => window.__e2eAttempts"));
        Assert.IsFalse(await IsCircuitDeadAsync());
    }

    [TestMethod]
    public async Task WithoutTheClipboardApi_TheLegacyCopyStillCopies_AndKeepsTheFocusOnTheButton()
    {
        // The copy runs once the press has made the round trip to .NET, after the gesture, which the legacy command of
        // WebKit refuses (the Clipboard API, which the copy prefers, takes it).
        if (IsWebKit) Assert.Inconclusive("WebKit refuses document.execCommand('copy') outside the user's own gesture.");

        await Page.AddInitScriptAsync("Object.defineProperty(Navigator.prototype, 'clipboard', { get: () => undefined, configurable: true });");
        await Page.AddInitScriptAsync(ClipboardSpy);
        await OpenAsync(Route);

        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => navigator.clipboard === undefined"));

        var scrolled = await Page.EvaluateAsync<double>("() => window.scrollY");
        await Button("cpb-basic").FocusAsync();
        await Page.Keyboard.PressAsync("Enter");

        await Expect(Text("cpb-basic-count")).ToHaveTextAsync("1");
        await Expect(Button("cpb-basic")).ToHaveAttributeAsync("title", "Copied");
        CollectionAssert.Contains(await Page.EvaluateAsync<string[]>("() => window.__e2eCopied"), "Hello from the clipboard");

        // The hidden textarea it copies through is gone, the focus is back on the button, and the page did not move.
        await Expect(Button("cpb-basic")).ToBeFocusedAsync();
        await Expect(Page.Locator("body > textarea[readonly][aria-hidden=true]")).ToHaveCountAsync(0);
        Assert.AreEqual(scrolled, await Page.EvaluateAsync<double>("() => window.scrollY"), 1);
    }

    // ---------- keyboard and focus ----------

    [TestMethod]
    public async Task Keyboard_TabReachesTheButtonAlone_AndEnterOrSpaceCopies_WithTheFocusKept()
    {
        await Page.AddInitScriptAsync(ClipboardSpy);
        await OpenAsync(Route);

        // The root and the live region are out of the tab order: one stop, the button.
        await Page.Locator("#cpb-before").FocusAsync();
        await Page.Keyboard.PressAsync("Tab");
        await Expect(Button("cpb-kb")).ToBeFocusedAsync();
        var ring = new[] { await ComputedStyleAsync("#cpb-kb button.bit-btn", "box-shadow"), await ComputedStyleAsync("#cpb-kb button.bit-btn", "outline-style") };
        Assert.IsTrue(ring.Any(r => r != "none"), $"the keyboard focus draws no ring (box-shadow {ring[0]}, outline {ring[1]})");

        await Page.Keyboard.PressAsync("Enter");
        await Expect(Text("cpb-kb-count")).ToHaveTextAsync("1");
        await Expect(Button("cpb-kb")).ToHaveAttributeAsync("title", "Copied");
        await Expect(Button("cpb-kb")).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync(" ");
        await Expect(Text("cpb-kb-count")).ToHaveTextAsync("2");
        await Expect(Button("cpb-kb")).ToBeFocusedAsync();
        CollectionAssert.Contains(await Page.EvaluateAsync<string[]>("() => window.__e2eCopied"), "Copied with the keyboard");

        await Page.Keyboard.PressAsync("Tab");
        await Expect(Page.Locator("#cpb-after")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Shift+Tab");
        await Expect(Button("cpb-kb")).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task AValueChangedOrDisabled_WhileConfirmed_TakesTheConfirmationOff()
    {
        await OpenAsync(Route);

        var button = Button("cpb-change");
        await button.ClickAsync();
        await Expect(Text("cpb-change-last")).ToHaveTextAsync("First value");
        await Expect(button).ToHaveAttributeAsync("title", "Copied");

        // An equal value handed in again is the same value: the confirmation stays.
        await Page.Locator("#cpb-change-same").ClickAsync();
        await Page.WaitForTimeoutAsync(200);
        await Expect(button).ToHaveAttributeAsync("title", "Copied");

        // Another value: the confirmation was about the one before.
        await Page.Locator("#cpb-change-value").ClickAsync();
        await Expect(button).ToHaveAttributeAsync("title", "Copy");
        await Expect(Live("cpb-change")).ToHaveTextAsync("");

        await button.ClickAsync();
        await Expect(Text("cpb-change-last")).ToHaveTextAsync("Second value");
        await Expect(button).ToHaveAttributeAsync("title", "Copied");

        // Disabled: nothing to confirm either, and enabled again it stays the button it was.
        await Page.Locator("#cpb-change-disable").ClickAsync();
        await Expect(button).ToBeDisabledAsync();
        await Expect(button).ToHaveAttributeAsync("title", "Copy");
        await Page.Locator("#cpb-change-disable").ClickAsync();
        await Expect(button).ToBeEnabledAsync();
        await Expect(button).ToHaveAttributeAsync("title", "Copy");
        await Expect(Text("cpb-change-count")).ToHaveTextAsync("2");
    }

    // ---------- look ----------

    [TestMethod]
    public async Task VariantSizeAndColor_ReachTheButton()
    {
        await OpenAsync(Route);

        var fill = Button("cpb-look");
        await Expect(fill).ToHaveClassAsync(HasClass("bit-btn-fil"));
        await Expect(fill).ToHaveClassAsync(HasClass("bit-btn-lg"));
        await Expect(fill).ToHaveClassAsync(HasClass("bit-btn-pri"));

        var outline = Button("cpb-outline");
        await Expect(outline).ToHaveClassAsync(HasClass("bit-btn-otl"));
        await Expect(outline).ToHaveClassAsync(HasClass("bit-btn-sm"));
        await Expect(outline).ToHaveClassAsync(HasClass("bit-btn-err"));

        // What the stylesheet makes of them: a filled button is painted, an outlined one is not; a large one is taller.
        Assert.AreNotEqual("rgba(0, 0, 0, 0)", await ComputedStyleAsync("#cpb-look button.bit-btn", "background-color"));
        Assert.AreEqual("rgba(0, 0, 0, 0)", await ComputedStyleAsync("#cpb-outline button.bit-btn", "background-color"));
        var large = await fill.BoundingBoxAsync();
        var small = await outline.BoundingBoxAsync();
        Assert.IsTrue(large!.Height > small!.Height, $"a large button ({large.Height}px) is not taller than a small one ({small.Height}px)");

        // With none of them set, the button's own defaults: a filled button of no color class.
        await Expect(Button("cpb-basic")).ToHaveClassAsync(HasClass("bit-btn-fil"));
        await Expect(Button("cpb-basic")).Not.ToHaveClassAsync(new Regex(@"(^|\s)bit-btn-(pri|sec|ter|err|lg|md|sm)(\s|$)"));
    }

    [TestMethod]
    public async Task StylesAndClasses_ReachTheirParts_TheButtonsVariablesRestyleIt_AndTheLiveRegionIsOutOfSight()
    {
        await OpenAsync(Route);

        var root = Root("cpb-style");
        await Expect(root).ToHaveClassAsync(HasClass("bit-cpb"));
        await Expect(root).ToHaveClassAsync(HasClass("cpb-custom-class"));
        await Expect(root).ToHaveClassAsync(HasClass("cpb-custom-root"));
        await Expect(root).ToHaveCSSAsync("padding-top", "3px");
        await Expect(root).ToHaveCSSAsync("margin-left", "7px");

        await Expect(Button("cpb-style")).ToHaveClassAsync(HasClass("cpb-custom-button"));
        await Expect(Button("cpb-style")).ToHaveCSSAsync("color", "rgb(1, 2, 3)");

        // A class given to the icon is added to the glyph's own, which still draws the Copy glyph.
        await Expect(Icon("cpb-style")).ToHaveClassAsync(HasClass("cpb-custom-icon"));
        await Expect(Icon("cpb-style")).ToHaveClassAsync(HasClass("bit-icon-ex--Copy"));
        StringAssert.Contains(await ComputedStyleAsync("#cpb-style i.bit-btn-icn", "font-family"), ExtrasFontFamily);

        await Expect(Live("cpb-style")).ToHaveClassAsync(HasClass("cpb-custom-live"));
        await Expect(Live("cpb-style")).ToHaveCSSAsync("color", "rgb(4, 5, 6)");

        await Expect(Button("cpb-button-var")).ToHaveCSSAsync("color", "rgb(7, 8, 9)");
        await Expect(Button("cpb-button-var")).ToHaveCSSAsync("background-color", "rgb(240, 241, 242)");

        // The root sits in a line of text like the button it wraps, and holds the live region, which takes no room.
        await Expect(Root("cpb-basic")).ToHaveCSSAsync("display", "inline-flex");
        await Expect(Root("cpb-basic")).ToHaveCSSAsync("position", "relative");
        await Expect(Root("cpb-basic")).ToHaveCSSAsync("vertical-align", "middle");
        await Expect(Live("cpb-basic")).ToHaveCSSAsync("position", "absolute");
        var live = await Live("cpb-basic").BoundingBoxAsync();
        Assert.IsTrue(live is null || (live.Width <= 1 && live.Height <= 1), "the live region is not visually hidden");
        var rootBox = await Root("cpb-basic").BoundingBoxAsync();
        var buttonBox = await Button("cpb-basic").BoundingBoxAsync();
        Assert.AreEqual(buttonBox!.Width, rootBox!.Width, 0.5, "the root is not the size of its button");
    }

    [TestMethod]
    public async Task Cascading_BitParams_SetTheDefaults_AndTheButtonsOwnParametersWin()
    {
        await OpenAsync(Route);

        var fromParams = Button("cpb-params");
        await Expect(fromParams).ToHaveTextAsync("Copy from params");
        await Expect(fromParams).ToHaveClassAsync(HasClass("bit-btn-otl"));
        await Expect(fromParams).ToHaveClassAsync(HasClass("bit-btn-sec"));
        await fromParams.ClickAsync();
        await Expect(fromParams).ToHaveTextAsync("Params copied");
        await Expect(Live("cpb-params")).ToHaveTextAsync("Params copied");

        var own = Button("cpb-params-own");
        await Expect(own).ToHaveTextAsync("Its own text");
        await Expect(own).ToHaveClassAsync(HasClass("bit-btn-txt"));
        await Expect(own).ToHaveClassAsync(HasClass("bit-btn-sec"));
    }

    [TestMethod]
    public async Task Rtl_ExplicitOrInherited_TheTextLeadsFromTheRight()
    {
        await OpenAsync(Route);

        await Expect(Root("cpb-rtl")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(Button("cpb-rtl")).ToHaveCSSAsync("direction", "rtl");
        await Expect(Root("cpb-rtl-inherited")).Not.ToHaveAttributeAsync("dir", new Regex(".*"));
        await Expect(Button("cpb-rtl-inherited")).ToHaveCSSAsync("direction", "rtl");
        await Expect(Root("cpb-basic")).Not.ToHaveAttributeAsync("dir", new Regex(".*"));

        foreach (var id in new[] { "cpb-rtl", "cpb-rtl-inherited" })
        {
            var icon = await Icon(id).BoundingBoxAsync();
            var label = await Page.Locator($"#{id} .bit-btn-prt").BoundingBoxAsync();
            Assert.IsTrue(icon!.X >= label!.X + label.Width - 1, $"{id}: right to left, the glyph is not on the right of the text");
        }

        // The confirmation reads in the same direction.
        await Button("cpb-rtl").ClickAsync();
        await Expect(Button("cpb-rtl")).ToHaveTextAsync("Copied");
        await Expect(Button("cpb-rtl")).ToHaveCSSAsync("direction", "rtl");
    }

    // ---------- lifecycle ----------

    [TestMethod]
    public async Task Prerender_ThePagesHtml_HoldsTheButtonAndAnEmptyLiveRegion_BeforeItIsInteractive()
    {
        var response = await Page.APIRequest.GetAsync($"{BaseUrl}{Route}");
        Assert.IsTrue(response.Ok);
        var html = await response.TextAsync();

        StringAssert.Matches(html, new Regex(@"<span[^>]*id=""cpb-basic""[^>]*class=""[^""]*\bbit-cpb\b"));
        StringAssert.Matches(html, new Regex(@"<span[^>]*id=""cpb-null""[^>]*class=""[^""]*\bbit-dis\b"));
        StringAssert.Matches(html, new Regex(@"<span role=""status"" aria-live=""polite""[^>]*class=""bit-cpb-liv\s*""></span>"));
        StringAssert.Contains(html, "bit-icon-ex--Copy");
        StringAssert.Contains(html, "<span id=\"status\">Loading</span>");

        // With the scripts held back the page stays prerendered, and the button is already there to see and to name.
        await Page.RouteAsync("**/_framework/blazor.web.js", route => route.FulfillAsync(new() { Status = 200, ContentType = "text/javascript", Body = "" }));
        await OpenAsync(Route, status: "Loading");
        await Expect(Button("cpb-text")).ToHaveTextAsync("Copy link");
        await Expect(Button("cpb-basic")).ToHaveAccessibleNameAsync("Copy");
        await Expect(Button("cpb-dis")).ToBeDisabledAsync();
        await Expect(Icon("cpb-basic")).ToHaveClassAsync(HasClass("bit-icon-ex--Copy"));
    }

    [TestMethod]
    public async Task Parameters_ChangedAtRuntime_ReRenderTheButton_AndTheNextCopyTakesTheNewValue()
    {
        await OpenAsync(Route);

        var button = Button("cpb-rerender");
        await Expect(button).ToHaveTextAsync("Before");
        await Expect(button).ToHaveClassAsync(HasClass("bit-btn-fil"));

        await Page.Locator("#cpb-rerender-change").ClickAsync();
        await Expect(button).ToHaveTextAsync("After");
        await Expect(button).ToHaveClassAsync(HasClass("bit-btn-otl"));

        await button.ClickAsync();
        await Expect(Text("cpb-rerender-last")).ToHaveTextAsync("Value after");
        await Expect(button).ToHaveTextAsync("Copied");
    }

    [TestMethod]
    public async Task Unmount_WhileTheConfirmationShows_LeavesNoErrorBehind()
    {
        await OpenAsync(Route);

        await Button("cpb-mounted").ClickAsync();
        await Expect(Text("cpb-mounted-count")).ToHaveTextAsync("1");
        await Expect(Button("cpb-mounted")).ToHaveAttributeAsync("title", "Copied");

        // Removed before its confirmation ends: the end is never rendered into a button that is gone.
        await Page.Locator("#cpb-unmount").ClickAsync();
        await Expect(Root("cpb-mounted")).ToHaveCountAsync(0);
        await Page.WaitForTimeoutAsync(1_000);

        await Page.Locator("#cpb-unmount").ClickAsync();
        await Expect(Button("cpb-mounted")).ToHaveAttributeAsync("title", "Copy");
        await Expect(Live("cpb-mounted")).ToHaveTextAsync("");

        Assert.IsFalse(await IsCircuitDeadAsync());
        await AssertNoServerErrorsAsync();
    }

    // ---------- accessibility ----------

    [TestMethod]
    [DataRow("basic")]
    [DataRow("text")]
    [DataRow("duration")]
    [DataRow("icons")]
    [DataRow("unavailable")]
    [DataRow("failure")]
    [DataRow("keyboard")]
    [DataRow("change")]
    [DataRow("look")]
    [DataRow("style")]
    [DataRow("params")]
    [DataRow("rtl")]
    [DataRow("rerender")]
    [DataRow("lifecycle")]
    public async Task Axe_EachSection_HasNoWcagAOrAAViolation(string section)
    {
        await OpenAsync(Route);

        await AssertNoAxeViolationsAsync($"#{section}");
    }

    [TestMethod]
    public async Task Axe_TheConfirmedState_HasNoWcagAOrAAViolation()
    {
        await OpenAsync(Route);

        await Button("cpb-copied-text").ClickAsync();
        await Expect(Button("cpb-copied-text")).ToHaveTextAsync("Snippet copied");
        await Button("cpb-aria").ClickAsync();
        await Expect(Button("cpb-aria")).ToHaveAttributeAsync("title", "Copied");

        await AssertNoAxeViolationsAsync("#text");
    }
}
