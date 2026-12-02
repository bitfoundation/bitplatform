namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of BitBlockEditor's inline formatting on <c>/e2e/block-editor</c>: the toolbar a selection shows and
/// its buttons, the keyboard shortcuts on a selection and at a caret, the inline Markdown shortcuts, the link panel,
/// the toolbar's keyboard, a command run from outside the editor, code refusing formatting, undo, and an axe scan with
/// the toolbar and the panel open.
/// </summary>
[TestClass]
[E2ERetry]
public class BitBlockEditorFormatE2ETests : E2ETestBase
{
    private const string Route = "/e2e/block-editor";

    private ILocator Hosts => Page.Locator("#bke-fmt .bit-bke-txt");

    private ILocator Markdown => Page.Locator("#bke-fmt-md");

    private ILocator Toolbar => Page.Locator("#bke-fmt .bit-bke-tbr");

    private ILocator Panel => Page.Locator("#bke-fmt .bit-bke-lnk");

    private ILocator Button(string label) => Toolbar.GetByRole(AriaRole.Button, new() { Name = label, Exact = true });

    // The shortcut modifier of the platform the browser runs on, whatever the engine.
    private static string Mod => OperatingSystem.IsMacOS() ? "Meta" : "Control";

    // Selects the characters of a host between two offsets, as a drag over them would.
    private static Task SelectAsync(ILocator host, int start, int end) => host.EvaluateAsync(@"(h, [start, end]) => {
        h.focus();
        const at = offset => {
            const w = document.createTreeWalker(h, NodeFilter.SHOW_TEXT);
            let seen = 0, n;
            while ((n = w.nextNode())) {
                if (offset <= seen + n.length) return [n, offset - seen];
                seen += n.length;
            }
            return [h, h.childNodes.length];
        };
        const r = document.createRange();
        r.setStart(...at(start));
        r.setEnd(...at(end));
        getSelection().removeAllRanges();
        getSelection().addRange(r);
    }", new[] { start, end });

    private static Task CaretAsync(ILocator host, int offset) => SelectAsync(host, offset, offset);

    [TestMethod]
    public async Task ASelection_ShowsTheToolbar_AndItsButtonFormatsTheText()
    {
        await OpenAsync(Route);

        await SelectAsync(Hosts.First, 0, 5);
        await Expect(Toolbar).ToBeVisibleAsync();
        await Expect(Button("Bold")).ToHaveAttributeAsync("aria-pressed", "false");

        await Button("Bold").ClickAsync();

        await Expect(Markdown).ToContainTextAsync("**alpha** beta gamma");
        await Expect(Button("Bold")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Hosts.First).ToBeFocusedAsync();

        await Button("Highlight").ClickAsync();
        await Expect(Hosts.First.Locator("mark")).ToHaveTextAsync("alpha");
        await Expect(Markdown).ToContainTextAsync("==");
    }

    [TestMethod]
    public async Task TheToolbar_GoesWhenTheSelectionCollapses()
    {
        await OpenAsync(Route);

        await SelectAsync(Hosts.First, 6, 10);
        await Expect(Toolbar).ToBeVisibleAsync();

        await Page.Keyboard.PressAsync("ArrowRight");

        await Expect(Toolbar).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task Shortcuts_FormatTheSelection_AndUndoTakesItBack()
    {
        await OpenAsync(Route);

        await SelectAsync(Hosts.First, 6, 10);
        await Page.Keyboard.PressAsync($"{Mod}+b");
        await Expect(Markdown).ToContainTextAsync("alpha **beta** gamma");

        await Page.Keyboard.PressAsync($"{Mod}+i");
        await Expect(Hosts.First.Locator("i")).ToHaveTextAsync("beta");

        await Page.Keyboard.PressAsync($"{Mod}+Shift+X");
        await Expect(Markdown).ToContainTextAsync("~~");

        await Page.Keyboard.PressAsync($"{Mod}+\\");
        await Expect(Markdown).ToContainTextAsync("alpha beta gamma");

        await Page.Keyboard.PressAsync($"{Mod}+z");
        await Expect(Markdown).ToContainTextAsync("~~");
    }

    [TestMethod]
    public async Task AShortcutAtACaret_FormatsWhatIsTypedNext()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.First, 16);
        await Page.Keyboard.PressAsync($"{Mod}+b");
        await Page.Keyboard.TypeAsync("XY");

