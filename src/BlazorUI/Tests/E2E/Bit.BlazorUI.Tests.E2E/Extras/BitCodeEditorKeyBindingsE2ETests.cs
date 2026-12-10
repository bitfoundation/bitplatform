namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of BitCodeEditor's <c>KeyBindings</c> (BL-50 §12) on <c>/e2e/code-editor</c>: a command run by the keys
/// it is bound to and no longer by its own, a command bound to no key (Undo, whose browser keys then do nothing either),
/// a command bound to two keys, and the other commands keeping theirs.
/// </summary>
/// <remarks>
/// The editor binds ToggleComment to Ctrl+K, Undo to nothing, and AddNextOccurrence to Alt+J and F9. Its code is
/// "var name = person.Name;\nvar email = person.Email;": "person" starts at 11 and at 36.
/// </remarks>
[TestClass]
[E2ERetry]
public class BitCodeEditorKeyBindingsE2ETests : E2ETestBase
{
    private const string Route = "/e2e/code-editor";
    private const string Code = "var name = person.Name;\nvar email = person.Email;";

    private ILocator Input => Page.Locator("#cde-keys .bit-cde-inp");

    private ILocator Value => Page.Locator("#cde-keys-value");

    private static string Mod => OperatingSystem.IsMacOS() ? "Meta" : "Control";

    private Task CaretAsync(int start, int end = -1) => Input.EvaluateAsync(@"(t, [s, e]) => {
            t.focus();
            t.setSelectionRange(s, e < 0 ? s : e);
            document.dispatchEvent(new Event('selectionchange'));
        }", new object[] { start, end });

    private Task<int[]> SelectionAsync() => Input.EvaluateAsync<int[]>("t => [t.selectionStart, t.selectionEnd]");

    [TestMethod]
    public async Task ACommandBoundToOtherKeys_RunsByThemAndNoLongerByItsOwn()
    {
        await OpenAsync(Route);

        await CaretAsync(0);
        await Page.Keyboard.PressAsync($"{Mod}+Slash");
        await Expect(Value).ToHaveTextAsync(Code);

        await Page.Keyboard.PressAsync($"{Mod}+k");
        await Expect(Value).ToHaveTextAsync("// var name = person.Name;\nvar email = person.Email;");
    }

    [TestMethod]
    public async Task ACommandBoundToNoKey_IsRunByNone()
    {
        await OpenAsync(Route);

        await CaretAsync(Code.Length);
        await Page.Keyboard.TypeAsync("!");
        await Expect(Value).ToHaveTextAsync(Code + "!");

        // Neither the editor's Undo nor the browser's own history.
        await Page.Keyboard.PressAsync($"{Mod}+z");
        await Expect(Input).ToHaveValueAsync(Code + "!");
        await Expect(Value).ToHaveTextAsync(Code + "!");

        // Redo keeps its keys, with nothing to redo.
        await Page.Keyboard.PressAsync($"{Mod}+y");
        await Expect(Input).ToHaveValueAsync(Code + "!");
    }

    [TestMethod]
    public async Task ACommandBoundToTwoKeys_RunsByEach_AndTheOthersKeepTheirs()
    {
        await OpenAsync(Route);

        await CaretAsync(13);
        await Page.Keyboard.PressAsync($"{Mod}+d");
        CollectionAssert.AreEqual(new[] { 13, 13 }, await SelectionAsync());

        await Page.Keyboard.PressAsync("Alt+j");
        CollectionAssert.AreEqual(new[] { 11, 17 }, await SelectionAsync());
        await Page.Keyboard.PressAsync("F9");
        CollectionAssert.AreEqual(new[] { 36, 42 }, await SelectionAsync());
        await Expect(Page.Locator("#cde-keys .bit-cde-xcr")).ToHaveCountAsync(1);

        // Typing at both, then Alt+Up (MoveLinesUp, keeping its keys) returns to one caret and moves the line.
        await Page.Keyboard.TypeAsync("p");
        await Expect(Value).ToHaveTextAsync("var name = p.Name;\nvar email = p.Email;");
        await Page.Keyboard.PressAsync("Alt+ArrowUp");
        await Expect(Value).ToHaveTextAsync("var email = p.Email;\nvar name = p.Name;");
        await Expect(Page.Locator("#cde-keys .bit-cde-xcr")).ToHaveCountAsync(0);
    }
}
