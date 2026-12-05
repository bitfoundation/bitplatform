using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of BitCodeEditor's diagnostics (BL-50 §10, §12) on <c>/e2e/code-editor</c>: each severity underlined
/// in the layer and marked in the gutter, the description saying the counts and the diagnostic at the caret, F8 and
/// Shift+F8 going round the diagnostics with their tooltip and announcement, Escape hiding the tooltip as a claimed key,
/// the diagnostics moving with the edits and going when their text is replaced until the app analyzes again, a list
/// .NET sends for an older batch of edits moved on through the newer ones, the tooltip under the pointer, a read-only
/// editor going round them too, and an axe scan.
/// </summary>
/// <remarks>
/// The code is "var a = 1;\nvar b = c;\nConsole.WriteLine(a);\n// TODO": a warning on "a" at 4, an error on "c" at 19, an
/// info on "Console.WriteLine" at 22 and a hint on "TODO" at 47.
/// </remarks>
[TestClass]
[E2ERetry]
public class BitCodeEditorDiagnosticsE2ETests : E2ETestBase
{
    private const string Route = "/e2e/code-editor";

    private ILocator Input(string id) => Page.Locator($"#{id} .bit-cde-inp");

    private ILocator Marks(string id, string severity) => Page.Locator($"#{id} .bit-cde-dg{severity}");

    private ILocator LineNumber(string id, int index) => Page.Locator($"#{id} .bit-cde-lno").Nth(index);

    private ILocator Words(string id) => Page.Locator($"#{id} .bit-cde-dgd");

    private ILocator Live(string id) => Page.Locator($"#{id} .bit-cde-ann");

    private ILocator Tip(string id) => Page.Locator($"#{id} .bit-cde-dtp");

    // Puts the focus in an editor with a selection, its text left as it is.
    private Task SelectAsync(string id, int start, int end) => Input(id).EvaluateAsync(@"(t, [s, e]) => {
            t.focus();
            t.setSelectionRange(s, e);
            document.dispatchEvent(new Event('selectionchange'));
        }", new object[] { start, end });

    private Task<int[]> SelectionAsync(string id) => Input(id).EvaluateAsync<int[]>("t => [t.selectionStart, t.selectionEnd]");

    [TestMethod]
    public async Task EachSeverity_IsUnderlinedAndMarkedInTheGutter()
    {
        await OpenAsync(Route);

        await Expect(Marks("cde-dgn", "e")).ToHaveTextAsync("c");
        await Expect(Marks("cde-dgn", "w")).ToHaveTextAsync("a");
        await Expect(Marks("cde-dgn", "h")).ToHaveTextAsync("TODO");
        // The info runs over several tokens: its stretches together are its text.
        Assert.AreEqual("Console.WriteLine", await Marks("cde-dgn", "i").EvaluateAllAsync<string>("els => els.map(e => e.textContent).join('')"));

        Assert.AreEqual("wavy", await Marks("cde-dgn", "e").EvaluateAsync<string>("e => getComputedStyle(e).textDecorationStyle"));
        Assert.AreEqual("dotted", await Marks("cde-dgn", "h").EvaluateAsync<string>("e => getComputedStyle(e).textDecorationStyle"));

        await Expect(LineNumber("cde-dgn", 0)).ToHaveAttributeAsync("data-diagnostic", "warning");
        await Expect(LineNumber("cde-dgn", 1)).ToHaveAttributeAsync("data-diagnostic", "error");
        await Expect(LineNumber("cde-dgn", 2)).ToHaveAttributeAsync("data-diagnostic", "info");
        // A hint has no marker.
        await Expect(LineNumber("cde-dgn", 3)).Not.ToHaveAttributeAsync("data-diagnostic", new Regex(".*"));
    }

    [TestMethod]
    public async Task TheDescription_SaysTheCountsAndTheDiagnosticAtTheCaret()
    {
        await OpenAsync(Route);

        var id = await Words("cde-dgn").GetAttributeAsync("id");
        StringAssert.Contains(await Input("cde-dgn").GetAttributeAsync("aria-describedby"), id);

        // A value set from script leaves the caret at its end, at the end of the hint: that one is at the caret.
        await Expect(Words("cde-dgn")).ToHaveTextAsync("Hint on line 4: A note to do. 1 error, 1 warning");

        await SelectAsync("cde-dgn", 0, 0);
        await Expect(Words("cde-dgn")).ToHaveTextAsync("1 error, 1 warning");

        await SelectAsync("cde-dgn", 19, 19);
        await Expect(Words("cde-dgn")).ToHaveTextAsync("Error on line 2: The name 'c' does not exist (CS0103). 1 error, 1 warning");

        await SelectAsync("cde-dgn", 30, 30);
        await Expect(Words("cde-dgn")).ToHaveTextAsync("Info on line 3: Logs to the console. 1 error, 1 warning");

        await SelectAsync("cde-dgn", 0, 0);
        await Expect(Words("cde-dgn")).ToHaveTextAsync("1 error, 1 warning");
    }

