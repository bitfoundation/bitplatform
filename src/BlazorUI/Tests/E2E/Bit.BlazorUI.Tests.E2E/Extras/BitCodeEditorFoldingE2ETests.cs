using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of BitCodeEditor's folding (BL-50 §9, §12) on <c>/e2e/code-editor</c>: Ctrl+Shift+[ folding the
/// innermost range at the caret into a placeholder, with the gutter numbering the document's lines and the live region
/// saying it, and Ctrl+Shift+] unfolding it; typing and undo working on the document with the fold kept; a command over a
/// fold unfolding it first; Backspace after a placeholder and a click on it unfolding; a copy and a cut across a fold
/// carrying the folded text; a search match inside a fold unfolding it; the gutter's markers; YAML, Markdown and an app's
/// ranges; FoldAllAsync and UnfoldAllAsync; folding turned off; and an axe scan.
/// </summary>
/// <remarks>
/// The C# code is "class A\n{\n    void F()\n    {\n        var x = 1;\n    }\n}\nend": the braces of line 2 close on line 7,
/// and those of line 4 (at offset 27) on line 6 (at 52).
/// </remarks>
[TestClass]
[E2ERetry]
public class BitCodeEditorFoldingE2ETests : E2ETestBase
{
    private const string Route = "/e2e/code-editor";
    private const string Code = "class A\n{\n    void F()\n    {\n        var x = 1;\n    }\n}\nend";
    private const string Folded = "class A\n{\n    void F()\n    {\u22EF}\n}\nend";

    private ILocator Input(string id) => Page.Locator($"#{id} .bit-cde-inp");

    private ILocator Numbers(string id) => Page.Locator($"#{id} .bit-cde-lno");

    private ILocator Live(string id) => Page.Locator($"#{id} .bit-cde-ann");

    private ILocator Value => Page.Locator("#cde-fold-value");

    private static string Mod => OperatingSystem.IsMacOS() ? "Meta" : "Control";

    private Task CaretAsync(string id, int start, int end = -1) => Input(id).EvaluateAsync(@"(t, [s, e]) => {
            t.focus();
            t.setSelectionRange(s, e < 0 ? s : e);
            document.dispatchEvent(new Event('selectionchange'));
        }", new object[] { start, end });

    private async Task FoldInnerAsync()
    {
        await CaretAsync("cde-fold", 30);
        await Page.Keyboard.PressAsync($"{Mod}+Shift+BracketLeft");
        await Expect(Input("cde-fold")).ToHaveValueAsync(Folded);
    }

