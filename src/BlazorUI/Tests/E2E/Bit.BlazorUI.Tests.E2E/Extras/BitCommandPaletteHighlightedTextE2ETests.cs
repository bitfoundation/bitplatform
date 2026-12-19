using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitCommandPaletteHighlightedText at /e2e/command-palette-parts: the matched characters a palette row marks as the user
/// types - following every keystroke, in the title's own case and by smart case, through diacritics written precomposed
/// and decomposed, for every term of the query in the title and the subtitle, in a right-to-left title, styled by the
/// stylesheet and its variable - and the part on its own, given its positions, including those out of range and those
/// that fall inside a grapheme; and a palette that matches without marking.
/// </summary>
[TestClass]
[E2ERetry]
public class BitCommandPaletteHighlightedTextE2ETests : BitCommandPaletteE2ETestBase
{
    private const string PartsRoute = "/e2e/command-palette-parts";

    private const string Mark = "[data-bit-cpl='mark']";

    private ILocator Label(string id) => Item(id).Locator("[data-bit-cpl='label']");

    private ILocator Subtitle(string id) => Item(id).Locator(".bit-cpl-item-subtitle");

    private static ILocator Marks(ILocator scope) => scope.Locator(Mark);

    /// <summary>The exact text of every mark in <paramref name="scope"/>, as the DOM holds it (no whitespace folding).</summary>
    private static Task<string[]> MarkTextsAsync(ILocator scope)
        => scope.EvaluateAsync<string[]>($"e => [...e.querySelectorAll(\"{Mark.Replace("\"", "\\\"")}\")].map(m => m.textContent)");

    // ---------- in the palette ----------

    [TestMethod]
    public async Task TheMarks_FollowEveryKeystroke_AsTheQueryGrowsAndShrinks()
    {
        await OpenPageAsync(PartsRoute);
        await OpenPaletteAsync();

        // An empty query marks nothing anywhere.
        await Expect(Items.First).ToBeVisibleAsync();
        await Expect(Marks(Dialog)).ToHaveCountAsync(0);

        await TypeAsync("o");
        await Expect(Marks(Label("open-settings"))).ToHaveTextAsync(["O"]);
        await TypeAsync("p");
        await Expect(Marks(Label("open-settings"))).ToHaveTextAsync(["Op"]);
        await TypeAsync("e");
        await Expect(Marks(Label("open-settings"))).ToHaveTextAsync(["Ope"]);
        await Expect(Label("open-settings")).ToHaveTextAsync("Open settings");

        await Page.Keyboard.PressAsync("Backspace");
        await Expect(Input).ToHaveValueAsync("op");
        await Expect(Marks(Label("open-settings"))).ToHaveTextAsync(["Op"]);

        await Page.Keyboard.PressAsync("Backspace");
        await Page.Keyboard.PressAsync("Backspace");
        await Expect(Input).ToHaveValueAsync("");
        await Expect(Marks(Dialog)).ToHaveCountAsync(0);
        await Expect(Label("open-settings")).ToHaveTextAsync("Open settings");
    }

    [TestMethod]
    public async Task SmartCase_ALowerCaseQueryMarksTheTitlesOwnCapitals_AndACapitalTypedMatchesCaseExactly()
    {
        await OpenPageAsync(PartsRoute);
        await OpenPaletteAsync();

        // Lower case matches either case, and the mark shows the title as it is written.
        await TypeAsync("github");
        await ExpectFirstItemAsync("github");
        await Expect(Marks(Label("github"))).ToHaveTextAsync(["GitHub"]);
        await Expect(Label("github")).ToHaveTextAsync("Open GitHub");

        // A capital in the query asks for that case: the same letters in the wrong case match nothing.
        await ReplaceQueryAsync("github", "GITHUB");
        await Expect(Item("github")).ToHaveCountAsync(0);

        await ReplaceQueryAsync("GITHUB", "GitHub");
        await ExpectFirstItemAsync("github");
        await Expect(Marks(Label("github"))).ToHaveTextAsync(["GitHub"]);
    }

    [TestMethod]
    public async Task Diacritics_APlainLetterFindsItsAccentedForm_AndTheMarkCoversTheWholeCharacter()
    {
        await OpenPageAsync(PartsRoute);
        await OpenPaletteAsync();

        await TypeAsync("cafe");
        await Expect(Input).ToHaveValueAsync("cafe");
        await Expect(Marks(Label("cafe"))).ToHaveTextAsync(["Café"]);
        await Expect(Marks(Label("cafe-decomposed"))).ToHaveCountAsync(1);
        await Expect(Marks(Label("cafe-decomposed"))).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("^Cafe"));

        // Precomposed: é is one character, marked with the rest of the word.
        CollectionAssert.AreEqual(new[] { "Café" }, await MarkTextsAsync(Label("cafe")));

        // Decomposed: e and its combining accent are one character on screen, so the mark takes both - no accent is left
        // outside it, detached from its letter.
        CollectionAssert.AreEqual(new[] { "Café" }, await MarkTextsAsync(Label("cafe-decomposed")));
        Assert.AreEqual("Café decomposed", await Label("cafe-decomposed").EvaluateAsync<string>("e => e.textContent"));

        // An accent typed is that letter: it still finds the precomposed title, marked the same.
        await ReplaceQueryAsync("cafe", "café");
        await Expect(Item("cafe")).ToBeVisibleAsync();
        await Expect(Marks(Label("cafe"))).ToHaveTextAsync(["Café"]);
        CollectionAssert.AreEqual(new[] { "Café" }, await MarkTextsAsync(Label("cafe")));
    }

    [TestMethod]
    public async Task SeveralTerms_EachIsMarkedWhereItMatched_InTheTitleAndInTheSubtitle()
    {
        await OpenPageAsync(PartsRoute);
        await OpenPaletteAsync();

        // Two terms of the title: two marks, the text between them plain.
        await TypeAsync("op set");
        await ExpectFirstItemAsync("open-settings");
        await Expect(Marks(Label("open-settings"))).ToHaveTextAsync(["Op", "set"]);
        await Expect(Label("open-settings")).ToHaveTextAsync("Open settings");

        // A term found only in the subtitle is marked there.
        await ReplaceQueryAsync("op set", "set pref");
        await ExpectFirstItemAsync("open-settings");
        await Expect(Marks(Label("open-settings"))).ToHaveTextAsync(["set"]);
        await Expect(Marks(Subtitle("open-settings"))).ToHaveTextAsync(["Pref"]);
        await Expect(Subtitle("open-settings")).ToHaveTextAsync("Preferences and options");
    }

    [TestMethod]
    public async Task RightToLeft_APersianTitleIsMarkedWhereItMatched_AndReadsRightToLeft()
    {
        await OpenPageAsync(PartsRoute);
        await OpenPaletteAsync();

        await TypeAsync("نمایش");
        await ExpectFirstItemAsync("fa-display");
        var label = Label("fa-display");
        await Expect(label).ToHaveCSSAsync("direction", "rtl");
        await Expect(Marks(label)).ToHaveTextAsync(["نمایش"]);
        CollectionAssert.AreEqual(new[] { "نمایش" }, await MarkTextsAsync(label));
        await Expect(label).ToHaveTextAsync("تنظیمات نمایش");
        await AssertMarkIsLeftOfTheFirstWordAsync(label);

        // Typed on an Arabic keyboard (ي for ی), the same letters are found and the title's own are marked.
        await ReplaceQueryAsync("نمایش", "نمايش");
        await Expect(Input).ToHaveValueAsync("نمايش");
        await ExpectFirstItemAsync("fa-display");
        await Expect(Marks(label)).ToHaveTextAsync(["نمایش"]);
        CollectionAssert.AreEqual(new[] { "نمایش" }, await MarkTextsAsync(label));
    }

    [TestMethod]
    public async Task TheMark_IsTintedByTheStylesheet_KeepsTheTextColor_AndIsUnderlinedForMoreContrast()
    {
        await OpenPageAsync(PartsRoute);
        await OpenPaletteAsync();
        await TypeAsync("open");
        await Expect(Input).ToHaveValueAsync("open");

        // "Open GitHub" and "Open settings" match it equally; whichever is first, the row looked at is the latter.
        var mark = Marks(Label("open-settings")).First;
        await Expect(Marks(Label("open-settings"))).ToHaveTextAsync(["Open"]);
        await Expect(mark).ToHaveClassAsync(HasClass("bit-cpl-mark"));
        Assert.AreEqual("MARK", await mark.EvaluateAsync<string>("e => e.tagName"));
        var style = await mark.EvaluateAsync<string[]>(
            "m => { const s = getComputedStyle(m), l = getComputedStyle(m.parentElement); return [s.backgroundColor, s.color, l.color, s.borderTopLeftRadius, s.textDecorationLine]; }");
        TestContext.WriteLine(string.Join(" | ", style));
        Assert.AreNotEqual("rgba(0, 0, 0, 0)", style[0], "the mark is not tinted");
        Assert.AreNotEqual("rgb(255, 255, 0)", style[0], "the mark is the browser's own yellow, not the stylesheet's tint");
        Assert.AreEqual(style[2], style[1], "the mark's text is not the color of the title's");
        Assert.AreNotEqual("0px", style[3]);
        Assert.AreEqual("none", style[4]);

        // The public variable restyles the tint.
        await Expect(Page.Locator("#hl-var mark")).ToHaveCSSAsync("background-color", "rgb(255, 200, 0)");

        // Emulated before the page loads again: Firefox does not re-apply the rules of a loaded stylesheet to a changed one.
        await Page.EmulateMediaAsync(new() { Contrast = Contrast.More });
        await OpenPageAsync(PartsRoute);
        if (await AI.AiE2EHelpers.MatchesMediaAsync(Page, "(prefers-contrast: more)") is false) Assert.Inconclusive("The engine does not emulate prefers-contrast.");
        await OpenPaletteAsync();
        await TypeAsync("open");
        await Expect(Input).ToHaveValueAsync("open");
        await Expect(Marks(Label("open-settings")).First).ToHaveCSSAsync("text-decoration-line", "underline");
    }

    [TestMethod]
    public async Task HighlightMatchesOff_ThePaletteStillFilters_ButMarksNothing()
    {
        await OpenPageAsync(PartsRoute);

        var plain = Page.Locator("#cpl-plain");
        await plain.Locator("[data-bit-cpl='input']").PressSequentiallyAsync("set");
        await Expect(plain.Locator("[data-bit-cpl='item']")).ToHaveCountAsync(1);
        await Expect(plain.Locator("[data-bit-cpl='item']").First).ToHaveAttributeAsync("data-value", "plain:open-settings");
        await Expect(plain.Locator("[data-bit-cpl='label']")).ToHaveTextAsync(["Open settings"]);
        await Expect(Marks(plain)).ToHaveCountAsync(0);
    }

    // ---------- on its own ----------

    [TestMethod]
    public async Task OnItsOwn_ThePositionsAreMarked_RunsOfThemAsOneMark_AndTheRestIsPlainText()
    {
        await OpenPageAsync(PartsRoute);

        var basic = Page.Locator("#hl-basic");
        await Expect(basic).ToHaveTextAsync("Open settings");
        CollectionAssert.AreEqual(new[] { "Op", "set" }, await MarkTextsAsync(basic));
        await Expect(Marks(basic).First).ToHaveClassAsync(HasClass("bit-cpl-mark"));

        // The text around the marks is the page's own text, not wrapped in anything.
        var plain = await basic.EvaluateAsync<string[]>(
            "e => [...e.childNodes].filter(n => n.nodeType === Node.TEXT_NODE && n.textContent.length > 0).map(n => n.textContent)");
        CollectionAssert.AreEqual(new[] { "en ", "tings" }, plain);

        // No positions, or none: the text alone.
        foreach (var (id, text) in new[] { ("hl-none", "No positions"), ("hl-empty", "Empty positions") })
        {
            await Expect(Page.Locator($"#{id}")).ToHaveTextAsync(text);
            await Expect(Marks(Page.Locator($"#{id}"))).ToHaveCountAsync(0);
        }

        // Positions outside the text are left out, and the ones inside it still marked.
        CollectionAssert.AreEqual(new[] { "o" }, await MarkTextsAsync(Page.Locator("#hl-range")));
        await Expect(Page.Locator("#hl-range")).ToHaveTextAsync("Out of range");

        // Every position: one mark, the whole text.
        CollectionAssert.AreEqual(new[] { "All" }, await MarkTextsAsync(Page.Locator("#hl-all")));
    }

    [TestMethod]
    public async Task OnItsOwn_APositionInsideACharacter_MarksTheWholeCharacter()
    {
        await OpenPageAsync(PartsRoute);

        // The e of a decomposed é: the mark takes its combining accent too.
        CollectionAssert.AreEqual(new[] { "é" }, await MarkTextsAsync(Page.Locator("#hl-decomposed")));

        // The first half of an emoji's surrogate pair: the mark takes the whole emoji, which is drawn as one glyph.
        CollectionAssert.AreEqual(new[] { "🎉" }, await MarkTextsAsync(Page.Locator("#hl-emoji")));
        await Expect(Page.Locator("#hl-emoji")).ToHaveTextAsync("Party 🎉 time");
        var width = (await Marks(Page.Locator("#hl-emoji")).First.BoundingBoxAsync())!.Width;
        Assert.IsTrue(width > 4, $"the marked emoji is {width}px wide: it is not drawn as a glyph");
    }

    [TestMethod]
    public async Task OnItsOwn_InRightToLeftText_TheMarkReadsRightToLeft()
    {
        await OpenPageAsync(PartsRoute);

        var rtl = Page.Locator("#hl-rtl");
        await Expect(rtl).ToHaveCSSAsync("direction", "rtl");
        CollectionAssert.AreEqual(new[] { "نمایش" }, await MarkTextsAsync(rtl));
        await AssertMarkIsLeftOfTheFirstWordAsync(rtl);
    }

    [TestMethod]
    public async Task Axe_TheHighlightedText_AndAPaletteWithMarks_HaveNoWcagAOrAAViolation()
    {
        await OpenPageAsync(PartsRoute);

        await AssertNoAxeViolationsAsync("#highlight");
        await AssertNoAxeViolationsAsync("#plain");

        await OpenPaletteAsync();
        await TypeAsync("op set");
        await ExpectFirstItemAsync("open-settings");
        await Expect(Marks(Label("open-settings"))).ToHaveCountAsync(2);
        await AssertNoAxeViolationsAsync("dialog[data-bit-cpl='dialog']");
    }

    /// <summary>
    /// In a right-to-left line the first word is on the right: the mark on the second word lies to its left.
    /// </summary>
    private static async Task AssertMarkIsLeftOfTheFirstWordAsync(ILocator scope)
    {
        var edges = await scope.EvaluateAsync<double[]>(
            $$"""
            e => {
              const mark = e.querySelector("{{Mark.Replace("\"", "\\\"")}}");
              const walker = document.createTreeWalker(e, NodeFilter.SHOW_TEXT);
              let first = null;
              while (walker.nextNode()) { if (walker.currentNode.textContent.trim().length > 0 && !mark.contains(walker.currentNode)) { first = walker.currentNode; break; } }
              const range = document.createRange();
              range.selectNodeContents(first);
              return [mark.getBoundingClientRect().right, range.getBoundingClientRect().left];
            }
            """);

        Assert.IsTrue(edges[0] <= edges[1] + 1, $"right to left, the mark (right edge {edges[0]}) is not left of the first word (left edge {edges[1]})");
    }
}
