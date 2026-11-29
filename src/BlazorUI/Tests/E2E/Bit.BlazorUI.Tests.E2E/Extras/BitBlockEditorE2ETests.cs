using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of BitBlockEditor on <c>/e2e/block-editor</c>: typing into a block and the bound document following
/// it, the placeholder, Enter splitting a block and Backspace and Delete joining two, every Markdown shortcut, leaving a
/// list and a code block, the arrow keys between blocks, Ctrl+Z and Ctrl+Y over typing and shortcuts, pasting text and
/// blocks, a task's checkbox, the commands, an app's atom view and a type nobody registered, ReadOnly and Disabled, a
/// value set from outside, the one tab stop, RTL and an axe scan.
/// </summary>
[TestClass]
[E2ERetry]
public class BitBlockEditorE2ETests : E2ETestBase
{
    private const string Route = "/e2e/block-editor";

    private ILocator Hosts(string id) => Page.Locator($"#{id} .bit-bke-txt");

    private ILocator Output(string id) => Page.Locator($"#{id}");

    // The shortcut modifier of the platform the browser runs on, whatever the engine.
    private static string Mod => OperatingSystem.IsMacOS() ? "Meta" : "Control";

    // Puts the caret at the start or the end of a block's text, as a click there would.
    private static Task CaretAsync(ILocator host, bool atEnd) => host.EvaluateAsync(@"(h, end) => {
        h.focus();
        const r = document.createRange();
        r.selectNodeContents(h);
        r.collapse(!end);
        const s = getSelection();
        s.removeAllRanges();
        s.addRange(r);
    }", atEnd);

    // Copies text (from a textarea), or markup (from an editable element, which puts its text on the clipboard too), and
    // pastes it at the caret the host had: a real copy and paste, since Firefox hands a synthetic paste event no data.
    private async Task PasteAsync(ILocator host, string text, string? html = null)
    {
        var caret = await host.EvaluateAsync<int[]>(@"h => {
            const r = getSelection().getRangeAt(0);
            const p = document.createRange();
            p.setStart(h, 0);
            p.setEnd(r.startContainer, r.startOffset);
            return [p.toString().length];
        }");

        await Page.EvaluateAsync(@"([text, html]) => {
            const el = document.createElement(html ? 'div' : 'textarea');
            el.id = 'e2e-clip';
            document.body.appendChild(el);
            if (html) {
                el.contentEditable = 'true';
                el.innerHTML = html;
                el.focus();
                const r = document.createRange();
                r.selectNodeContents(el);
                getSelection().removeAllRanges();
                getSelection().addRange(r);
            } else {
                el.value = text;
                el.focus();
                el.select();
            }
        }", new[] { text, html });
        await Page.Keyboard.PressAsync($"{Mod}+c");
        await Page.EvaluateAsync("() => document.getElementById('e2e-clip').remove()");

        await host.EvaluateAsync(@"(h, at) => {
            h.focus();
            const w = document.createTreeWalker(h, NodeFilter.SHOW_TEXT);
            const r = document.createRange();
            let seen = 0, n, placed = false;
            while ((n = w.nextNode())) {
                if (at <= seen + n.length) { r.setStart(n, at - seen); placed = true; break; }
                seen += n.length;
            }
            if (!placed) { r.selectNodeContents(h); r.collapse(false); }
            r.collapse(true);
            getSelection().removeAllRanges();
            getSelection().addRange(r);
        }", caret[0]);
        await Page.Keyboard.PressAsync($"{Mod}+v");
    }

    private async Task TypeIntoNewBlockAsync(string editor, int count, string text)
    {
        await Expect(Hosts(editor)).ToHaveCountAsync(count);
        await Expect(Hosts(editor).Nth(count - 1)).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync(text);
    }

