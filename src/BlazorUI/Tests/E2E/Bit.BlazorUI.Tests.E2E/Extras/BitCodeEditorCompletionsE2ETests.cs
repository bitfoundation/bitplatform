namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of BitCodeEditor's completions (BL-50 §11, §12) on <c>/e2e/code-editor</c>: typing a word offering the
/// keywords and the code's own words filtered as it goes on, with the text area pointing at the active option; Up, Down,
/// Enter and Tab; Escape closing the list as a claimed key; Ctrl+Space; the list closing as the caret leaves the word; a
/// click accepting; a provider asked after typing and at a trigger character; an answer the typing moved past dropped;
/// completions turned off; and an axe scan.
/// </summary>
[TestClass]
[E2ERetry]
public class BitCodeEditorCompletionsE2ETests : E2ETestBase
{
    private const string Route = "/e2e/code-editor";

    private ILocator Input(string id) => Page.Locator($"#{id} .bit-cde-inp");

    private ILocator List(string id) => Page.Locator($"#{id} .bit-cde-cmp");

    private ILocator Labels(string id) => Page.Locator($"#{id} .bit-cde-cop .bit-cde-clb");

    private ILocator Option(string id, int index) => Page.Locator($"#{id} .bit-cde-cop").Nth(index);

    // Puts the focus in an editor with the caret at an offset (its end for -1), its text left as it is.
    private Task CaretAsync(string id, int offset = -1) => Input(id).EvaluateAsync(@"(t, o) => {
            t.focus();
            const at = o < 0 ? t.value.length : o;
            t.setSelectionRange(at, at);
            document.dispatchEvent(new Event('selectionchange'));
        }", offset);

    [TestMethod]
    public async Task Typing_OffersTheCodesWordsFilteredAsItGoesOn()
    {
        await OpenAsync(Route);

        await CaretAsync("cde-cmp");
        await Page.Keyboard.TypeAsync("mes");
        await Expect(List("cde-cmp")).ToBeVisibleAsync();
        await Expect(Labels("cde-cmp")).ToHaveTextAsync(["message", "messageLength"]);

        // The text area points at the active option, which is the first.
        var first = await Option("cde-cmp", 0).GetAttributeAsync("id");
        await Expect(Input("cde-cmp")).ToHaveAttributeAsync("aria-activedescendant", first!);
        await Expect(Input("cde-cmp")).ToHaveAttributeAsync("aria-controls", (await Page.Locator("#cde-cmp .bit-cde-cml").GetAttributeAsync("id"))!);
        await Expect(Option("cde-cmp", 0)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Input("cde-cmp")).ToBeFocusedAsync();

        await Page.Keyboard.TypeAsync("sageL");
        await Expect(Labels("cde-cmp")).ToHaveTextAsync(["messageLength"]);

        await Page.Keyboard.PressAsync("Enter");
        await Expect(List("cde-cmp")).ToBeHiddenAsync();
        await Expect(Input("cde-cmp")).ToHaveValueAsync("var message = 1;\nvar messageLength = 2;\nmessageLength");
        await Expect(Page.Locator("#cde-cmp-value")).ToContainTextAsync("2;\nmessageLength");
        await Expect(Input("cde-cmp")).Not.ToHaveAttributeAsync("aria-activedescendant", new System.Text.RegularExpressions.Regex(".*"));
    }