    [TestMethod]
    public async Task CtrlShiftBrackets_FoldTheInnermostRangeAndUnfoldIt()
    {
        await OpenAsync(Route);

        await FoldInnerAsync();
        // The document is the value still, and the gutter numbers its lines, skipping the folded ones.
        await Expect(Value).ToHaveTextAsync(Code);
        await Expect(Numbers("cde-fold")).ToHaveTextAsync(["1", "2", "3", "4", "7", "8"]);
        await Expect(Numbers("cde-fold").Nth(3)).ToHaveAttributeAsync("data-fold", "closed");
        await Expect(Page.Locator("#cde-fold .bit-cde-fph")).ToHaveTextAsync("\u22EF");
        await Expect(Live("cde-fold")).ToHaveTextAsync("Folded lines 4 to 6");

        await Page.Keyboard.PressAsync($"{Mod}+Shift+BracketRight");
        await Expect(Input("cde-fold")).ToHaveValueAsync(Code);
        await Expect(Numbers("cde-fold")).ToHaveTextAsync(["1", "2", "3", "4", "5", "6", "7", "8"]);
        await Expect(Live("cde-fold")).ToHaveTextAsync("Unfolded lines 4 to 6");
        await Expect(Page.Locator("#cde-fold .bit-cde-fph")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task TypingAndUndo_WorkOnTheDocumentAndKeepTheFold()
    {
        await OpenAsync(Route);

        await FoldInnerAsync();
        await CaretAsync("cde-fold", Folded.Length);
        await Page.Keyboard.TypeAsync("!");
        await Expect(Input("cde-fold")).ToHaveValueAsync(Folded + "!");
        await Expect(Value).ToHaveTextAsync(Code + "!");

        // Typing before the fold moves it on.
        await CaretAsync("cde-fold", 0);
        await Page.Keyboard.TypeAsync("x");
        await Expect(Input("cde-fold")).ToHaveValueAsync("x" + Folded + "!");
        await Expect(Value).ToHaveTextAsync("x" + Code + "!");

        await Page.Keyboard.PressAsync($"{Mod}+z");
        await Expect(Value).ToHaveTextAsync(Code + "!");
        await Expect(Input("cde-fold")).ToHaveValueAsync(Folded + "!");
        await Page.Keyboard.PressAsync($"{Mod}+z");
        await Expect(Value).ToHaveTextAsync(Code);
        await Expect(Input("cde-fold")).ToHaveValueAsync(Folded);
    }

    [TestMethod]
    public async Task ACommandOverAFold_UnfoldsItFirstAndActsOnTheWholeText()
    {
        await OpenAsync(Route);

        await FoldInnerAsync();
        await CaretAsync("cde-fold", 23);
        await Page.Keyboard.PressAsync($"{Mod}+Slash");

        await Expect(Input("cde-fold")).ToHaveValueAsync("class A\n{\n    void F()\n    // {\n        var x = 1;\n    }\n}\nend");
        await Expect(Value).ToHaveTextAsync("class A\n{\n    void F()\n    // {\n        var x = 1;\n    }\n}\nend");
    }

    [TestMethod]
    public async Task BackspaceAfterThePlaceholderAndAClickOnIt_Unfold()
    {
        await OpenAsync(Route);

        await FoldInnerAsync();
        await CaretAsync("cde-fold", 29);
        await Page.Keyboard.PressAsync("Backspace");
        await Expect(Input("cde-fold")).ToHaveValueAsync(Code);
        await Expect(Value).ToHaveTextAsync(Code);

        await FoldInnerAsync();
        // The pointer reaches only what is in view (WebKit's focus does not scroll the text area to it).
        await Input("cde-fold").ScrollIntoViewIfNeededAsync();
        var box = (await Page.Locator("#cde-fold .bit-cde-fph").BoundingBoxAsync())!;
        await Page.Mouse.ClickAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
        await Expect(Input("cde-fold")).ToHaveValueAsync(Code);
    }

    [TestMethod]
    public async Task ACopyAndACutAcrossAFold_CarryTheFoldedText()
    {
        await OpenAsync(Route);

        await FoldInnerAsync();
        // Line 4 of the projection, "    {⋯}", whole.
        await CaretAsync("cde-fold", 23, 30);
        var copied = await Input("cde-fold").EvaluateAsync<string>(@"t => {
            const e = new ClipboardEvent('copy', { clipboardData: new DataTransfer(), bubbles: true, cancelable: true });
            t.dispatchEvent(e);
            return e.clipboardData.getData('text/plain');
        }");
        Assert.AreEqual("    {\n        var x = 1;\n    }", copied);

        var cut = await Input("cde-fold").EvaluateAsync<string>(@"t => {
            const e = new ClipboardEvent('cut', { clipboardData: new DataTransfer(), bubbles: true, cancelable: true });
            t.dispatchEvent(e);
            return e.clipboardData.getData('text/plain');
        }");
        Assert.AreEqual("    {\n        var x = 1;\n    }", cut);
        await Expect(Input("cde-fold")).ToHaveValueAsync("class A\n{\n    void F()\n\n}\nend");
        await Expect(Value).ToHaveTextAsync("class A\n{\n    void F()\n\n}\nend");

        // Undone, the text comes back whole.
        await Page.Keyboard.PressAsync($"{Mod}+z");
        await Expect(Input("cde-fold")).ToHaveValueAsync(Code);
    }

    [TestMethod]
    public async Task ASearchMatchInsideAFold_UnfoldsIt()
    {
        await OpenAsync(Route);

        await FoldInnerAsync();
        await Page.Keyboard.PressAsync($"{Mod}+f");
        await Page.Keyboard.TypeAsync("var x");

        await Expect(Page.Locator("#cde-fold .bit-cde-scn")).ToHaveTextAsync("1 of 1");
        await Expect(Input("cde-fold")).ToHaveValueAsync(Code);
        CollectionAssert.AreEqual(new[] { 37, 42 }, await Input("cde-fold").EvaluateAsync<int[]>("t => [t.selectionStart, t.selectionEnd]"));
    }

    [TestMethod]
    public async Task TheGuttersMarkers_FoldAndUnfold()
    {
        await OpenAsync(Route);

        await Input("cde-fold").ScrollIntoViewIfNeededAsync();
        var marker = Numbers("cde-fold").Nth(1);
        await Expect(marker).ToHaveAttributeAsync("data-fold", "open");
        await Expect(Numbers("cde-fold").Nth(0)).Not.ToHaveAttributeAsync("data-fold", new Regex(".*"));

        await marker.ClickAsync();
        await Expect(Input("cde-fold")).ToHaveValueAsync("class A\n{\u22EF}\nend");
        await Expect(Numbers("cde-fold")).ToHaveTextAsync(["1", "2", "8"]);

        await Numbers("cde-fold").Nth(1).ClickAsync();
        await Expect(Input("cde-fold")).ToHaveValueAsync(Code);
    }

    [TestMethod]
    public async Task FoldAllAndUnfoldAll_FoldTheOutermostRanges()
    {
        await OpenAsync(Route);

        await Page.Locator("#cde-fold-all").ClickAsync();
        await Expect(Input("cde-fold")).ToHaveValueAsync("class A\n{\u22EF}\nend");
        await Expect(Value).ToHaveTextAsync(Code);

        await Page.Locator("#cde-unfold-all").ClickAsync();
        await Expect(Input("cde-fold")).ToHaveValueAsync(Code);
    }

    [TestMethod]
    public async Task YamlMarkdownAndAnAppsRanges_AreFoldedByTheirLines()
    {
        await OpenAsync(Route);

        await CaretAsync("cde-fold-yaml", 5);
        await Page.Keyboard.PressAsync($"{Mod}+Shift+BracketLeft");
        await Expect(Input("cde-fold-yaml")).ToHaveValueAsync("a:\u22EF\nd: 3");

        await Page.Locator("#cde-fold-md-all").ClickAsync();
        await Expect(Input("cde-fold-md")).ToHaveValueAsync("# One\u22EF\n# Three");

        // FoldRanges 2 to 4: line 2 stays, lines 3 and 4 are hidden.
        await CaretAsync("cde-fold-app", 2);
        await Page.Keyboard.PressAsync($"{Mod}+Shift+BracketLeft");
        await Expect(Input("cde-fold-app")).ToHaveValueAsync("a\nb\u22EF\ne");
    }

    [TestMethod]
    public async Task WithFoldingOff_NothingFolds()
    {
        await OpenAsync(Route);

        await Expect(Page.Locator("#cde-fold-off .bit-cde-lno[data-fold]")).ToHaveCountAsync(0);
        await CaretAsync("cde-fold-off", 30);
        await Page.Keyboard.PressAsync($"{Mod}+Shift+BracketLeft");
        await Expect(Input("cde-fold-off")).ToHaveValueAsync(Code);
    }

    [TestMethod]
    public async Task Axe_AFoldedEditorHasNoWcagAOrAAViolation()
    {
        await OpenAsync(Route);

        await FoldInnerAsync();
        await AssertNoAxeViolationsAsync("#folding");
    }
}
