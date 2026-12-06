using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of BitCodeEditor's multiple selections (BL-50 §13) on <c>/e2e/code-editor</c>: Ctrl+D selecting the
/// word at the caret and then its next occurrences, typing at every selection as one step of the history; Ctrl+Alt+Down
/// adding carets, with Shift+arrows, typing, End, Backspace and Enter acting at each; Alt+Click adding a caret and a plain
/// click returning to one; Escape returning to one (claimed while there are several); a paste spread one line per caret
/// and a copy of every selection; a command returning to one caret first; none in a read-only editor; and an axe scan.
/// </summary>
/// <remarks>
/// The code is "var name = person.Name;\nvar email = person.Email;\nvar phone = person.Phone;": "person" starts at 11 on
/// line 1 (at 0), at 36 on line 2 (at 24) and at 62 on line 3 (at 50).
/// </remarks>
[TestClass]
[E2ERetry]
public class BitCodeEditorCaretsE2ETests : E2ETestBase
{
    private const string Route = "/e2e/code-editor";
    private const string Code = "var name = person.Name;\nvar email = person.Email;\nvar phone = person.Phone;";

    private ILocator Input(string id = "cde-crt") => Page.Locator($"#{id} .bit-cde-inp");

    private ILocator Carets(string id = "cde-crt") => Page.Locator($"#{id} .bit-cde-xcr");

    private ILocator Live => Page.Locator("#cde-crt .bit-cde-ann");

    private ILocator Value => Page.Locator("#cde-crt-value");

    private static string Mod => OperatingSystem.IsMacOS() ? "Meta" : "Control";

    private Task CaretAsync(int start, int end = -1, string id = "cde-crt") => Input(id).EvaluateAsync(@"(t, [s, e]) => {
            t.focus();
            t.setSelectionRange(s, e < 0 ? s : e);
            document.dispatchEvent(new Event('selectionchange'));
        }", new object[] { start, end });

    private Task<int[]> SelectionAsync() => Input().EvaluateAsync<int[]>("t => [t.selectionStart, t.selectionEnd]");

    // Three carets at the starts of the lines, the primary one on the first.
    private async Task CaretsAtLineStartsAsync()
    {
        await CaretAsync(0);
        await Page.Keyboard.PressAsync($"{Mod}+Alt+ArrowDown");
        await Page.Keyboard.PressAsync($"{Mod}+Alt+ArrowDown");
        await Expect(Carets()).ToHaveCountAsync(2);
    }