    [TestMethod]
    public async Task ArrowsMove_TabAccepts_AndEscapeClosesAsAClaimedKey()
    {
        await OpenAsync(Route);
        await Page.EvaluateAsync("() => { window.__escClaims = []; document.addEventListener('keydown', e => { if (e.key === 'Escape') window.__escClaims.push(e.defaultPrevented); }); }");

        await CaretAsync("cde-cmp");
        await Page.Keyboard.TypeAsync("me");
        await Expect(Labels("cde-cmp")).ToHaveTextAsync(["message", "messageLength"]);

        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Option("cde-cmp", 1)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Option("cde-cmp", 0)).ToHaveAttributeAsync("aria-selected", "false");
        await Expect(Input("cde-cmp")).ToHaveAttributeAsync("aria-activedescendant", (await Option("cde-cmp", 1).GetAttributeAsync("id"))!);
        // Round past the end.
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Option("cde-cmp", 0)).ToHaveAttributeAsync("aria-selected", "true");
        await Page.Keyboard.PressAsync("ArrowUp");
        await Expect(Option("cde-cmp", 1)).ToHaveAttributeAsync("aria-selected", "true");

        await Page.Keyboard.PressAsync("Tab");
        await Expect(Input("cde-cmp")).ToHaveValueAsync("var message = 1;\nvar messageLength = 2;\nmessageLength");
        await Expect(Input("cde-cmp")).ToBeFocusedAsync();

        // Escape closes the list, claimed; the press after it is not.
        await Page.Keyboard.TypeAsync(" me");
        await Expect(List("cde-cmp")).ToBeVisibleAsync();
        await Expect(Input("cde-cmp")).ToHaveAttributeAsync("data-bit-esc", "claim");
        await Page.Keyboard.PressAsync("Escape");
        await Expect(List("cde-cmp")).ToBeHiddenAsync();
        await Page.Keyboard.PressAsync("Escape");
        CollectionAssert.AreEqual(new[] { true, false }, await Page.EvaluateAsync<bool[]>("() => window.__escClaims"));
    }

    [TestMethod]
    public async Task CtrlSpace_OffersSuggestionsAndTheCaretLeavingTheWordClosesThem()
    {
        await OpenAsync(Route);

        await CaretAsync("cde-cmp", 4);
        await Page.Keyboard.PressAsync("Control+Space");
        await Expect(List("cde-cmp")).ToBeVisibleAsync();
        await Expect(Page.Locator("#cde-cmp .bit-cde-cop[data-index]").First).ToBeVisibleAsync();

        // A keyword is offered with its kind's icon.
        await Page.Keyboard.TypeAsync("whil");
        await Expect(Labels("cde-cmp")).ToHaveTextAsync(["while"]);
        await Expect(Page.Locator("#cde-cmp .bit-cde-cki").First).ToHaveAttributeAsync("data-kind", "keyword");

        await Page.Keyboard.PressAsync("ArrowLeft");
        await Page.Keyboard.PressAsync("ArrowLeft");
        await Page.Keyboard.PressAsync("ArrowLeft");
        await Page.Keyboard.PressAsync("ArrowLeft");
        await Page.Keyboard.PressAsync("ArrowLeft");
        await Expect(List("cde-cmp")).ToBeHiddenAsync();
    }

    [TestMethod]
    public async Task AClick_AcceptsASuggestionAndKeepsTheFocus()
    {
        await OpenAsync(Route);

        await CaretAsync("cde-cmp");
        await Page.Keyboard.TypeAsync("me");
        await Option("cde-cmp", 1).ClickAsync();

        await Expect(Input("cde-cmp")).ToHaveValueAsync("var message = 1;\nvar messageLength = 2;\nmessageLength");
        await Expect(Input("cde-cmp")).ToBeFocusedAsync();
        await Expect(List("cde-cmp")).ToBeHiddenAsync();
    }

    [TestMethod]
    public async Task TheProvider_IsAskedAfterTypingAndAtATriggerCharacter()
    {
        await OpenAsync(Route);

        await CaretAsync("cde-cmp-sql");
        await Page.Keyboard.TypeAsync("ord");
        await Expect(Labels("cde-cmp-sql")).ToHaveTextAsync(["orders"]);
        // The active suggestion's documentation is the note under the list, and that option's description.
        var note = Page.Locator("#cde-cmp-sql .bit-cde-cdc");
        await Expect(note).ToHaveTextAsync("The orders table.");
        await Expect(Option("cde-cmp-sql", 0)).ToHaveAttributeAsync("aria-describedby", (await note.GetAttributeAsync("id"))!);

        await Page.Keyboard.PressAsync("Enter");
        await Expect(Input("cde-cmp-sql")).ToHaveValueAsync("SELECT *\nFROM orders");

        // A dot asks at once, for the columns.
        await Page.Keyboard.TypeAsync(".");
        await Expect(Labels("cde-cmp-sql")).ToHaveTextAsync(["id", "customer_id", "total"]);
        await Page.Keyboard.TypeAsync("to");
        await Expect(Labels("cde-cmp-sql")).ToHaveTextAsync(["total"]);
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Input("cde-cmp-sql")).ToHaveValueAsync("SELECT *\nFROM orders.total");
    }

    [TestMethod]
    public async Task AnAnswerTheTypingMovedPast_IsDropped()
    {
        await OpenAsync(Route);

        // Asked at once, with an answer that takes 600 ms; the space typed meanwhile leaves the word.
        await CaretAsync("cde-cmp-slow");
        await Page.Keyboard.TypeAsync("ab ");
        await Page.WaitForTimeoutAsync(1200);
        await Expect(List("cde-cmp-slow")).ToBeHiddenAsync();

        // Waited for, the answer is shown, filtered by what was typed since.
        await Page.Keyboard.TypeAsync("cd");
        await Expect(Labels("cde-cmp-slow")).ToHaveTextAsync(["cdx", "cdy"]);
    }

    [TestMethod]
    public async Task WithShowCompletionsOff_NothingIsOffered()
    {
        await OpenAsync(Route);

        await Expect(Page.Locator("#cde-cmp-off .bit-cde-cmp")).ToHaveCountAsync(0);
        await Expect(Input("cde-cmp-off")).Not.ToHaveAttributeAsync("aria-autocomplete", "list");

        await CaretAsync("cde-cmp-off");
        await Page.Keyboard.TypeAsync("va");
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Input("cde-cmp-off")).ToHaveValueAsync("va\n");
    }

    [TestMethod]
    public async Task Axe_TheOpenListHasNoWcagAOrAAViolation()
    {
        await OpenAsync(Route);

        await CaretAsync("cde-cmp-sql");
        await Page.Keyboard.TypeAsync("cu");
        await Expect(Labels("cde-cmp-sql")).ToHaveTextAsync(["customers"]);
        await AssertNoAxeViolationsAsync("#completions");
    }
}
