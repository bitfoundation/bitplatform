using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of BitCodeEditor's indentation and brackets (BL-50 §6, §7, §12) on <c>/e2e/code-editor</c>: Tab and
/// Shift+Tab at a caret and over lines, Ctrl+] and Ctrl+[, the Escape-then-Tab way out and TabIndents off, Enter keeping
/// and adding indentation (after a bracket, a YAML colon, an opened tag) and splitting a pair, a closing bracket taking a
/// level off, Backspace to the previous tab stop, auto-closed pairs (closing, stepping over, wrapping, Backspace between
/// them, no quote after a word), the matching bracket marked and gone to, moving and copying lines, toggling comments
/// (a line comment and HTML's block one), each editor-made edit one step of the history, and an axe scan.
/// </summary>
/// <remarks>
/// Each test writes the text it starts from with a caret ("|") or a selection ("«...»") in it, and reads the text back
/// the same way.
/// </remarks>
[TestClass]
[E2ERetry]
public class BitCodeEditorIndentationE2ETests : E2ETestBase
{
    private const string Route = "/e2e/code-editor";

    private ILocator Input(string id) => Page.Locator($"#{id} .bit-cde-inp");

    // The shortcut modifier of the platform the browser runs on, whatever the engine.
    private static string Mod => OperatingSystem.IsMacOS() ? "Meta" : "Control";

    // Puts a text in an editor as typing would (an input event the editor reads), with the caret or selection it marks.
    private async Task SetAsync(string id, string marked)
    {
        var start = marked.IndexOf('«') >= 0 ? marked.IndexOf('«') : marked.IndexOf('|');
        var text = marked.Replace("«", "").Replace("»", "").Replace("|", "");
        var end = marked.IndexOf('»') >= 0 ? marked.IndexOf('»') - 1 : start;
        if (start < 0) start = end = text.Length;

        await Input(id).EvaluateAsync(@"(t, [text, start, end]) => {
            t.focus();
            t.value = text;
            t.dispatchEvent(new Event('input', { bubbles: true }));
            t.setSelectionRange(start, end);
            document.dispatchEvent(new Event('selectionchange'));
        }", new object[] { text, start, end });
    }

    // The editor's text with its caret ("|") or selection ("«...»") marked.
    private Task<string> GetAsync(string id) => Input(id).EvaluateAsync<string>(@"t => {
        const v = t.value, s = t.selectionStart, e = t.selectionEnd;
        return s === e ? v.slice(0, s) + '|' + v.slice(s) : v.slice(0, s) + '«' + v.slice(s, e) + '»' + v.slice(e);
    }");

    private async Task ExpectTextAsync(string id, string marked)
    {
        await Expect(Input(id)).ToHaveValueAsync(marked.Replace("«", "").Replace("»", "").Replace("|", ""));
        Assert.AreEqual(marked, await GetAsync(id));
    }

    [TestMethod]
    public async Task Tab_InsertsTheSpaceToTheNextStopAndShiftTabOutdents()
    {
        await OpenAsync(Route);

        await SetAsync("cde-ind", "ab|");
        await Page.Keyboard.PressAsync("Tab");
        await ExpectTextAsync("cde-ind", "ab  |");
        await Expect(Input("cde-ind")).ToBeFocusedAsync();

        await SetAsync("cde-ind", "    x|");
        await Page.Keyboard.PressAsync("Shift+Tab");
        await ExpectTextAsync("cde-ind", "x|");
        await Expect(Output("cde-ind-value")).ToHaveTextAsync("x");
    }