        await Expect(Hosts.First.Locator("b")).ToHaveTextAsync("XY");
        await Expect(Markdown).ToContainTextAsync("XY**");
    }

    [TestMethod]
    public async Task InlineMarkdown_BecomesAMark_AndTypingGoesOnAfterIt()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.Last, 4);
        await Page.Keyboard.TypeAsync(" **bold** and _it_ and `c` x");

        await Expect(Markdown).ToContainTextAsync("last **bold** and *it* and `c` x");
        await Expect(Hosts.Last.Locator("b")).ToHaveTextAsync("bold");
        await Expect(Hosts.Last.Locator("code")).ToHaveTextAsync("c");
    }

    [TestMethod]
    public async Task UndoingInlineMarkdown_GivesBackTheDelimiters()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.Last, 4);
        await Page.Keyboard.TypeAsync(" ~~gone~~");
        await Expect(Hosts.Last.Locator("s, strike")).ToHaveTextAsync("gone");

        await Page.Keyboard.PressAsync($"{Mod}+z");

        await Expect(Hosts.Last).ToHaveTextAsync("last ~~gone~~");
        await Expect(Hosts.Last.Locator("s, strike")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task CtrlK_OpensTheLinkPanel_AndEnterLinksTheSelection()
    {
        await OpenAsync(Route);

        await SelectAsync(Hosts.First, 11, 16);
        await Page.Keyboard.PressAsync($"{Mod}+k");

        var input = Panel.GetByRole(AriaRole.Textbox, new() { Name = "Link address" });
        await Expect(input).ToBeFocusedAsync();
        await input.FillAsync("bitplatform.dev");
        await input.PressAsync("Enter");

        await Expect(Markdown).ToContainTextAsync("alpha beta [gamma](https://bitplatform.dev)");
        await Expect(Panel).ToHaveCountAsync(0);
        await Expect(Hosts.First).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task TheLinkPanel_RefusesAnAddressItWouldNotKeep_AndEscapeGoesBackToTheText()
    {
        await OpenAsync(Route);

        await SelectAsync(Hosts.First, 0, 5);
        await Button("Link").ClickAsync();

        var input = Panel.GetByRole(AriaRole.Textbox, new() { Name = "Link address" });
        await Expect(input).ToBeFocusedAsync();
        await input.FillAsync("javascript:alert(1)");
        await Panel.GetByRole(AriaRole.Button, new() { Name = "Apply" }).ClickAsync();
        await Expect(input).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(Panel.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();

        await input.PressAsync("Escape");

        await Expect(Panel).ToHaveCountAsync(0);
        await Expect(Hosts.First).ToBeFocusedAsync();
        Assert.AreEqual("alpha", await Page.EvaluateAsync<string>("() => getSelection().toString()"), "The selection comes back with the focus.");
        await Expect(Markdown).ToContainTextAsync("alpha beta gamma");
    }

    [TestMethod]
    public async Task RemoveLink_TakesTheLinkOffTheText()
    {
        await OpenAsync(Route);

        await SelectAsync(Hosts.First, 0, 5);
        await Page.Keyboard.PressAsync($"{Mod}+k");
        await Panel.GetByRole(AriaRole.Textbox).FillAsync("https://a.example");
        await Panel.GetByRole(AriaRole.Textbox).PressAsync("Enter");
        await Expect(Markdown).ToContainTextAsync("[alpha](https://a.example)");

        await CaretAsync(Hosts.First, 2);
        await Page.Keyboard.PressAsync($"{Mod}+k");
        await Expect(Panel.GetByRole(AriaRole.Textbox)).ToHaveValueAsync("https://a.example");
        await Panel.GetByRole(AriaRole.Button, new() { Name = "Remove link" }).ClickAsync();

        await Expect(Markdown).ToContainTextAsync("alpha beta gamma");
        await Expect(Hosts.First.Locator("a")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task TheLinkPanel_ClosesWhenTheFocusLeavesTheEditor()
    {
        await OpenAsync(Route);

        await SelectAsync(Hosts.First, 0, 5);
        await Page.Keyboard.PressAsync($"{Mod}+k");
        await Expect(Panel.GetByRole(AriaRole.Textbox)).ToBeFocusedAsync();

        await Page.Locator("#bke-fmt-bold").FocusAsync();

        await Expect(Panel).ToHaveCountAsync(0);
        await Expect(Markdown).ToContainTextAsync("alpha beta gamma");
    }

    [TestMethod]
    public async Task TheToolbar_IsOneTabStop_ReachedWithAltF10_AndLeftWithEscape()
    {
        await OpenAsync(Route);

        await SelectAsync(Hosts.First, 0, 5);
        await Expect(Toolbar).ToBeVisibleAsync();

        await Page.Keyboard.PressAsync("Alt+F10");
        await Expect(Button("Bold")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(Button("Italic")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("End");
        await Expect(Button("Clear formatting")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(Button("Bold")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowLeft");
        await Page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Button("Link")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Home");
        await Page.Keyboard.PressAsync("ArrowRight");
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Markdown).ToContainTextAsync("*alpha* beta gamma");

        // A command puts the focus back in the text, where Escape would select the block: back to the toolbar first.
        await Expect(Hosts.First).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Alt+F10");
        await Expect(Toolbar.Locator("button:focus")).ToHaveCountAsync(1);

        await Page.Keyboard.PressAsync("Escape");

        await Expect(Hosts.First).ToBeFocusedAsync();
        Assert.AreEqual("alpha", await Page.EvaluateAsync<string>("() => getSelection().toString()"));
    }

    [TestMethod]
    public async Task ACommandFromOutside_FormatsTheLastSelection()
    {
        await OpenAsync(Route);

        await SelectAsync(Hosts.First, 6, 10);
        await Page.Locator("#bke-fmt-bold").ClickAsync();
        await Expect(Markdown).ToContainTextAsync("alpha **beta** gamma");

        await SelectAsync(Hosts.First, 0, 5);
        await Page.Locator("#bke-fmt-link").ClickAsync();
        await Expect(Markdown).ToContainTextAsync("[alpha](https://example.com) **beta** gamma");
    }

    [TestMethod]
    public async Task Code_TakesNoFormatting()
    {
        await OpenAsync(Route);

        var code = Hosts.Nth(1);
        await SelectAsync(code, 0, 4);
        await Expect(Toolbar).ToHaveCountAsync(0);

        await Page.Keyboard.PressAsync($"{Mod}+b");
        await CaretAsync(code, 4);
        await Page.Keyboard.TypeAsync(" **x**");

        await Expect(code.Locator("b")).ToHaveCountAsync(0);
        await Expect(Markdown).ToContainTextAsync("code **x**");
    }

    [TestMethod]
    public async Task Axe_TheToolbarAndTheLinkPanelHaveNoWcagAOrAAViolation()
    {
        await OpenAsync(Route);

        await SelectAsync(Hosts.First, 0, 5);
        await Expect(Toolbar).ToBeVisibleAsync();
        await AssertNoAxeViolationsAsync("#format");

        await Page.Keyboard.PressAsync($"{Mod}+k");
        await Expect(Panel).ToBeVisibleAsync();
        await AssertNoAxeViolationsAsync("#format");
    }
}
