namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of BitCodeEditor's search and replace (BL-50 §8, §12) on <c>/e2e/code-editor</c>: Ctrl+F opening the
/// panel filled with the selection and marking the matches, Enter / Shift+Enter and F3 stepping through them, the search
/// following what is typed and the toggles (whole word, match case, an invalid expression), Escape closing the panel back
/// to the text area as a claimed key, Ctrl+H replacing one match and then all of them as one step of the history, the
/// matches found again after an edit, the selected match scrolled into view, a read-only editor finding with no replace
/// box, FindAsync / ReplaceAsync / ReplaceAllAsync driving the same search with no panel, and an axe scan.
/// </summary>
/// <remarks>
/// The code searched holds "item" seven times, three of them as a whole word: at 4, 11 (items), 34, 42 (items), 53, 64
/// (itemCount) and 76 (items).
/// </remarks>
[TestClass]
[E2ERetry]
public class BitCodeEditorSearchE2ETests : E2ETestBase
{
    private const string Route = "/e2e/code-editor";
    private const string Code = "var item = items[0];\nforeach (var item in items) Use(item);\nvar itemCount = items.Count;";

    private ILocator Input(string id) => Page.Locator($"#{id} .bit-cde-inp");

    private ILocator Panel(string id) => Page.Locator($"#{id} .bit-cde-srp");

    private ILocator FindBox(string id) => Page.Locator($"#{id} .bit-cde-sfi");

    private ILocator ReplaceBox(string id) => Page.Locator($"#{id} .bit-cde-sri");

    private ILocator Count(string id) => Page.Locator($"#{id} .bit-cde-scn");

    private ILocator Matches(string id) => Page.Locator($"#{id} .bit-cde-smt");

    private ILocator Current(string id) => Page.Locator($"#{id} .bit-cde-scm");

    private ILocator Output(string id) => Page.Locator($"#{id}");

    // The shortcut modifier of the platform the browser runs on, whatever the engine.
    private static string Mod => OperatingSystem.IsMacOS() ? "Meta" : "Control";

    // Puts the focus in an editor with a selection, its text left as it is.
    private Task SelectAsync(string id, int start, int end) => Input(id).EvaluateAsync(@"(t, [s, e]) => {
            t.focus();
            t.setSelectionRange(s, e);
            document.dispatchEvent(new Event('selectionchange'));
        }", new object[] { start, end });

    private Task<int[]> SelectionAsync(string id) => Input(id).EvaluateAsync<int[]>("t => [t.selectionStart, t.selectionEnd]");

    [TestMethod]
    public async Task CtrlF_OpensThePanelFilledWithTheSelectionAndMarksEveryMatch()
    {
        await OpenAsync(Route);

        await Expect(Panel("cde-srch")).ToBeHiddenAsync();
        await SelectAsync("cde-srch", 4, 8);
        await Page.Keyboard.PressAsync($"{Mod}+f");

        await Expect(Panel("cde-srch")).ToBeVisibleAsync();
        await Expect(FindBox("cde-srch")).ToBeFocusedAsync();
        await Expect(FindBox("cde-srch")).ToHaveValueAsync("item");
        await Expect(Count("cde-srch")).ToHaveTextAsync("1 of 7");
        await Expect(Matches("cde-srch")).ToHaveCountAsync(7);
        await Expect(Current("cde-srch")).ToHaveCountAsync(1);
        await Expect(Current("cde-srch")).ToHaveTextAsync("item");
        // The replace box stays closed for Ctrl+F, and the text area claims the Escape that closes the panel.
        await Expect(Page.Locator("#cde-srch .bit-cde-srr")).ToBeHiddenAsync();
        await Expect(Input("cde-srch")).ToHaveAttributeAsync("data-bit-esc", "claim");
    }