    [TestMethod]
    public async Task Tab_OverSeveralLinesIndentsThemAndKeepsThemSelected()
    {
        await OpenAsync(Route);

        await SetAsync("cde-ind", "«a\n\nb»\nc");
        await Page.Keyboard.PressAsync("Tab");
        await ExpectTextAsync("cde-ind", "    «a\n\n    b»\nc");

        await Page.Keyboard.PressAsync("Shift+Tab");
        await ExpectTextAsync("cde-ind", "«a\n\nb»\nc");

        await Page.Keyboard.PressAsync($"{Mod}+BracketRight");
        await ExpectTextAsync("cde-ind", "    «a\n\n    b»\nc");
        await Page.Keyboard.PressAsync($"{Mod}+BracketLeft");
        await ExpectTextAsync("cde-ind", "«a\n\nb»\nc");
    }

    [TestMethod]
    public async Task EscapeThenTab_MovesTheFocusOn()
    {
        await OpenAsync(Route);

        await SetAsync("cde-ind", "x|");
        await Page.Keyboard.PressAsync("Escape");
        await Page.Keyboard.PressAsync("Tab");

        await Expect(Page.Locator("#cde-ind-after")).ToBeFocusedAsync();
        await Expect(Input("cde-ind")).ToHaveValueAsync("x");

        // Back in, Tab indents again: the way out is armed by the Escape just before it only.
        await Input("cde-ind").FocusAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Page.Keyboard.PressAsync("ArrowLeft");
        await Page.Keyboard.PressAsync("Tab");
        await Expect(Input("cde-ind")).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task WithTabIndentsOff_TabMovesTheFocusAndTheBracketsAreNotClosed()
    {
        await OpenAsync(Route);

        await SetAsync("cde-notab", "|");
        await Page.Keyboard.TypeAsync("f(");
        await ExpectTextAsync("cde-notab", "f(|");

        await Page.Keyboard.PressAsync("Tab");
        await Expect(Page.Locator("#cde-notab-after")).ToBeFocusedAsync();

        // Ctrl+] still indents, with a tab character since InsertSpaces is off.
        await SetAsync("cde-notab", "a|");
        await Page.Keyboard.PressAsync($"{Mod}+BracketRight");
        await ExpectTextAsync("cde-notab", "\ta|");
    }

    [TestMethod]
    public async Task AReadOnlyEditor_LeavesTabToTheBrowser()
    {
        await OpenAsync(Route);

        await Input("cde-readonly").FocusAsync();
        await Page.Keyboard.PressAsync("Tab");

        await Expect(Input("cde-readonly")).Not.ToBeFocusedAsync();
        await Expect(Input("cde-readonly")).ToHaveValueAsync("port: 8080");
    }

    [TestMethod]
    public async Task Enter_KeepsTheIndentationAndAddsALevelAfterAnOpeningBracket()
    {
        await OpenAsync(Route);

        await SetAsync("cde-ind", "    int x;|");
        await Page.Keyboard.PressAsync("Enter");
        await ExpectTextAsync("cde-ind", "    int x;\n    |");

        await SetAsync("cde-ind", "if (a) {|");
        await Page.Keyboard.PressAsync("Enter");
        await ExpectTextAsync("cde-ind", "if (a) {\n    |");

        // Between a bracket and its partner, the closing one goes on a line of its own.
        await SetAsync("cde-ind", "  void F() {|}");
        await Page.Keyboard.PressAsync("Enter");
        await ExpectTextAsync("cde-ind", "  void F() {\n      |\n  }");
        await Expect(Output("cde-ind-value")).ToHaveTextAsync("void F() {\n      \n  }");

        // At the start of a line there is nothing to keep or add: the line moves down as it is.
        await SetAsync("cde-ind", "a\n|b");
        await Page.Keyboard.PressAsync("Enter");
        await ExpectTextAsync("cde-ind", "a\n\n|b");
        await SetAsync("cde-ind", "|x");
        await Page.Keyboard.PressAsync("Enter");
        await ExpectTextAsync("cde-ind", "\n|x");
    }

    [TestMethod]
    public async Task AClosingBracket_TypedFirstOnItsLineTakesALevelOff()
    {
        await OpenAsync(Route);

        await SetAsync("cde-ind", "{\n    x;\n    |");
        await Page.Keyboard.TypeAsync("}");

        await ExpectTextAsync("cde-ind", "{\n    x;\n}|");
    }

    [TestMethod]
    public async Task Enter_IndentsAfterAYamlColonAndBetweenHtmlTags()
    {
        await OpenAsync(Route);

        await SetAsync("cde-yaml", "jobs:|");
        await Page.Keyboard.PressAsync("Enter");
        await ExpectTextAsync("cde-yaml", "jobs:\n  |");

        await SetAsync("cde-html", "<div class=\"a\">|</div>");
        await Page.Keyboard.PressAsync("Enter");
        await ExpectTextAsync("cde-html", "<div class=\"a\">\n    |\n</div>");

        // A void element and a self-closed one add no level.
        await SetAsync("cde-html", "<br>|");
        await Page.Keyboard.PressAsync("Enter");
        await ExpectTextAsync("cde-html", "<br>\n|");
    }

    [TestMethod]
    public async Task Backspace_InTheIndentationGoesBackToThePreviousTabStop()
    {
        await OpenAsync(Route);

        await SetAsync("cde-ind", "      |x");
        await Page.Keyboard.PressAsync("Backspace");
        await ExpectTextAsync("cde-ind", "    |x");
        await Page.Keyboard.PressAsync("Backspace");
        await ExpectTextAsync("cde-ind", "|x");
    }

    [TestMethod]
    public async Task Pairs_AreClosedSteppedOverAndTakenAwayTogether()
    {
        await OpenAsync(Route);

        await SetAsync("cde-ind", "|");
        await Page.Keyboard.TypeAsync("f(");
        await ExpectTextAsync("cde-ind", "f(|)");

        await Page.Keyboard.TypeAsync("\"");
        await ExpectTextAsync("cde-ind", "f(\"|\")");
        await Page.Keyboard.TypeAsync("a\"");
        await ExpectTextAsync("cde-ind", "f(\"a\"|)");
        await Page.Keyboard.TypeAsync(")");
        await ExpectTextAsync("cde-ind", "f(\"a\")|");
        await Expect(Output("cde-ind-value")).ToHaveTextAsync("f(\"a\")");

        await SetAsync("cde-ind", "x = [|]");
        await Page.Keyboard.PressAsync("Backspace");
        await ExpectTextAsync("cde-ind", "x = |");

        // A quote after a word (an apostrophe) is not closed, nor is a bracket typed before a word.
        await SetAsync("cde-ind", "it|");
        await Page.Keyboard.TypeAsync("'");
        await ExpectTextAsync("cde-ind", "it'|");
        await SetAsync("cde-ind", "|word");
        await Page.Keyboard.TypeAsync("(");
        await ExpectTextAsync("cde-ind", "(|word");
    }

    [TestMethod]
    public async Task APair_TypedOverASelectionWrapsIt()
    {
        await OpenAsync(Route);

        await SetAsync("cde-ind", "x = «a + b»;");
        await Page.Keyboard.TypeAsync("(");
        await ExpectTextAsync("cde-ind", "x = («a + b»);");

        await Page.Keyboard.TypeAsync("\"");
        await ExpectTextAsync("cde-ind", "x = (\"«a + b»\");");
    }

    [TestMethod]
    public async Task TheBracketAtTheCaret_AndItsPartnerAreMarkedAndGoneTo()
    {
        await OpenAsync(Route);

        await SetAsync("cde-ind", "if (a) {\n    f(\"(\");\n}|");
        var marks = Page.Locator("#cde-ind .bit-cde-brk");
        await Expect(marks).ToHaveCountAsync(2);
        await Expect(marks).ToHaveTextAsync(["{", "}"]);

        // The bracket inside the string is text: the pair around it is still matched.
        // Offset 15 is right after the "(" of f(.
        await Input("cde-ind").EvaluateAsync("t => { t.setSelectionRange(15, 15); document.dispatchEvent(new Event('selectionchange')); }");
        await Expect(marks).ToHaveCountAsync(2);
        await Expect(marks).ToHaveTextAsync(["(", ")"]);

        await Page.Keyboard.PressAsync($"{Mod}+Shift+Backslash");
        Assert.AreEqual("if (a) {\n    f(\"(\")|;\n}", await GetAsync("cde-ind"));

        // A caret next to no bracket marks nothing.
        await Input("cde-ind").EvaluateAsync("t => { t.setSelectionRange(1, 1); document.dispatchEvent(new Event('selectionchange')); }");
        await Expect(marks).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AltArrows_MoveTheLinesAndShiftAltArrowsCopyThem()
    {
        await OpenAsync(Route);

        await SetAsync("cde-ind", "a\nb|\nc");
        await Page.Keyboard.PressAsync("Alt+ArrowUp");
        await ExpectTextAsync("cde-ind", "b|\na\nc");

        await Page.Keyboard.PressAsync("Alt+ArrowDown");
        await Page.Keyboard.PressAsync("Alt+ArrowDown");
        await ExpectTextAsync("cde-ind", "a\nc\nb|");

        // Moving past the last line does nothing.
        await Page.Keyboard.PressAsync("Alt+ArrowDown");
        await ExpectTextAsync("cde-ind", "a\nc\nb|");

        await SetAsync("cde-ind", "x|\ny");
        await Page.Keyboard.PressAsync("Shift+Alt+ArrowDown");
        await ExpectTextAsync("cde-ind", "x\nx|\ny");
        await Expect(Output("cde-ind-value")).ToHaveTextAsync("x\nx\ny");
    }

    [TestMethod]
    public async Task CtrlSlash_TogglesALineCommentAndHtmlsBlockComment()
    {
        await OpenAsync(Route);

        await SetAsync("cde-ind", "    «a;\n      b;»");
        await Page.Keyboard.PressAsync($"{Mod}+Slash");
        await ExpectTextAsync("cde-ind", "    // «a;\n    //   b;»");
        await Expect(Page.Locator("#cde-ind .bit-cde-cmt")).ToHaveCountAsync(2);

        await Page.Keyboard.PressAsync($"{Mod}+Slash");
        await ExpectTextAsync("cde-ind", "    «a;\n      b;»");

        await SetAsync("cde-html", "<p>|x</p>");
        await Page.Keyboard.PressAsync($"{Mod}+Slash");
        await Expect(Input("cde-html")).ToHaveValueAsync("<!-- <p>x</p> -->");
        await Page.Keyboard.PressAsync($"{Mod}+Slash");
        await Expect(Input("cde-html")).ToHaveValueAsync("<p>x</p>");
    }

    [TestMethod]
    public async Task AnEditTheEditorMakes_IsOneStepOfTheHistory()
    {
        await OpenAsync(Route);

        await SetAsync("cde-ind", "«a\nb»");
        await Page.Keyboard.PressAsync("Tab");
        await ExpectTextAsync("cde-ind", "    «a\n    b»");

        await Page.Keyboard.PressAsync($"{Mod}+z");
        await ExpectTextAsync("cde-ind", "«a\nb»");
        await Page.Keyboard.PressAsync($"{Mod}+y");
        await ExpectTextAsync("cde-ind", "    «a\n    b»");
        await Expect(Output("cde-ind-value")).ToHaveTextAsync("a\n    b");
    }

    [TestMethod]
    public async Task Axe_TheEditorsOfThisSectionHaveNoWcagAOrAAViolation()
    {
        await OpenAsync(Route);

        await SetAsync("cde-ind", "f(|)");
        await Expect(Page.Locator("#cde-ind .bit-cde-brk")).ToHaveCountAsync(2);
        await AssertNoAxeViolationsAsync("#indent");
    }

    private ILocator Output(string id) => Page.Locator($"#{id}");
}