    [TestMethod]
    public async Task CtrlD_SelectsTheWordAndItsNextOccurrences_AndTypingReplacesEachAsOneStep()
    {
        await OpenAsync(Route);

        await CaretAsync(13);
        await Page.Keyboard.PressAsync($"{Mod}+d");
        CollectionAssert.AreEqual(new[] { 11, 17 }, await SelectionAsync());
        await Expect(Carets()).ToHaveCountAsync(0);

        await Page.Keyboard.PressAsync($"{Mod}+d");
        await Page.Keyboard.PressAsync($"{Mod}+d");
        // The newest occurrence is the primary one, the text area's; the other two are drawn in the layer.
        CollectionAssert.AreEqual(new[] { 62, 68 }, await SelectionAsync());
        await Expect(Carets()).ToHaveCountAsync(2);
        await Expect(Page.Locator("#cde-crt .bit-cde-xsl")).ToHaveCountAsync(2);
        await Expect(Live).ToHaveTextAsync("3 carets");

        await Page.Keyboard.TypeAsync("p");
        await Expect(Value).ToHaveTextAsync("var name = p.Name;\nvar email = p.Email;\nvar phone = p.Phone;");

        await Page.Keyboard.PressAsync($"{Mod}+z");
        await Expect(Value).ToHaveTextAsync(Code);
        await Expect(Carets()).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task CtrlAltDown_AddsCarets_AndTheEditingAndMovingKeysActAtEach()
    {
        await OpenAsync(Route);

        await CaretsAtLineStartsAsync();
        await Expect(Live).ToHaveTextAsync("3 carets");

        await Page.Keyboard.PressAsync("Shift+ArrowRight");
        await Page.Keyboard.PressAsync("Shift+ArrowRight");
        await Page.Keyboard.PressAsync("Shift+ArrowRight");
        await Expect(Page.Locator("#cde-crt .bit-cde-xsl")).ToHaveCountAsync(2);
        await Page.Keyboard.TypeAsync("let");
        await Expect(Value).ToHaveTextAsync("let name = person.Name;\nlet email = person.Email;\nlet phone = person.Phone;");

        await Page.Keyboard.PressAsync("End");
        await Page.Keyboard.TypeAsync("!");
        await Expect(Value).ToHaveTextAsync("let name = person.Name;!\nlet email = person.Email;!\nlet phone = person.Phone;!");

        await Page.Keyboard.PressAsync("Backspace");
        await Page.Keyboard.PressAsync("Enter");
        // A string is compared with its white space collapsed; the pattern holds every line break.
        await Expect(Value).ToHaveTextAsync(new Regex("^" + Regex.Escape("let name = person.Name;\n\nlet email = person.Email;\n\nlet phone = person.Phone;\n") + "$"));
        await Expect(Carets()).ToHaveCountAsync(2);
    }

    [TestMethod]
    public async Task AltClick_AddsACaret_AndAPlainClickReturnsToOne()
    {
        await OpenAsync(Route);

        await CaretAsync(0);
        await Input().ScrollIntoViewIfNeededAsync();
        var line = (await Page.Locator("#cde-crt .bit-cde-ln").Nth(2).BoundingBoxAsync())!;
        await Page.Keyboard.DownAsync("Alt");
        await Page.Mouse.ClickAsync(line.X + 1, line.Y + line.Height / 2);
        await Page.Keyboard.UpAsync("Alt");

        await Expect(Carets()).ToHaveCountAsync(1);
        await Expect(Live).ToHaveTextAsync("2 carets");
        await Page.Keyboard.TypeAsync("x");
        await Expect(Value).ToHaveTextAsync("xvar name = person.Name;\nvar email = person.Email;\nxvar phone = person.Phone;");

        var middle = (await Page.Locator("#cde-crt .bit-cde-ln").Nth(1).BoundingBoxAsync())!;
        await Page.Mouse.ClickAsync(middle.X + 40, middle.Y + middle.Height / 2);
        await Expect(Carets()).ToHaveCountAsync(0);
        await Expect(Live).ToHaveTextAsync("1 caret");
    }

    [TestMethod]
    public async Task Escape_ReturnsToOneCaret_AndIsClaimedWhileThereAreSeveral()
    {
        await OpenAsync(Route);

        await CaretsAtLineStartsAsync();
        await Expect(Input()).ToHaveAttributeAsync("data-bit-esc", "claim");

        await Page.Keyboard.PressAsync("Escape");
        await Expect(Carets()).ToHaveCountAsync(0);
        await Expect(Input()).Not.ToHaveAttributeAsync("data-bit-esc", "claim");
        await Expect(Live).ToHaveTextAsync("1 caret");
        CollectionAssert.AreEqual(new[] { 0, 0 }, await SelectionAsync());
    }

    [TestMethod]
    public async Task APasteAndACopy_GoLineByLine()
    {
        await OpenAsync(Route);

        await CaretAsync(13);
        await Page.Keyboard.PressAsync($"{Mod}+d");
        await Page.Keyboard.PressAsync($"{Mod}+d");
        await Page.Keyboard.PressAsync($"{Mod}+d");
        await Expect(Carets()).ToHaveCountAsync(2);

        var copied = await Input().EvaluateAsync<string>(@"t => {
            const e = new ClipboardEvent('copy', { clipboardData: new DataTransfer(), bubbles: true, cancelable: true });
            t.dispatchEvent(e);
            return e.clipboardData.getData('text/plain');
        }");
        Assert.AreEqual("person\nperson\nperson", copied);

        // As many lines as selections: one line at each, in the order of the text. (Firefox reads nothing out of the
        // clipboard data of a paste a script makes, so the event carries a clipboard of its own.)
        await Input().EvaluateAsync(@"t => {
            const e = new ClipboardEvent('paste', { bubbles: true, cancelable: true });
            Object.defineProperty(e, 'clipboardData', { value: { getData: () => 'a\nb\nc' } });
            t.dispatchEvent(e);
        }");
        await Expect(Value).ToHaveTextAsync("var name = a.Name;\nvar email = b.Email;\nvar phone = c.Phone;");
        await Expect(Carets()).ToHaveCountAsync(2);
    }

    [TestMethod]
    public async Task CtrlShiftV_KeepsTheCarets_AndPastesAtEach()
    {
        await OpenAsync(Route);

        await CaretsAtLineStartsAsync();
        // The key is dispatched rather than pressed, so the machine's own clipboard pastes nothing of its own.
        await Input().EvaluateAsync(@"t => t.dispatchEvent(new KeyboardEvent('keydown',
            { key: 'V', code: 'KeyV', ctrlKey: true, shiftKey: true, bubbles: true, cancelable: true }))");
        await Expect(Carets()).ToHaveCountAsync(2);

        await Input().EvaluateAsync(@"t => {
            const e = new ClipboardEvent('paste', { bubbles: true, cancelable: true });
            Object.defineProperty(e, 'clipboardData', { value: { getData: () => 'x' } });
            t.dispatchEvent(e);
        }");
        await Expect(Value).ToHaveTextAsync("xvar name = person.Name;\nxvar email = person.Email;\nxvar phone = person.Phone;");
        await Expect(Carets()).ToHaveCountAsync(2);
    }

    [TestMethod]
    public async Task ACommand_ReturnsToOneCaretFirst()
    {
        await OpenAsync(Route);

        await CaretsAtLineStartsAsync();
        await Page.Keyboard.PressAsync($"{Mod}+Slash");

        await Expect(Carets()).ToHaveCountAsync(0);
        await Expect(Value).ToHaveTextAsync("// var name = person.Name;\nvar email = person.Email;\nvar phone = person.Phone;");
    }

    [TestMethod]
    public async Task AReadOnlyEditor_AddsNoCaret()
    {
        await OpenAsync(Route);

        await CaretAsync(0, -1, "cde-crt-ro");
        await Page.Keyboard.PressAsync($"{Mod}+Alt+ArrowDown");
        await Expect(Carets("cde-crt-ro")).ToHaveCountAsync(0);
        await Expect(Input("cde-crt-ro")).Not.ToHaveAttributeAsync("data-bit-esc", "claim");
    }

    [TestMethod]
    public async Task Axe_AnEditorWithSeveralCaretsHasNoWcagAOrAAViolation()
    {
        await OpenAsync(Route);

        await CaretsAtLineStartsAsync();
        await AssertNoAxeViolationsAsync("#carets");
    }
}
