using System.Globalization;
using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of BitCodeEditor on <c>/e2e/code-editor</c>: typing reaching the bound value through the edits the
/// script sends, the highlighted layer and the gutter following the text line for line, a block comment carrying on
/// over the lines after it, the layer laid out as the text area is and scrolled with it, the editor's own undo and redo,
/// a value set from outside, a paste too large for one message, switching the language, wrapping, an app's language,
/// plain text past MaxHighlightLength, ReadOnly and Disabled, the tokenizer of every built-in language, and an axe scan.
/// </summary>
[TestClass]
[E2ERetry]
public class BitCodeEditorE2ETests : E2ETestBase
{
    private const string Route = "/e2e/code-editor";

    private ILocator Input(string id) => Page.Locator($"#{id} .bit-cde-inp");

    private ILocator Lines(string id) => Page.Locator($"#{id} .bit-cde-lay > .bit-cde-ln");

    private ILocator Numbers(string id) => Page.Locator($"#{id} .bit-cde-gin > .bit-cde-lno");

    private ILocator Output(string id) => Page.Locator($"#{id}");

    // The shortcut modifier of the platform the browser runs on, whatever the engine.
    private static string Mod => OperatingSystem.IsMacOS() ? "Meta" : "Control";

    // The layer's text, a line per div, as the text area holds it.
    private Task<string> LayerTextAsync(string id) => Page.Locator($"#{id} .bit-cde-lay").EvaluateAsync<string>(
        "l => Array.from(l.children).map(d => d.textContent).join('\\n')");

    // The tokens of a text, as "kind:text", read off the editor's tokenizer.
    private Task<string[]> HighlightAsync(string code, string language) => Page.EvaluateAsync<string[]>(
        "([code, language]) => BitBlazorUI.CodeEditor.highlight(code, language)", new[] { code, language });

    [TestMethod]
    public async Task Typing_ReachesTheBoundValueAndTheLayerColorsIt()
    {
        await OpenAsync(Route);

        await Input("cde-basic").ClickAsync();
        await Page.Keyboard.TypeAsync("var x = 42; // answer");

        await Expect(Output("cde-basic-value")).ToHaveTextAsync("var x = 42; // answer");
        await Expect(Output("cde-basic-changes")).Not.ToHaveTextAsync("0");
        await Expect(Page.Locator("#cde-basic .bit-cde-typ")).ToHaveTextAsync("var");
        await Expect(Page.Locator("#cde-basic .bit-cde-num")).ToHaveTextAsync("42");
        await Expect(Page.Locator("#cde-basic .bit-cde-cmt")).ToHaveTextAsync("// answer");
    }

    [TestMethod]
    public async Task TheLayerAndTheGutter_FollowTheTextLineForLine()
    {
        await OpenAsync(Route);

        await Input("cde-basic").ClickAsync();
        await Page.Keyboard.TypeAsync("one");
        await Page.Keyboard.PressAsync("Enter");
        await Page.Keyboard.TypeAsync("two");
        await Page.Keyboard.PressAsync("Enter");
        await Page.Keyboard.TypeAsync("three");

        await Expect(Lines("cde-basic")).ToHaveCountAsync(3);
        await Expect(Numbers("cde-basic")).ToHaveTextAsync(["1", "2", "3"]);
        Assert.AreEqual("one\ntwo\nthree", await LayerTextAsync("cde-basic"));

        // The line of the caret is marked in both.
        await Expect(Lines("cde-basic").Nth(2)).ToHaveClassAsync(new Regex("bit-cde-cur"));
        await Expect(Numbers("cde-basic").Nth(2)).ToHaveClassAsync(new Regex("bit-cde-cur"));

        // Joining two lines takes one away.
        await Page.Keyboard.PressAsync("Home");
        await Page.Keyboard.PressAsync("Backspace");
        await Expect(Lines("cde-basic")).ToHaveCountAsync(2);
        await Expect(Numbers("cde-basic")).ToHaveTextAsync(["1", "2"]);
        Assert.AreEqual("one\ntwothree", await LayerTextAsync("cde-basic"));
        await Expect(Output("cde-basic-value")).ToHaveTextAsync("one\ntwothree");
    }