    [TestMethod]
    public async Task Typing_UpdatesTheBoundDocument()
    {
        await OpenAsync(Route);

        await Hosts("bke-basic").First.ClickAsync();
        await Page.Keyboard.TypeAsync("Hello world");

        await Expect(Output("bke-basic-md")).ToHaveTextAsync("Hello world");
        await Expect(Output("bke-basic-count")).ToHaveTextAsync("1");
        await Expect(Output("bke-basic-changes")).Not.ToHaveTextAsync("0");
    }

    [TestMethod]
    public async Task Placeholder_ShowsInTheEmptyDocumentUntilSomethingIsTyped()
    {
        await OpenAsync(Route);

        var host = Hosts("bke-basic").First;
        Assert.AreEqual("\"Write something\"", await host.EvaluateAsync<string>("h => getComputedStyle(h, '::before').content"));

        await host.ClickAsync();
        await Page.Keyboard.TypeAsync("x");

        Assert.AreEqual("none", await host.EvaluateAsync<string>("h => getComputedStyle(h, '::before').content"));
    }

    [TestMethod]
    public async Task Enter_SplitsTheBlockAndTheCaretGoesOnInTheSecondHalf()
    {
        await OpenAsync(Route);

        await Hosts("bke-basic").First.ClickAsync();
        await Page.Keyboard.TypeAsync("onetwo");
        for (var i = 0; i < 3; i++) await Page.Keyboard.PressAsync("ArrowLeft");
        await Page.Keyboard.PressAsync("Enter");
        await TypeIntoNewBlockAsync("bke-basic", 2, "X");

        await Expect(Output("bke-basic-md")).ToHaveTextAsync("one\n\nXtwo");
        await Expect(Hosts("bke-basic").First).ToHaveTextAsync("one");
    }