    [TestMethod]
    public async Task F8_GoesRoundTheDiagnosticsShowingAndSayingEach()
    {
        await OpenAsync(Route);

        await SelectAsync("cde-dgn", 0, 0);
        await Page.Keyboard.PressAsync("F8");
        CollectionAssert.AreEqual(new[] { 4, 4 }, await SelectionAsync("cde-dgn"));
        await Expect(Live("cde-dgn")).ToHaveTextAsync("Warning on line 1: Make it const");
        await Expect(Tip("cde-dgn")).ToBeVisibleAsync();
        await Expect(Tip("cde-dgn")).ToHaveTextAsync("Warning: Make it const");
        await Expect(Tip("cde-dgn")).ToHaveAttributeAsync("data-severity", "warning");

        await Page.Keyboard.PressAsync("F8");
        CollectionAssert.AreEqual(new[] { 19, 19 }, await SelectionAsync("cde-dgn"));
        await Expect(Live("cde-dgn")).ToHaveTextAsync("Error on line 2: The name 'c' does not exist (CS0103)");
        await Expect(Tip("cde-dgn")).ToHaveTextAsync("Error: The name 'c' does not exist (CS0103)");

        await Page.Keyboard.PressAsync("F8");
        CollectionAssert.AreEqual(new[] { 22, 22 }, await SelectionAsync("cde-dgn"));
        await Page.Keyboard.PressAsync("F8");
        CollectionAssert.AreEqual(new[] { 47, 47 }, await SelectionAsync("cde-dgn"));
        await Expect(Live("cde-dgn")).ToHaveTextAsync("Hint on line 4: A note to do");

        // Round past the last, and back past the first.
        await Page.Keyboard.PressAsync("F8");
        CollectionAssert.AreEqual(new[] { 4, 4 }, await SelectionAsync("cde-dgn"));
        await Page.Keyboard.PressAsync("Shift+F8");
        CollectionAssert.AreEqual(new[] { 47, 47 }, await SelectionAsync("cde-dgn"));
        await Page.Keyboard.PressAsync("Shift+F8");
        CollectionAssert.AreEqual(new[] { 22, 22 }, await SelectionAsync("cde-dgn"));

        // The caret leaving the diagnostic takes its tooltip away.
        await Page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Tip("cde-dgn")).ToBeHiddenAsync();
        await Expect(Input("cde-dgn")).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task Escape_HidesTheTooltipAsAClaimedKey()
    {
        await OpenAsync(Route);
        await Page.EvaluateAsync("() => { window.__escClaims = []; document.addEventListener('keydown', e => { if (e.key === 'Escape') window.__escClaims.push(e.defaultPrevented); }); }");

        await SelectAsync("cde-dgn", 0, 0);
        await Page.Keyboard.PressAsync("F8");
        await Expect(Tip("cde-dgn")).ToBeVisibleAsync();
        await Expect(Input("cde-dgn")).ToHaveAttributeAsync("data-bit-esc", "claim");

        await Page.Keyboard.PressAsync("Escape");
        await Expect(Tip("cde-dgn")).ToBeHiddenAsync();
        await Expect(Input("cde-dgn")).Not.ToHaveAttributeAsync("data-bit-esc", "claim");
        await Page.Keyboard.PressAsync("Escape");

        CollectionAssert.AreEqual(new[] { true, false }, await Page.EvaluateAsync<bool[]>("() => window.__escClaims"));
    }