    [TestMethod]
    public async Task EnterShiftEnterAndF3_StepThroughTheMatchesGoingRound()
    {
        await OpenAsync(Route);

        await SelectAsync("cde-srch", 4, 8);
        await Page.Keyboard.PressAsync($"{Mod}+f");
        await Expect(Count("cde-srch")).ToHaveTextAsync("1 of 7");

        await Page.Keyboard.PressAsync("Enter");
        await Expect(Count("cde-srch")).ToHaveTextAsync("2 of 7");
        CollectionAssert.AreEqual(new[] { 11, 15 }, await SelectionAsync("cde-srch"));
        await Expect(FindBox("cde-srch")).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Shift+Enter");
        await Expect(Count("cde-srch")).ToHaveTextAsync("1 of 7");
        await Page.Keyboard.PressAsync("Shift+Enter");
        await Expect(Count("cde-srch")).ToHaveTextAsync("7 of 7");
        CollectionAssert.AreEqual(new[] { 76, 80 }, await SelectionAsync("cde-srch"));

        await Page.Keyboard.PressAsync("F3");
        await Expect(Count("cde-srch")).ToHaveTextAsync("1 of 7");

        await Page.Locator("#cde-srch [data-action=next]").ClickAsync();
        await Expect(Count("cde-srch")).ToHaveTextAsync("2 of 7");
        await Page.Locator("#cde-srch [data-action=previous]").ClickAsync();
        await Expect(Count("cde-srch")).ToHaveTextAsync("1 of 7");
    }

    [TestMethod]
    public async Task TheSearch_FollowsWhatIsTypedAndTheToggles()
    {
        await OpenAsync(Route);

        await SelectAsync("cde-srch", 0, 0);
        await Page.Keyboard.PressAsync($"{Mod}+f");
        await Expect(FindBox("cde-srch")).ToHaveValueAsync("");
        await Expect(Count("cde-srch")).ToHaveTextAsync("");

        await Page.Keyboard.TypeAsync("item");
        await Expect(Count("cde-srch")).ToHaveTextAsync("1 of 7");

        var wholeWord = Page.Locator("#cde-srch [data-option=wholeWord]");
        await wholeWord.ClickAsync();
        await Expect(wholeWord).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Count("cde-srch")).ToHaveTextAsync("1 of 3");
        await Expect(Matches("cde-srch")).ToHaveCountAsync(3);

        await wholeWord.ClickAsync();
        await Page.Locator("#cde-srch [data-option=matchCase]").ClickAsync();
        await FindBox("cde-srch").FillAsync("Item");
        await Expect(Count("cde-srch")).ToHaveTextAsync("No results");
        await Expect(Matches("cde-srch")).ToHaveCountAsync(0);

        // An expression that is not valid marks the box and finds nothing; it never throws.
        await Page.Locator("#cde-srch [data-option=regex]").ClickAsync();
        await FindBox("cde-srch").FillAsync("(item");
        await Expect(Count("cde-srch")).ToHaveTextAsync("Invalid expression");
        await Expect(FindBox("cde-srch")).ToHaveAttributeAsync("aria-invalid", "true");