    [TestMethod]
    public async Task Backspace_AtTheStartJoinsTheBlockToTheOneBefore()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts("bke-doc").Nth(2), atEnd: false);
        await Page.Keyboard.PressAsync("Backspace");

        await Expect(Output("bke-doc-md")).ToContainTextAsync("First paragraphSecond paragraph");
        await Expect(Hosts("bke-doc").Nth(1)).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("|");
        await Expect(Output("bke-doc-md")).ToContainTextAsync("First paragraph|Second paragraph");
    }

    [TestMethod]
    public async Task Delete_AtTheEndJoinsTheNextBlock()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts("bke-doc").Nth(1), atEnd: true);
        await Page.Keyboard.PressAsync("Delete");

        await Expect(Output("bke-doc-md")).ToContainTextAsync("First paragraphSecond paragraph");
    }

    [TestMethod]
    public async Task Backspace_AtTheStartOfAHeadingTurnsItIntoAParagraph()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts("bke-doc").First, atEnd: false);
        await Page.Keyboard.PressAsync("Backspace");

        await Expect(Hosts("bke-doc").First).ToHaveClassAsync(new Regex("bit-bke-par"));
        await Expect(Output("bke-doc-md")).ToContainTextAsync("Title\n\nFirst paragraph");
    }

    [TestMethod]
    [DataRow("# ", "Title", "# Title", "bit-bke-h1")]
    [DataRow("### ", "Small", "### Small", "bit-bke-h3")]
    [DataRow("- ", "item", "- item", "bit-bke-lit")]
    [DataRow("* ", "item", "- item", "bit-bke-lit")]
    [DataRow("1. ", "first", "1. first", "bit-bke-lit")]
    [DataRow("[] ", "todo", "- [ ] todo", "bit-bke-lit")]
    [DataRow("[x] ", "done", "- [x] done", "bit-bke-lit")]
    [DataRow("> ", "said", "> said", "bit-bke-qot")]
    [DataRow("``` ", "code", "```\ncode\n```", "bit-bke-cod")]
    public async Task Shortcut_TurnsTheBlockIntoItsType(string marker, string text, string markdown, string hostClass)
    {
        await OpenAsync(Route);

        await Hosts("bke-basic").First.ClickAsync();
        await Page.Keyboard.TypeAsync(marker);
        await Expect(Hosts("bke-basic").First).ToHaveClassAsync(new Regex(hostClass));
        await Expect(Hosts("bke-basic").First).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync(text);

        await Expect(Output("bke-basic-md")).ToHaveTextAsync(markdown);
    }

    [TestMethod]
    public async Task Shortcut_ThreeDashesMakeADividerAndAParagraphAfterIt()
    {
        await OpenAsync(Route);

        await Hosts("bke-basic").First.ClickAsync();
        await Page.Keyboard.TypeAsync("---");
        await Expect(Page.Locator("#bke-basic hr.bit-bke-hr")).ToHaveCountAsync(1);
        await TypeIntoNewBlockAsync("bke-basic", 1, "after");

        await Expect(Output("bke-basic-md")).ToHaveTextAsync("---\n\nafter");
    }

    [TestMethod]
    public async Task Shortcut_AFenceWithALanguageAndEnterMakesACodeBlock()
    {
        await OpenAsync(Route);

        await Hosts("bke-basic").First.ClickAsync();
        await Page.Keyboard.TypeAsync("```js");
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Hosts("bke-basic").First).ToHaveClassAsync(new Regex("bit-bke-cod"));
        await Page.Keyboard.TypeAsync("let a");

        await Expect(Output("bke-basic-md")).ToHaveTextAsync("```js\nlet a\n```");
        await Expect(Hosts("bke-basic").First).ToHaveAttributeAsync("aria-label", "Code, js, block 1 of 1");
    }

    [TestMethod]
    public async Task Enter_OnAnEmptyListItemEndsTheList()
    {
        await OpenAsync(Route);

        await Hosts("bke-basic").First.ClickAsync();
        await Page.Keyboard.TypeAsync("- a");
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Hosts("bke-basic")).ToHaveCountAsync(2);
        await Expect(Hosts("bke-basic").Nth(1)).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Hosts("bke-basic").Nth(1)).ToHaveClassAsync(new Regex("bit-bke-par"));
        await Page.Keyboard.TypeAsync("b");

        await Expect(Output("bke-basic-md")).ToHaveTextAsync("- a\n\nb");
    }

    [TestMethod]
    public async Task Code_EnterIsANewLineAndEnterOnAnEmptyLastLineLeavesTheBlock()
    {
        await OpenAsync(Route);

        var code = Page.Locator("#bke-doc .bit-bke-cod");
        await CaretAsync(code, atEnd: true);
        await Page.Keyboard.PressAsync("Enter");
        await Page.Keyboard.TypeAsync("y");
        await Expect(Output("bke-doc-md")).ToContainTextAsync("let x = 1;\ny\n```");

        await Page.Keyboard.PressAsync("Enter");
        await Page.Keyboard.PressAsync("Enter");
        // Title, two paragraphs, two items, the quote and the code come before it.
        await Expect(Hosts("bke-doc").Nth(7)).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("after code");

        await Expect(Output("bke-doc-md")).ToContainTextAsync("let x = 1;\ny\n```\n\nafter code\n\nLast");
    }

    [TestMethod]
    public async Task Arrows_MoveTheCaretBetweenBlocks()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts("bke-doc").Nth(2), atEnd: false);
        await Page.Keyboard.PressAsync("ArrowUp");
        await Expect(Hosts("bke-doc").Nth(1)).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("!");
        await Expect(Output("bke-doc-md")).ToContainTextAsync("First paragraph!");

        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(Hosts("bke-doc").Nth(2)).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("Z");
        await Expect(Output("bke-doc-md")).ToContainTextAsync("ZSecond paragraph");

        await Page.Keyboard.PressAsync("ArrowLeft");
        await Page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Hosts("bke-doc").Nth(1)).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Hosts("bke-doc").Nth(2)).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task Undo_TakesBackAWordAtATimeAndRedoPutsItBack()
    {
        await OpenAsync(Route);

        await Hosts("bke-basic").First.ClickAsync();
        await Page.Keyboard.TypeAsync("one two three");
        await Expect(Output("bke-basic-md")).ToHaveTextAsync("one two three");

        await Page.Keyboard.PressAsync($"{Mod}+z");
        await Expect(Output("bke-basic-md")).ToHaveTextAsync("one two");

        await Page.Keyboard.PressAsync($"{Mod}+z");
        await Expect(Output("bke-basic-md")).ToHaveTextAsync("one");

        await Page.Keyboard.PressAsync(OperatingSystem.IsMacOS() ? "Meta+Shift+z" : "Control+y");
        await Expect(Output("bke-basic-md")).ToHaveTextAsync("one two");
        await Expect(Hosts("bke-basic").First).ToHaveTextAsync("one two");
    }

    [TestMethod]
    public async Task Undo_GivesBackAShortcutAsTyped()
    {
        await OpenAsync(Route);

        await Hosts("bke-basic").First.ClickAsync();
        await Page.Keyboard.TypeAsync("> ");
        await Expect(Hosts("bke-basic").First).ToHaveClassAsync(new Regex("bit-bke-qot"));

        await Page.Keyboard.PressAsync($"{Mod}+z");

        await Expect(Hosts("bke-basic").First).ToHaveClassAsync(new Regex("bit-bke-par"));
        await Expect(Hosts("bke-basic").First).ToHaveTextAsync(">");
        await Expect(Hosts("bke-basic").First).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task Paste_OfOneLineGoesIntoTheText()
    {
        await OpenAsync(Route);

        await Hosts("bke-basic").First.ClickAsync();
        await Page.Keyboard.TypeAsync("ab");
        await Page.Keyboard.PressAsync("ArrowLeft");
        await PasteAsync(Hosts("bke-basic").First, "123");

        await Expect(Output("bke-basic-md")).ToHaveTextAsync("a123b");
    }

    [TestMethod]
    public async Task Paste_OfMarkdownBecomesBlocks()
    {
        await OpenAsync(Route);

        await Hosts("bke-basic").First.ClickAsync();
        await PasteAsync(Hosts("bke-basic").First, "## Pasted\n\n- p1\n- p2");

        await Expect(Output("bke-basic-md")).ToHaveTextAsync("## Pasted\n\n- p1\n- p2");
        await Expect(Hosts("bke-basic")).ToHaveCountAsync(3);
        await Expect(Hosts("bke-basic").Nth(2)).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task Paste_OfHtmlKeepsOnlyTheVocabulary()
    {
        if (IsWebKit && OperatingSystem.IsWindows()) Assert.Inconclusive("Playwright's WebKit on Windows puts no text/html on the clipboard when an element is copied, so there is no markup to paste.");

        await OpenAsync(Route);

        await Hosts("bke-basic").First.ClickAsync();
        await PasteAsync(Hosts("bke-basic").First, "big deal", "<span style=\"color:red\"><strong>big</strong> deal</span>");

        await Expect(Output("bke-basic-md")).ToHaveTextAsync("**big** deal");
        await Expect(Hosts("bke-basic").First.Locator("b")).ToHaveTextAsync("big");
    }

    [TestMethod]
    public async Task TaskCheckbox_TicksTheTask()
    {
        await OpenAsync(Route);

        await Hosts("bke-basic").First.ClickAsync();
        await Page.Keyboard.TypeAsync("[] buy milk");
        await Expect(Output("bke-basic-md")).ToHaveTextAsync("- [ ] buy milk");

        await Page.Locator("#bke-basic input.bit-bke-chk").ClickAsync();

        await Expect(Output("bke-basic-md")).ToHaveTextAsync("- [x] buy milk");
        await Expect(Page.Locator("#bke-basic .bit-bke-don")).ToHaveCountAsync(1);
    }

    [TestMethod]
    public async Task Commands_RunOnTheBlockLastInFocusAndUndo()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts("bke-cmd").First, atEnd: true);
        await Page.Locator("#bke-cmd-heading").ClickAsync();
        await Expect(Output("bke-cmd-md")).ToHaveTextAsync("## alpha\n\nbeta");

        await Page.Locator("#bke-cmd-divider").ClickAsync();
        await Expect(Output("bke-cmd-md")).ToHaveTextAsync("## alpha\n\n---\n\nbeta");

        await Page.Locator("#bke-cmd-undo").ClickAsync();
        await Expect(Output("bke-cmd-md")).ToHaveTextAsync("## alpha\n\nbeta");

        await Page.Locator("#bke-cmd-undo").ClickAsync();
        await Expect(Output("bke-cmd-md")).ToHaveTextAsync("alpha\n\nbeta");

        await Page.Locator("#bke-cmd-redo").ClickAsync();
        await Expect(Output("bke-cmd-md")).ToHaveTextAsync("## alpha\n\nbeta");
    }

    [TestMethod]
    public async Task CustomAtom_ChangesItsBlockAndAnUnknownTypeIsKept()
    {
        await OpenAsync(Route);

        await Page.Locator("#bke-custom .e2e-status").ClickAsync();

        await Expect(Page.Locator("#bke-custom .e2e-status")).ToHaveTextAsync("Done");
        await Expect(Output("bke-custom-json")).ToContainTextAsync("\"value\":\"Done\"");
        await Expect(Page.Locator("#bke-custom .bit-bke-unk")).ToHaveTextAsync("Unsupported block: poll");
        await Expect(Output("bke-custom-json")).ToContainTextAsync("\"type\":\"poll\"");
    }

    [TestMethod]
    public async Task ReadOnlyAndDisabled_TakeNoTyping()
    {
        await OpenAsync(Route);

        var readOnly = Hosts("bke-readonly").First;
        await Expect(readOnly).ToHaveAttributeAsync("contenteditable", "false");
        await Expect(readOnly).ToHaveAttributeAsync("aria-readonly", "true");
        await Expect(readOnly).ToHaveAttributeAsync("tabindex", "0");
        await readOnly.FocusAsync();
        await Page.Keyboard.TypeAsync("zz");
        await Expect(readOnly).ToHaveTextAsync("Locked text");

        var disabled = Hosts("bke-disabled").First;
        await Expect(disabled).ToHaveAttributeAsync("contenteditable", "false");
        await Expect(disabled).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(disabled).Not.ToHaveAttributeAsync("tabindex", new Regex(".*"));
        await Expect(Page.Locator("#bke-disabled input.bit-bke-chk")).ToBeDisabledAsync();
    }

    [TestMethod]
    public async Task AValueSetFromOutside_IsWrittenIntoTheBlocks()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts("bke-doc").Nth(1), atEnd: true);
        await Page.Keyboard.TypeAsync(" edited");
        await Expect(Output("bke-doc-md")).ToContainTextAsync("First paragraph edited");

        await Page.Locator("#bke-doc-reset").ClickAsync();

        await Expect(Hosts("bke-doc")).ToHaveCountAsync(1);
        await Expect(Hosts("bke-doc").First).ToHaveTextAsync("Replaced from outside");
    }

    [TestMethod]
    public async Task Tab_EntersTheDocumentOnceAndLeavesItWithTheNextPress()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts("bke-doc").Nth(2), atEnd: true);
        await Page.Keyboard.PressAsync("Tab");
        await Expect(Page.Locator("#bke-doc-reset")).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Shift+Tab");
        await Expect(Hosts("bke-doc").Nth(2)).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task Rtl_TheArrowThatReadsBackwardGoesIntoTheBlockBefore()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts("bke-rtl").Nth(1), atEnd: false);
        await Page.Keyboard.PressAsync("ArrowRight");

        await Expect(Hosts("bke-rtl").First).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task Axe_TheEditorHasNoWcagAOrAAViolation()
    {
        await OpenAsync(Route);

        await AssertNoAxeViolationsAsync("#document");
        await AssertNoAxeViolationsAsync("#custom");
        await AssertNoAxeViolationsAsync("#locked");
    }
}