    [TestMethod]
    public async Task TheDiagnostics_MoveWithTheEditsAndGoWithTheirTextUntilTheAppAnalyzesAgain()
    {
        await OpenAsync(Route);

        // A line added above moves every diagnostic down a line.
        await SelectAsync("cde-dgn", 0, 0);
        await Page.Keyboard.PressAsync("Enter");
        await Expect(LineNumber("cde-dgn", 0)).Not.ToHaveAttributeAsync("data-diagnostic", new Regex(".*"));
        await Expect(LineNumber("cde-dgn", 1)).ToHaveAttributeAsync("data-diagnostic", "warning");
        await Expect(LineNumber("cde-dgn", 2)).ToHaveAttributeAsync("data-diagnostic", "error");
        await Expect(Marks("cde-dgn", "e")).ToHaveTextAsync("c");

        // Its text replaced, the error goes.
        await SelectAsync("cde-dgn", 20, 21);
        await Page.Keyboard.TypeAsync("d");
        await Expect(Marks("cde-dgn", "e")).ToHaveCountAsync(0);
        await Expect(LineNumber("cde-dgn", 2)).Not.ToHaveAttributeAsync("data-diagnostic", new Regex(".*"));
        await Expect(Words("cde-dgn")).ToHaveTextAsync("1 warning");

        // The app's list again, where it says: line 2, column 9 is now the "1" of "var a = 1;".
        await Expect(Page.Locator("#cde-dgn-value")).ToContainTextAsync("var b = d;");
        await Page.Locator("#cde-dgn-set").ClickAsync();
        await Expect(Marks("cde-dgn", "e")).ToHaveTextAsync("1");

        await Page.Locator("#cde-dgn-clear").ClickAsync();
        await Expect(Page.Locator("#cde-dgn .bit-cde-dgn")).ToHaveCountAsync(0);
        await Expect(Page.Locator("#cde-dgn .bit-cde-lno[data-diagnostic]")).ToHaveCountAsync(0);
        await Expect(Words("cde-dgn")).ToHaveTextAsync("");
    }

    [TestMethod]
    public async Task AListForAnOlderBatchOfEdits_IsMovedOnThroughTheNewerOnes()
    {
        await OpenAsync(Route);

        await SelectAsync("cde-dgn", 0, 0);
        await Page.Keyboard.TypeAsync("xy");
        await Expect(Input("cde-dgn")).ToHaveValueAsync("xyvar a = 1;\nvar b = c;\nConsole.WriteLine(a);\n// TODO");

        // A list for the text before the typing (batch 0) lands two characters on; one for the text after it, where it says.
        await Page.EvaluateAsync(@"() => {
            const root = document.getElementById('cde-dgn');
            BitBlazorUI.CodeEditor.setDiagnostics(root, [{ start: 19, end: 20, severity: 0, message: 'old' }], 0, 0);
        }");
        await Expect(Marks("cde-dgn", "e")).ToHaveTextAsync("c");

        await Page.EvaluateAsync(@"() => {
            const root = document.getElementById('cde-dgn');
            // Blurred, the editor sends its edits: none is left that .NET has not been sent.
            root.querySelector('.bit-cde-inp').blur();
            BitBlazorUI.CodeEditor.setDiagnostics(root, [{ start: 21, end: 22, severity: 1, message: 'new' }], 0, root._bitCde.batch);
        }");
        await Expect(Marks("cde-dgn", "w")).ToHaveTextAsync("c");
        await Expect(Marks("cde-dgn", "e")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task ThePointer_ShowsTheTooltipOfTheDiagnosticUnderIt()
    {
        await OpenAsync(Route);

        // The section is far down the page: the pointer reaches only what is in view.
        await Input("cde-dgn").ScrollIntoViewIfNeededAsync();
        var box = (await Marks("cde-dgn", "e").BoundingBoxAsync())!;
        await Page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
        await Expect(Tip("cde-dgn")).ToBeVisibleAsync();
        await Expect(Tip("cde-dgn")).ToHaveTextAsync("Error: The name 'c' does not exist (CS0103)");

        // Under the underline, not over it.
        var tip = (await Tip("cde-dgn").BoundingBoxAsync())!;
        Assert.IsTrue(tip.Y >= box.Y + box.Height - 1, $"tooltip at {tip.Y}, underline ends at {box.Y + box.Height}");

        // The pointer can rest on the tooltip itself (WCAG 1.4.13), and leaving the editor hides it.
        await Page.Mouse.MoveAsync(tip.X + tip.Width / 2, tip.Y + tip.Height / 2);
        await Expect(Tip("cde-dgn")).ToBeVisibleAsync();
        await Page.Mouse.MoveAsync(1, 1);
        await Expect(Tip("cde-dgn")).ToBeHiddenAsync();
    }

    [TestMethod]
    public async Task AReadOnlyEditor_GoesRoundItsDiagnosticsToo()
    {
        await OpenAsync(Route);

        await SelectAsync("cde-dgn-ro", 0, 0);
        await Page.Keyboard.PressAsync("F8");
        CollectionAssert.AreEqual(new[] { 4, 4 }, await SelectionAsync("cde-dgn-ro"));
        await Expect(Live("cde-dgn-ro")).ToHaveTextAsync("Warning on line 1: Make it const");
    }

    [TestMethod]
    public async Task Axe_TheDiagnosticsAndTheirTooltipHaveNoWcagAOrAAViolation()
    {
        await OpenAsync(Route);

        await SelectAsync("cde-dgn", 0, 0);
        await Page.Keyboard.PressAsync("F8");
        await Expect(Tip("cde-dgn")).ToBeVisibleAsync();
        await AssertNoAxeViolationsAsync("#diagnostics");
    }
}