    [TestMethod]
    public async Task ABlockComment_ColorsTheLinesAfterItUntilItCloses()
    {
        await OpenAsync(Route);

        await Input("cde-basic").ClickAsync();
        await Page.Keyboard.TypeAsync("int a;");
        await Page.Keyboard.PressAsync("Enter");
        await Page.Keyboard.TypeAsync("int b;");
        await Page.Keyboard.PressAsync("Enter");
        await Page.Keyboard.TypeAsync("int c;");

        await Expect(Page.Locator("#cde-basic .bit-cde-cmt")).ToHaveCountAsync(0);

        // Opening a comment on the first line turns the lines after it into comment.
        await Input("cde-basic").EvaluateAsync("t => t.setSelectionRange(0, 0)");
        await Page.Keyboard.TypeAsync("/* ");
        await Expect(Lines("cde-basic").Nth(1).Locator(".bit-cde-cmt")).ToHaveTextAsync("int b;");
        await Expect(Lines("cde-basic").Nth(2).Locator(".bit-cde-cmt")).ToHaveTextAsync("int c;");

        // Closing it at the end of the second gives the third its colors back.
        await Input("cde-basic").EvaluateAsync("t => t.setSelectionRange(t.value.indexOf('int c') - 1, t.value.indexOf('int c') - 1)");
        await Page.Keyboard.TypeAsync("*/");
        await Expect(Lines("cde-basic").Nth(2).Locator(".bit-cde-typ")).ToHaveTextAsync("int");
        await Expect(Lines("cde-basic").Nth(2).Locator(".bit-cde-cmt")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task TheLayer_IsLaidOutAsTheTextAreaIsAndScrollsWithIt()
    {
        await OpenAsync(Route);

        var same = await Page.Locator("#cde-basic").EvaluateAsync<string[]>(@"root => {
            const a = getComputedStyle(root.querySelector('.bit-cde-inp'));
            const b = getComputedStyle(root.querySelector('.bit-cde-lay'));
            return ['fontFamily', 'fontSize', 'lineHeight', 'paddingTop', 'paddingLeft', 'tabSize', 'letterSpacing', 'whiteSpace']
                .filter(p => a[p] !== b[p]).map(p => `${p}: ${a[p]} / ${b[p]}`);
        }");
        Assert.AreEqual(0, same.Length, string.Join("; ", same));

        await Input("cde-basic").ClickAsync();
        for (var i = 0; i < 40; i++)
        {
            await Page.Keyboard.TypeAsync($"line {i} with some more text to scroll sideways too, past the edge of the box");
            await Page.Keyboard.PressAsync("Enter");
        }

        // The last line is where the caret is; its glyphs in the layer sit where the text area's caret line is.
        var offsets = await Page.Locator("#cde-basic").EvaluateAsync<double[]>(@"root => {
            const t = root.querySelector('.bit-cde-inp');
            t.scrollTop = 200;
            t.scrollLeft = 30;
            t.dispatchEvent(new Event('scroll'));
            const lay = root.querySelector('.bit-cde-lay');
            const m = /translate\((-?[\d.]+)px, (-?[\d.]+)px\)/.exec(lay.style.transform);
            const g = /translateY\((-?[\d.]+)px\)/.exec(root.querySelector('.bit-cde-gin').style.transform);
            return [t.scrollLeft, t.scrollTop, -parseFloat(m[1]), -parseFloat(m[2]), -parseFloat(g[1])];
        }");
        Assert.AreEqual(offsets[0], offsets[2]);
        Assert.AreEqual(offsets[1], offsets[3]);
        Assert.AreEqual(offsets[1], offsets[4]);
        Assert.IsTrue(offsets[1] > 0);
    }

    [TestMethod]
    public async Task UndoAndRedo_AreTheEditorsOwn()
    {
        await OpenAsync(Route);

        await Input("cde-basic").ClickAsync();
        await Page.Keyboard.TypeAsync("first ");
        await Page.Keyboard.TypeAsync("second");
        await Expect(Output("cde-basic-value")).ToHaveTextAsync("first second");

        await Page.Keyboard.PressAsync($"{Mod}+z");
        await Expect(Input("cde-basic")).ToHaveValueAsync("first ");
        await Expect(Output("cde-basic-value")).ToHaveTextAsync("first");
        Assert.AreEqual("first ", await LayerTextAsync("cde-basic"));

        await Page.Keyboard.PressAsync($"{Mod}+z");
        await Expect(Input("cde-basic")).ToHaveValueAsync("");

        await Page.Keyboard.PressAsync($"{Mod}+y");
        await Expect(Input("cde-basic")).ToHaveValueAsync("first ");
        await Page.Keyboard.PressAsync($"{Mod}+Shift+z");
        await Expect(Input("cde-basic")).ToHaveValueAsync("first second");
        await Expect(Output("cde-basic-value")).ToHaveTextAsync("first second");
        await Expect(Output("cde-basic-canundo")).ToHaveTextAsync("yes");

        // The caret is back where the step left it.
        Assert.AreEqual(12, await Input("cde-basic").EvaluateAsync<int>("t => t.selectionStart"));
    }

    [TestMethod]
    public async Task AValueFromOutside_ReplacesTheTextAndIsAStepOfTheHistory()
    {
        await OpenAsync(Route);

        await Input("cde-basic").ClickAsync();
        await Page.Keyboard.TypeAsync("typed");
        await Expect(Output("cde-basic-value")).ToHaveTextAsync("typed");

        await Page.Locator("#cde-basic-set").ClickAsync();
        await Expect(Input("cde-basic")).ToHaveValueAsync("set\nfrom outside");
        await Expect(Lines("cde-basic")).ToHaveCountAsync(2);
        await Expect(Numbers("cde-basic")).ToHaveTextAsync(["1", "2"]);

        await Page.Locator("#cde-basic-undo").ClickAsync();
        await Expect(Input("cde-basic")).ToHaveValueAsync("typed");
        await Expect(Output("cde-basic-value")).ToHaveTextAsync("typed");

        // Typing goes on from the value the editor now holds.
        await Input("cde-basic").EvaluateAsync("t => { t.focus(); t.setSelectionRange(5, 5); }");
        await Page.Keyboard.TypeAsync("!");
        await Expect(Output("cde-basic-value")).ToHaveTextAsync("typed!");
    }

    [TestMethod]
    public async Task APasteTooLargeForOneMessage_ReachesTheValue()
    {
        await OpenAsync(Route);

        // 40,000 characters: a Blazor Server circuit takes no message past 32 KB, so they go as a stream.
        var line = new string('x', 99);
        var text = string.Join("\n", Enumerable.Repeat(line, 400));
        await Page.EvaluateAsync(@"text => {
            const el = document.createElement('textarea');
            el.id = 'e2e-clip';
            el.value = text;
            document.body.appendChild(el);
            el.focus();
            el.select();
        }", text);
        await Page.Keyboard.PressAsync($"{Mod}+c");
        await Page.EvaluateAsync("() => document.getElementById('e2e-clip').remove()");

        await Input("cde-basic").ClickAsync();
        await Page.Keyboard.PressAsync($"{Mod}+v");

        await Expect(Output("cde-basic-length")).ToHaveTextAsync(text.Length.ToString(CultureInfo.InvariantCulture));
        // The caret, and the view, go to the end of it: its last line is drawn, numbered 400.
        await Expect(Numbers("cde-basic").Last).ToHaveTextAsync("400");
        await Expect(Lines("cde-basic").Last).ToHaveTextAsync(line);

        // And a small edit after it still goes as an edit.
        await Page.Keyboard.TypeAsync("!");
        await Expect(Output("cde-basic-length")).ToHaveTextAsync((text.Length + 1).ToString(CultureInfo.InvariantCulture));
    }

    [TestMethod]
    public async Task SwitchingTheLanguage_HighlightsTheSameTextAgain()
    {
        await OpenAsync(Route);

        await Expect(Page.Locator("#cde-lang .bit-cde-prp")).ToHaveCountAsync(0);

        await Page.Locator("#cde-lang-json").ClickAsync();
        await Expect(Page.Locator("#cde-lang .bit-cde-prp")).ToHaveTextAsync(["\"a\"", "\"n\""]);
        await Expect(Page.Locator("#cde-lang .bit-cde-cst")).ToHaveTextAsync("true");
        await Expect(Input("cde-lang")).ToHaveValueAsync("{ \"a\": true, \"n\": 12 }");

        await Page.Locator("#cde-lang-none").ClickAsync();
        await Expect(Page.Locator("#cde-lang")).ToHaveClassAsync(new Regex("bit-cde-pln"));
        await Expect(Page.Locator("#cde-lang .bit-cde-lay span")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task Wrapping_AWrappedLineKeepsOneNumberAsTallAsItsLine()
    {
        await OpenAsync(Route);

        await Expect(Input("cde-wrap")).ToHaveAttributeAsync("wrap", "soft");
        await Expect(Numbers("cde-wrap")).ToHaveTextAsync(["1", "2", "3"]);

        var heights = await Page.Locator("#cde-wrap").EvaluateAsync<double[]>(@"root => {
            const lines = root.querySelectorAll('.bit-cde-ln');
            const numbers = root.querySelectorAll('.bit-cde-lno');
            return [lines[0].offsetHeight, lines[1].offsetHeight, numbers[1].offsetHeight,
                    root.querySelector('.bit-cde-lay').offsetWidth, root.querySelector('.bit-cde-inp').clientWidth];
        }");
        Assert.IsTrue(heights[1] > heights[0] * 1.5, $"the long line is {heights[1]}px against {heights[0]}px");
        Assert.AreEqual(heights[1], heights[2]);
        Assert.AreEqual(heights[4], heights[3]);
    }

    [TestMethod]
    public async Task AnAppsLanguage_IsHighlightedAsItsDataSays()
    {
        await OpenAsync(Route);

        await Expect(Page.Locator("#cde-custom .bit-cde-kwd")).ToHaveTextAsync("INFO");
        await Expect(Page.Locator("#cde-custom .bit-cde-cmt")).ToHaveTextAsync("# note");
        await Expect(Page.Locator("#cde-custom .bit-cde-num")).ToHaveTextAsync(["10", "42"]);
    }

    [TestMethod]
    public async Task PastMaxHighlightLength_TheTextAreaShowsPlainText()
    {
        await OpenAsync(Route);

        var root = Page.Locator("#cde-plain");
        await Expect(root).ToHaveClassAsync(new Regex("bit-cde-pln"));
        await Expect(root.Locator(".bit-cde-lay span")).ToHaveCountAsync(0);
        Assert.AreNotEqual("rgba(0, 0, 0, 0)", await Input("cde-plain").EvaluateAsync<string>("t => getComputedStyle(t).color"));
        // The layer draws none of the text, only what goes under it (the caret's line, a search's matches).
        Assert.AreEqual("rgba(0, 0, 0, 0)", await root.Locator(".bit-cde-lay").EvaluateAsync<string>("l => getComputedStyle(l).color"));
    }

    [TestMethod]
    public async Task ReadOnlyAndDisabled_TakeNoTyping()
    {
        await OpenAsync(Route);

        await Input("cde-readonly").ClickAsync();
        await Page.Keyboard.TypeAsync("x");
        await Page.Keyboard.PressAsync($"{Mod}+z");
        await Expect(Input("cde-readonly")).ToHaveValueAsync("port: 8080");
        await Expect(Page.Locator("#cde-readonly .bit-cde-prp")).ToHaveTextAsync("port");

        await Expect(Input("cde-disabled")).ToBeDisabledAsync();
        await Expect(Page.Locator("#cde-disabled")).ToHaveClassAsync(new Regex("bit-dis"));
    }

    [TestMethod]
    public async Task TheTokenizer_ColorsEveryBuiltInLanguage()
    {
        await OpenAsync(Route);
        await Expect(Lines("cde-basic")).ToHaveCountAsync(1);

        CollectionAssert.AreEqual(new[] { "pnc:[", "atr:Parameter", "pnc:]", "kwd:public", "typ:string" },
            await HighlightAsync("[Parameter] public string", "cs"));
        CollectionAssert.Contains(await HighlightAsync("var s = @\"a \"\" b\";", "csharp"), "str:@\"a \"\" b\"");
        CollectionAssert.Contains(await HighlightAsync("var s = $\"x{y}\";", "csharp"), "str:$\"x{y}\"");
        CollectionAssert.Contains(await HighlightAsync("#region Main", "csharp"), "met:#region Main");
        CollectionAssert.AreEqual(new[] { "str:\"\"\"", "str:raw", "str:\"\"\"" },
            await HighlightAsync("\"\"\"\nraw\n\"\"\"", "csharp"));
        CollectionAssert.Contains(await HighlightAsync("const t = `a\nb`;", "ts"), "str:b`");
        CollectionAssert.Contains(await HighlightAsync("@Component class X {}", "typescript"), "atr:@Component");
        CollectionAssert.Contains(await HighlightAsync("load(1)", "js"), "fnc:load");
        CollectionAssert.AreEqual(new[] { "pnc:<", "tag:a", "atr:href", "opr:=", "str:\"x\"", "pnc:>", "cst:&amp;", "pnc:</", "tag:a", "pnc:>" },
            await HighlightAsync("<a href=\"x\">&amp;</a>", "html"));
        CollectionAssert.AreEqual(new[] { "cmt:<!-- a", "cmt:b -->" }, await HighlightAsync("<!-- a\nb -->", "xml"));
        CollectionAssert.Contains(await HighlightAsync("a { font-size: 12px; }", "css"), "prp:font-size");
        CollectionAssert.Contains(await HighlightAsync("a { background: url(//x.png); }", "scss"), "str://x.png");
        CollectionAssert.Contains(await HighlightAsync("$gap: 4px;", "scss"), "vrb:$gap");
        CollectionAssert.Contains(await HighlightAsync("Select * From t -- all", "sql"), "kwd:Select");
        CollectionAssert.Contains(await HighlightAsync("Select * From t -- all", "sql"), "cmt:-- all");
        CollectionAssert.Contains(await HighlightAsync("echo $HOME # home", "sh"), "vrb:$HOME");
        CollectionAssert.Contains(await HighlightAsync("echo $HOME # home", "bash"), "cmt:# home");
        var ps = await HighlightAsync("Get-Item -Path $x -eq $true", "ps1");
        CollectionAssert.Contains(ps, "fnc:Get-Item");
        CollectionAssert.Contains(ps, "atr:-Path");
        CollectionAssert.Contains(ps, "kwd:-eq");
        CollectionAssert.Contains(ps, "cst:$true");
        CollectionAssert.Contains(await HighlightAsync("run-on: ubuntu # os", "yaml"), "prp:run-on");
        CollectionAssert.AreEqual(new[] { "kwd:# Title", "met:```cs", "str:var x;", "met:```", "pnc:-", "cst:[x]", "str:`c`" },
            await HighlightAsync("# Title\n```cs\nvar x;\n```\n- [x] `c`", "md"));
        CollectionAssert.AreEqual(new[] { "met:@@ -1 +1 @@", "del:-a", "ins:+b" }, await HighlightAsync("@@ -1 +1 @@\n-a\n+b\n c", "diff"));
        CollectionAssert.AreEqual(Array.Empty<string>(), await HighlightAsync("var x = 1;", "text"));
        CollectionAssert.AreEqual(Array.Empty<string>(), await HighlightAsync("var x = 1;", "cobol"));
        // A string the line leaves open is a string to its end, and nothing after it is lost.
        CollectionAssert.AreEqual(new[] { "typ:var", "opr:=", "str:\"open" }, await HighlightAsync("var = \"open", "cs"));
    }

    [TestMethod]
    public async Task Axe_TheEditorHasNoWcagAOrAAViolation()
    {
        await OpenAsync(Route);

        await AssertNoAxeViolationsAsync("#basic");
        await AssertNoAxeViolationsAsync("#custom");
        await AssertNoAxeViolationsAsync("#locked");
    }
}