        await FindBox("cde-srch").FillAsync(@"item\b");
        await Expect(Count("cde-srch")).ToHaveTextAsync("1 of 3");
        await Expect(FindBox("cde-srch")).Not.ToHaveAttributeAsync("aria-invalid", "true");
    }

    [TestMethod]
    public async Task Escape_ClosesThePanelBackToTheTextAreaAsAClaimedKey()
    {
        await OpenAsync(Route);
        await Page.EvaluateAsync("() => { window.__escClaims = []; document.addEventListener('keydown', e => { if (e.key === 'Escape') window.__escClaims.push(e.defaultPrevented); }); }");

        await SelectAsync("cde-srch", 4, 8);
        await Page.Keyboard.PressAsync($"{Mod}+f");
        await Page.Keyboard.PressAsync("Enter");
        await Page.Keyboard.PressAsync("Escape");

        await Expect(Panel("cde-srch")).ToBeHiddenAsync();
        await Expect(Input("cde-srch")).ToBeFocusedAsync();
        CollectionAssert.AreEqual(new[] { 11, 15 }, await SelectionAsync("cde-srch"));
        await Expect(Matches("cde-srch")).ToHaveCountAsync(0);
        await Expect(Input("cde-srch")).Not.ToHaveAttributeAsync("data-bit-esc", "claim");

        // From the text area too: the press that closes the panel is claimed, the one after it is not.
        await Page.Keyboard.PressAsync($"{Mod}+f");
        await Input("cde-srch").FocusAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Expect(Panel("cde-srch")).ToBeHiddenAsync();
        await Page.Keyboard.PressAsync("Escape");

        CollectionAssert.AreEqual(new[] { true, true, false }, await Page.EvaluateAsync<bool[]>("() => window.__escClaims"));
    }

    [TestMethod]
    public async Task CtrlH_ReplacesOneMatchAndThenAllOfThemAsOneStep()
    {
        await OpenAsync(Route);

        await SelectAsync("cde-srch", 0, 0);
        await Page.Keyboard.PressAsync($"{Mod}+h");
        await Expect(Page.Locator("#cde-srch .bit-cde-srr")).ToBeVisibleAsync();
        await Expect(Page.Locator("#cde-srch [data-action=toggle]")).ToHaveAttributeAsync("aria-expanded", "true");

        await Page.Keyboard.TypeAsync("item");
        await ReplaceBox("cde-srch").FillAsync("x");
        await ReplaceBox("cde-srch").PressAsync("Enter");

        var afterOne = "var x = items[0];\nforeach (var item in items) Use(item);\nvar itemCount = items.Count;";
        await Expect(Input("cde-srch")).ToHaveValueAsync(afterOne);
        await Expect(Count("cde-srch")).ToHaveTextAsync("1 of 6");
        CollectionAssert.AreEqual(new[] { 8, 12 }, await SelectionAsync("cde-srch"));

        await Page.Locator("#cde-srch [data-action=replaceAll]").ClickAsync();
        var afterAll = "var x = xs[0];\nforeach (var x in xs) Use(x);\nvar xCount = xs.Count;";
        await Expect(Input("cde-srch")).ToHaveValueAsync(afterAll);
        await Expect(Count("cde-srch")).ToHaveTextAsync("No results");
        await Expect(Output("cde-srch-value")).ToHaveTextAsync(afterAll);

        // Replace all is one step of the history.
        await Input("cde-srch").FocusAsync();
        await Page.Keyboard.PressAsync($"{Mod}+z");
        await Expect(Input("cde-srch")).ToHaveValueAsync(afterOne);
        await Expect(Output("cde-srch-value")).ToHaveTextAsync(afterOne);
    }

    [TestMethod]
    public async Task AnEdit_FindsTheMatchesAgain()
    {
        await OpenAsync(Route);

        await SelectAsync("cde-srch", 4, 8);
        await Page.Keyboard.PressAsync($"{Mod}+f");
        await Expect(Count("cde-srch")).ToHaveTextAsync("1 of 7");

        await SelectAsync("cde-srch", 0, 0);
        await Page.Keyboard.TypeAsync("item ");
        await Expect(Matches("cde-srch")).ToHaveCountAsync(8);
        await Expect(Count("cde-srch")).ToHaveTextAsync("2 of 8");

        // The marks are drawn on the lines that moved too.
        await SelectAsync("cde-srch", 0, 0);
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Matches("cde-srch")).ToHaveCountAsync(8);
        await Expect(Page.Locator("#cde-srch .bit-cde-ln").Nth(2).Locator(".bit-cde-smt")).ToHaveCountAsync(3);
    }

    [TestMethod]
    public async Task TheSelectedMatch_IsScrolledIntoView()
    {
        await OpenAsync(Route);

        var text = string.Join("\n", Enumerable.Range(1, 200).Select(n => $"line {n}")) + "\nneedle";
        await Input("cde-srch").EvaluateAsync(@"(t, text) => {
            t.focus();
            t.value = text;
            t.dispatchEvent(new Event('input', { bubbles: true }));
            t.setSelectionRange(0, 0);
        }", text);

        await Page.Keyboard.PressAsync($"{Mod}+f");
        await Page.Keyboard.TypeAsync("needle");
        await Expect(Count("cde-srch")).ToHaveTextAsync("1 of 1");

        Assert.IsTrue(await Input("cde-srch").EvaluateAsync<double>("t => t.scrollTop") > 0);
        var inView = await Page.EvaluateAsync<bool>(@"() => {
            const t = document.querySelector('#cde-srch .bit-cde-inp').getBoundingClientRect();
            const m = document.querySelector('#cde-srch .bit-cde-scm').getBoundingClientRect();
            return m.top >= t.top && m.bottom <= t.bottom;
        }");
        Assert.IsTrue(inView);
    }

    [TestMethod]
    public async Task AReadOnlyEditor_FindsButHasNoReplaceBox()
    {
        await OpenAsync(Route);

        await SelectAsync("cde-srch-ro", 4, 8);
        await Page.Keyboard.PressAsync($"{Mod}+h");

        await Expect(Panel("cde-srch-ro")).ToBeVisibleAsync();
        await Expect(Count("cde-srch-ro")).ToHaveTextAsync("1 of 7");
        await Expect(Page.Locator("#cde-srch-ro .bit-cde-srr")).ToHaveCountAsync(0);
        await Expect(Input("cde-srch-ro")).ToHaveValueAsync(Code);
    }

    [TestMethod]
    public async Task TheMethods_DriveTheSameSearchWithNoPanel()
    {
        await OpenAsync(Route);

        await Expect(Panel("cde-own")).ToHaveCountAsync(0);
        var status = Output("cde-own-status");

        await Page.Locator("#cde-own-next").ClickAsync();
        await Expect(status).ToHaveTextAsync("1/7 at 4+4");
        await Expect(Matches("cde-own")).ToHaveCountAsync(7);
        await Expect(Current("cde-own")).ToHaveTextAsync("item");
        await Expect(Input("cde-own")).Not.ToBeFocusedAsync();

        await Page.Locator("#cde-own-next").ClickAsync();
        await Expect(status).ToHaveTextAsync("2/7 at 11+4");
        await Page.Locator("#cde-own-prev").ClickAsync();
        await Expect(status).ToHaveTextAsync("1/7 at 4+4");
        await Page.Locator("#cde-own-prev").ClickAsync();
        await Expect(status).ToHaveTextAsync("7/7 at 76+4");

        await Page.Locator("#cde-own-word").ClickAsync();
        await Expect(status).ToHaveTextAsync("1/3 at 4+4");

        await Page.Locator("#cde-own-invalid").ClickAsync();
        await Expect(status).ToHaveTextAsync("0/0 at -1+0 invalid");
        await Expect(Matches("cde-own")).ToHaveCountAsync(0);

        await Page.Locator("#cde-own-clear").ClickAsync();
        await Expect(status).ToHaveTextAsync("0/0 at -1+0");

        // The selection is still the whole word "item" at 4: it is the one replaced, and the next match is selected.
        await Page.Locator("#cde-own-replace").ClickAsync();
        await Expect(Output("cde-own-value")).ToHaveTextAsync("var x = items[0];\nforeach (var item in items) Use(item);\nvar itemCount = items.Count;");
        await Expect(status).ToHaveTextAsync("1/6 at 8+4");

        // A regular expression's replacement names what it captured.
        await Page.Locator("#cde-own-all").ClickAsync();
        await Expect(status).ToHaveTextAsync("replaced 1");
        await Expect(Output("cde-own-value")).ToHaveTextAsync("var x = items[0];\nforeach (var item in items) Use(item);\nvar itemCount = items.Length;");
    }

    [TestMethod]
    public async Task Axe_TheOpenPanelHasNoWcagAOrAAViolation()
    {
        await OpenAsync(Route);

        await SelectAsync("cde-srch", 4, 8);
        await Page.Keyboard.PressAsync($"{Mod}+h");
        await Expect(Count("cde-srch")).ToHaveTextAsync("1 of 7");
        await AssertNoAxeViolationsAsync("#search");
    }
}
