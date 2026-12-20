namespace Bit.BlazorUI.Tests.E2E.Utilities;

/// <summary>
/// Drives BitCodeBlock at /e2e/codeblock in a real browser: the header naming the title and the language, the copy button
/// beside a block of no header - centered on a code of one line and on the first line of a longer one, and never over the
/// code - the tokens of each language (Razor's C# and a shell's commands included, and code written inside the tag)
/// painted with the role colors of the theme in the light and the dark scheme, a Terminal with its prompts, the copy
/// (pointer, keyboard, CopyOnClick, a content, a terminal, what reaches the clipboard, the confirmation), MaxHeight and a
/// long line scrolling inside the block, a page's own styles of every pre kept out of it, a block in a right-to-left page
/// reading left to right, every --bit-CodeBlock-* variable it reads, Classes/Styles, print and axe.
/// </summary>
[TestClass]
[E2ERetry]
public class BitCodeBlockE2ETests : E2ETestBase
{
    private const string Route = "/e2e/codeblock";

    private const string CSharpCode = "// Adds two numbers\npublic static int Add(int a, int b)\n{\n    var name = \"total\";\n    return a + b + 42;\n}";

    private const string TerminalCode = "dotnet new install Bit.Boilerplate\ndotnet new bit-bp --name MyApp";

    private const string Quiet = "color-mix(in srgb, var(--bit-clr-fg-ter), var(--bit-clr-fg-pri) 15%)";

    // Each token class, the color it is painted with by default, and the block of the page that has one.
    private static readonly (string Class, string Color, string Block)[] TokenColors =
    [
        ("bit-cdb-kwd", "var(--bit-clr-pri-fg)", "cdb-cs"),
        ("bit-cdb-typ", "var(--bit-clr-suc-fg)", "cdb-cs"),
        ("bit-cdb-str", "var(--bit-clr-swr-fg)", "cdb-cs"),
        ("bit-cdb-num", "var(--bit-clr-sec-fg)", "cdb-cs"),
        ("bit-cdb-cmt", Quiet, "cdb-cs"),
        ("bit-cdb-fnc", "color-mix(in srgb, var(--bit-clr-wrn-fg), var(--bit-clr-fg-pri) 15%)", "cdb-cs"),
        ("bit-cdb-opr", "var(--bit-clr-fg-sec)", "cdb-cs"),
        ("bit-cdb-pnc", "var(--bit-clr-fg-sec)", "cdb-cs"),
        ("bit-cdb-prp", "var(--bit-clr-pri-fg)", "cdb-title"),
        ("bit-cdb-cst", "var(--bit-clr-sec-fg)", "cdb-title"),
        ("bit-cdb-tag", "var(--bit-clr-err-fg)", "cdb-html"),
        ("bit-cdb-atr", "var(--bit-clr-sec-fg)", "cdb-html"),
        ("bit-cdb-ins", "var(--bit-clr-suc-fg)", "cdb-diff"),
        ("bit-cdb-del", "var(--bit-clr-err-fg)", "cdb-diff"),
        ("bit-cdb-met", Quiet, "cdb-diff"),
        ("bit-cdb-vrb", "var(--bit-clr-pri-fg)", "cdb-css"),
    ];

    // Stands in for the clipboard: every text written to it is kept, the latest last.
    private const string ClipboardRecorder =
        """
        (() => {
            window.__e2eClipboard = [];
            const record = text => { window.__e2eClipboard.push(String(text)); return Promise.resolve(); };
            if (navigator.clipboard) {
                try { Object.defineProperty(navigator.clipboard, 'writeText', { value: record, configurable: true }); } catch { }
            }
        })();
        """;

    // How far the middle of the copy button is from the middle of the first line of the code, in pixels.
    private const string OffsetFromTheFirstLine =
        """
        root => {
            const button = root.querySelector(':scope > .bit-cdb-cpb').getBoundingClientRect();
            const pre = root.querySelector('.bit-cdb-pre');
            const style = getComputedStyle(pre);
            const line = pre.getBoundingClientRect().top + parseFloat(style.paddingTop) + parseFloat(style.lineHeight) / 2;
            return Math.abs(button.top + button.height / 2 - line);
        }
        """;

    // ---------- basic ----------

    [TestMethod]
    public async Task Basic_ACodeBlock_ShowsItsLanguageItsCodeAndACopyButton()
    {
        await OpenAsync(Route);

        var block = Page.Locator("#cdb-cs");
        await Expect(block).ToHaveClassAsync(HasClass("bit-cdb"));
        await Expect(block.Locator(".bit-cdb-hdr .bit-cdb-lng")).ToHaveTextAsync("csharp");
        await Expect(block.Locator(".bit-cdb-hdr .bit-cdb-cpb")).ToHaveAccessibleNameAsync("Copy");
        Assert.AreEqual(CSharpCode, await block.Locator("pre.bit-cdb-pre > code.bit-cdb-cod").TextContentAsync());

        // The body is the block's one tab stop, a group named for the code it holds.
        var body = block.Locator(".bit-cdb-bdy");
        await Expect(body).ToHaveAttributeAsync("role", "group");
        await Expect(body).ToHaveAttributeAsync("tabindex", "0");
        await Expect(body).ToHaveAccessibleNameAsync("csharp");

        // A title is shown beside the language and names the body.
        await Expect(Page.Locator("#cdb-title .bit-cdb-ttl")).ToHaveTextAsync("appsettings.json");
        await Expect(Page.Locator("#cdb-title .bit-cdb-lng")).ToHaveTextAsync("json");
        await Expect(Page.Locator("#cdb-title .bit-cdb-bdy")).ToHaveAccessibleNameAsync("appsettings.json");

        // Code of a language nobody knows is left plain, with no spans at all.
        await Expect(Page.Locator("#cdb-unknown .bit-cdb-lng")).ToHaveTextAsync("klingon");
        await Expect(Page.Locator("#cdb-unknown code span")).ToHaveCountAsync(0);

        // A language not shown still colors the code, and with no title the block has no header at all.
        await Expect(Page.Locator("#cdb-nolang .bit-cdb-hdr")).ToHaveCountAsync(0);
        await Expect(Page.Locator("#cdb-nolang .bit-cdb-kwd").First).ToHaveTextAsync("public");
        await Expect(Page.Locator("#cdb-nolang > .bit-cdb-cpb")).ToBeVisibleAsync();
        await Expect(Page.Locator("#cdb-nolang .bit-cdb-bdy")).ToHaveAccessibleNameAsync("csharp");
    }

    [TestMethod]
    public async Task CopyButton_InABlockOfOneLine_SitsBesideTheCodeCenteredInTheBlock()
    {
        await OpenAsync(Route);

        var block = Page.Locator("#cdb-one");
        await Expect(block).ToHaveClassAsync(HasClass("bit-cdb-sln"));

        var button = block.Locator(":scope > .bit-cdb-cpb");
        var buttonBox = (await button.BoundingBoxAsync())!;
        var blockBox = (await block.BoundingBoxAsync())!;
        var bodyBox = (await block.Locator(".bit-cdb-bdy").BoundingBoxAsync())!;

        Assert.AreEqual(blockBox.Y + blockBox.Height / 2, buttonBox.Y + buttonBox.Height / 2, 1.5, "The button is centered in the block.");
        Assert.IsTrue(buttonBox.X >= bodyBox.X + bodyBox.Width - 0.5, "The button is beside the code, never over it.");
        Assert.IsTrue(buttonBox.X + buttonBox.Width <= blockBox.X + blockBox.Width, "The button is inside the block.");

        // It is drawn as a plain glyph button: no frame, no fill of its own at rest.
        await Expect(button).ToHaveCSSAsync("border-top-width", "0px");
        await Expect(button).ToHaveCSSAsync("background-color", "rgba(0, 0, 0, 0)");
    }

    [TestMethod]
    public async Task CopyButton_InABlockOfSeveralLinesWithNoHeader_IsCenteredOnTheFirstLine()
    {
        await OpenAsync(Route);

        var block = Page.Locator("#cdb-nolang");
        await Expect(block).Not.ToHaveClassAsync(HasClass("bit-cdb-sln"));
        var offset = await block.EvaluateAsync<double>(OffsetFromTheFirstLine);
        Assert.IsTrue(offset <= 1.5, $"The button is {offset}px off the middle of the first line.");
    }

    // ---------- highlighting ----------

    [TestMethod]
    public async Task Highlighting_TheTokensOfEachLanguage_AreSpansOfTheirKind()
    {
        await OpenAsync(Route);

        var cs = Page.Locator("#cdb-cs");
        await Expect(cs.Locator(".bit-cdb-cmt")).ToHaveTextAsync("// Adds two numbers");
        await Expect(cs.Locator(".bit-cdb-kwd")).ToHaveTextAsync(["public", "static", "return"]);
        await Expect(cs.Locator(".bit-cdb-typ")).ToContainTextAsync(["int", "var"]);
        await Expect(cs.Locator(".bit-cdb-fnc")).ToHaveTextAsync("Add");
        await Expect(cs.Locator(".bit-cdb-str")).ToHaveTextAsync("\"total\"");
        await Expect(cs.Locator(".bit-cdb-num")).ToHaveTextAsync("42");

        var json = Page.Locator("#cdb-title");
        await Expect(json.Locator(".bit-cdb-prp")).ToHaveTextAsync(["\"name\"", "\"count\"", "\"on\""]);
        await Expect(json.Locator(".bit-cdb-str")).ToHaveTextAsync(["\"bit\""]);
        await Expect(json.Locator(".bit-cdb-cst")).ToHaveTextAsync("true");

        // Razor: the markup's tags, and the C# its at signs bring in.
        var razor = Page.Locator("#cdb-razor");
        await Expect(razor.Locator(".bit-cdb-tag")).ToContainTextAsync(["h1", "h1", "button", "button"]);
        await Expect(razor.Locator(".bit-cdb-kwd")).ToContainTextAsync(["private"]);
        await Expect(razor.Locator(".bit-cdb-typ")).ToContainTextAsync(["int"]);

        // A custom property is a property where it is declared and a variable where it is read.
        var css = Page.Locator("#cdb-css");
        await Expect(css.Locator(".bit-cdb-vrb")).ToHaveTextAsync("--gap");
        await Expect(css.Locator(".bit-cdb-prp")).ToContainTextAsync(["--gap", "color", "margin-top", "padding"]);
        await Expect(css.Locator(".bit-cdb-num")).ToContainTextAsync(["8px", "#ff0000", "4px"]);

        var diff = Page.Locator("#cdb-diff");
        await Expect(diff.Locator(".bit-cdb-met")).ToHaveTextAsync("@@ -1 +1 @@");
        await Expect(diff.Locator(".bit-cdb-del")).ToHaveTextAsync("-var x = 1;");
        await Expect(diff.Locator(".bit-cdb-ins")).ToHaveTextAsync("+var x = 2;");

        var html = Page.Locator("#cdb-html");
        await Expect(html.Locator(".bit-cdb-tag")).ToHaveTextAsync(["a", "a"]);
        await Expect(html.Locator(".bit-cdb-atr")).ToHaveTextAsync(["href", "class"]);
        await Expect(html.Locator(".bit-cdb-cst")).ToHaveTextAsync("&amp;");

        // A shell's command is a function and its options attributes; its arguments are plain.
        var bash = Page.Locator("#cdb-bash");
        await Expect(bash.Locator(".bit-cdb-fnc")).ToHaveTextAsync("dotnet");
        await Expect(bash.Locator(".bit-cdb-atr")).ToHaveTextAsync(["-c", "--no-restore"]);

        // The spans only color the text: the code reads exactly as it was written.
        Assert.AreEqual("<a href=\"/home\" class=\"link\">Home &amp; away</a>", await html.Locator("pre").TextContentAsync());
    }

    [TestMethod]
    public async Task Highlighting_CodeWrittenInsideTheTag_IsHighlightedAndAContentOfElementsIsRenderedAsItIs()
    {
        await OpenAsync(Route);

        var content = Page.Locator("#cdb-content");
        await Expect(content.Locator(".bit-cdb-tag")).ToHaveTextAsync("link");
        await Expect(content.Locator(".bit-cdb-atr")).ToHaveTextAsync(["href", "rel"]);
        Assert.AreEqual("<link href=\"_content/Bit.BlazorUI/styles/bit.blazorui.css\" rel=\"stylesheet\" />",
            await content.Locator("code").TextContentAsync());

        var markup = Page.Locator("#cdb-markup");
        await Expect(markup.Locator("code > b.e2e-cdb-own")).ToHaveTextAsync("var");
        await Expect(markup.Locator(".bit-cdb-kwd, .bit-cdb-typ")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task Colors_EveryTokenKind_IsPaintedWithItsThemeColorInLightAndDark()
    {
        await OpenAsync(Route);

        await ExpectTokenColorsAsync();
        var lightKeyword = await Page.Locator("#cdb-cs .bit-cdb-kwd").First.EvaluateAsync<string>("e => getComputedStyle(e).color");

        await Page.EvaluateAsync("() => document.documentElement.setAttribute('bit-theme', 'dark')");
        await Expect(Page.Locator("#cdb-cs .bit-cdb-kwd").First).Not.ToHaveCSSAsync("color", lightKeyword);
        await ExpectTokenColorsAsync();

        async Task ExpectTokenColorsAsync()
        {
            foreach (var (cls, color, block) in TokenColors)
            {
                await Expect(Page.Locator($"#{block} .{cls}").First).ToHaveCSSAsync("color", await Page.ResolveColorAsync(color));
            }

            await Expect(Page.Locator("#cdb-cs .bit-cdb-hdr")).ToHaveCSSAsync("color", await Page.ResolveColorAsync("var(--bit-clr-fg-sec)"));
            await Expect(Page.Locator("#cdb-cs")).ToHaveCSSAsync("border-top-color", await Page.ResolveColorAsync("var(--bit-clr-brd-sec)"));
        }
    }

    // ---------- terminal ----------

    [TestMethod]
    public async Task Terminal_ATerminal_IsDarkInBothSchemesWithAPromptBeforeEachLine()
    {
        await OpenAsync(Route);

        var term = Page.Locator("#cdb-term");
        await Expect(term).ToHaveClassAsync(HasClass("bit-cdb-trm"));
        await Expect(term.Locator(".bit-cdb-dts .bit-cdb-dot")).ToHaveCountAsync(3);
        await Expect(term.Locator(".bit-cdb-dts")).ToHaveAttributeAsync("aria-hidden", "true");
        await Expect(term.Locator(".bit-cdb-ttl")).ToHaveTextAsync("Terminal");
        await Expect(term.Locator(".bit-cdb-lng")).ToHaveCountAsync(0);

        var lines = term.Locator(".bit-cdb-lin");
        await Expect(lines).ToHaveCountAsync(2);
        await Expect(lines.First.Locator(".bit-cdb-fnc")).ToHaveTextAsync("dotnet");
        Assert.AreEqual("\"$ \"", await lines.First.EvaluateAsync<string>("e => getComputedStyle(e, '::before').content"));

        var background = await Page.ResolveColorAsync("var(--bit-clr-ntr-gray190)");
        await Expect(term).ToHaveCSSAsync("background-color", background);

        await Page.EvaluateAsync("() => document.documentElement.setAttribute('bit-theme', 'dark')");
        await Expect(term).ToHaveCSSAsync("background-color", await Page.ResolveColorAsync("var(--bit-clr-ntr-gray190)"));
        await Expect(term).ToHaveCSSAsync("color", await Page.ResolveColorAsync("var(--bit-clr-ntr-gray20)"));
    }

    // ---------- copy ----------

    [TestMethod]
    public async Task Copy_TheCopyButton_PutsExactlyTheCodeOnTheClipboardAndConfirmsIt()
    {
        await PrepareClipboardAsync();
        await OpenAsync(Route);

        var block = Page.Locator("#cdb-copy");
        var button = block.Locator(".bit-cdb-cpb");
        await Expect(button).ToHaveAccessibleNameAsync("Copy");

        await button.ClickAsync();

        await ExpectClipboardAsync(CSharpCode);
        await Expect(Page.Locator("#cdb-copy-count")).ToHaveTextAsync("1");

        // The name of the button says so, and the confirmation is announced.
        await Expect(button).ToHaveAccessibleNameAsync("Copied");
        await Expect(block.Locator(".bit-cdb-liv[role='status']")).ToHaveTextAsync("Copied");

        // Then it is ready for the next copy.
        await Expect(button).ToHaveAccessibleNameAsync("Copy");
        await Expect(block.Locator(".bit-cdb-liv")).ToHaveTextAsync("");
    }

    [TestMethod]
    public async Task Copy_TheKeyboard_ReachesTheCopyButtonAndCopiesWithEnter()
    {
        await PrepareClipboardAsync();
        await OpenAsync(Route);

        await Page.Locator("#cdb-before-copy").FocusAsync();
        await Page.Keyboard.PressAsync("Tab");

        var button = Page.Locator("#cdb-copy .bit-cdb-cpb");
        await Expect(button).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Enter");

        await ExpectClipboardAsync(CSharpCode);
        await Expect(button).ToHaveAccessibleNameAsync("Copied");

        // The body is the next tab stop.
        await Page.Keyboard.PressAsync("Tab");
        await Expect(Page.Locator("#cdb-copy .bit-cdb-bdy")).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task Copy_CopyOnClick_CopiesTheCodeWithAClickOnIt()
    {
        await PrepareClipboardAsync();
        await OpenAsync(Route);

        var body = Page.Locator("#cdb-copy-click .bit-cdb-bdy");
        await Expect(body).ToHaveAttributeAsync("title", "Copy");
        await Expect(body).ToHaveCSSAsync("cursor", "pointer");

        await body.ClickAsync();

        await ExpectClipboardAsync("dotnet run");
        await Expect(Page.Locator("#cdb-copy-click .bit-cdb-cpb")).ToHaveAccessibleNameAsync("Copied");
    }

    [TestMethod]
    public async Task Copy_AContentAndATerminal_CopyTheirTextWithoutThePrompts()
    {
        await PrepareClipboardAsync();
        await OpenAsync(Route);

        await Page.Locator("#cdb-copy-content .bit-cdb-cpb").ClickAsync();
        await ExpectClipboardAsync("dotnet new install Bit.Boilerplate");

        await Page.Locator("#cdb-copy-term .bit-cdb-cpb").ClickAsync();
        await ExpectClipboardAsync(TerminalCode);

        // The prompts are drawn, not written: selecting the code selects the commands alone.
        var selected = await Page.Locator("#cdb-copy-term code").EvaluateAsync<string>(
            """
            e => {
                const selection = getSelection();
                selection.removeAllRanges();
                selection.selectAllChildren(e);
                const text = selection.toString();
                selection.removeAllRanges();
                return text;
            }
            """);
        Assert.AreEqual(TerminalCode, selected.Replace("\r\n", "\n").TrimEnd('\n'));
    }

    [TestMethod]
    public async Task Copy_NoButtonADisabledOneAndItsTexts_FollowTheirParameters()
    {
        await PrepareClipboardAsync();
        await OpenAsync(Route);

        await Expect(Page.Locator("#cdb-nocopy .bit-cdb-cpb")).ToHaveCountAsync(0);
        await Expect(Page.Locator("#cdb-nocopy .bit-cdb-lng")).ToHaveTextAsync("csharp");

        var disabled = Page.Locator("#cdb-disabled .bit-cdb-cpb");
        await Expect(disabled).ToBeDisabledAsync();
        await Expect(disabled).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(Page.Locator("#cdb-disabled")).ToHaveClassAsync(HasClass("bit-dis"));

        var texts = Page.Locator("#cdb-texts .bit-cdb-cpb");
        await Expect(texts).ToHaveAccessibleNameAsync("Copy the command");
        await texts.ClickAsync();
        await ExpectClipboardAsync("x");
        await Expect(texts).ToHaveAccessibleNameAsync("Done");
        await Expect(Page.Locator("#cdb-texts .bit-cdb-liv")).ToHaveTextAsync("Done");
    }

    // ---------- scrolling ----------

    [TestMethod]
    public async Task Scrolling_ATallBlockAndALongLine_ScrollInsideTheBlock()
    {
        await OpenAsync(Route);

        // MaxHeight caps the body, which scrolls the rest.
        var max = Page.Locator("#cdb-max .bit-cdb-bdy");
        var heights = await max.EvaluateAsync<double[]>("e => [e.getBoundingClientRect().height, e.scrollHeight, e.clientHeight]");
        Assert.IsTrue(heights[0] <= 80.5, $"The body is {heights[0]}px tall.");
        Assert.IsTrue(heights[1] > heights[2], "The rest of the code scrolls.");

        // A long line scrolls inside a block that stays as wide as its box.
        var wide = Page.Locator("#cdb-long");
        var body = wide.Locator(".bit-cdb-bdy");
        await body.EvaluateAsync("e => e.scrollLeft = e.scrollWidth");
        Assert.IsTrue(await body.EvaluateAsync<double>("e => e.scrollLeft") > 0);
        Assert.IsTrue((await wide.BoundingBoxAsync())!.Width <= 300.5);

        // The line scrolls under its own edge, never under the button beside it.
        var bodyBox = (await body.BoundingBoxAsync())!;
        var buttonBox = (await wide.Locator(":scope > .bit-cdb-cpb").BoundingBoxAsync())!;
        Assert.IsTrue(buttonBox.X >= bodyBox.X + bodyBox.Width - 0.5);

        // With a header the button is up there, and the code has the whole width.
        await Expect(Page.Locator("#cdb-long-header .bit-cdb-hdr .bit-cdb-cpb")).ToBeVisibleAsync();
        var headerBlock = (await Page.Locator("#cdb-long-header").BoundingBoxAsync())!;
        var headerBody = (await Page.Locator("#cdb-long-header .bit-cdb-bdy").BoundingBoxAsync())!;
        Assert.AreEqual(headerBlock.Width, headerBody.Width, 2.5);

        // The keyboard scrolls it: the body takes the focus.
        await body.FocusAsync();
        await Expect(body).ToBeFocusedAsync();
    }

    // ---------- the page around it ----------

    [TestMethod]
    public async Task Page_APageStylingEveryPre_DrawsNoBoxInsideTheBlock()
    {
        await OpenAsync(Route);

        var block = Page.Locator("#cdb-hostile");
        var pre = block.Locator(".bit-cdb-pre");
        await Expect(pre).ToHaveCSSAsync("border-top-width", "0px");
        await Expect(pre).ToHaveCSSAsync("background-color", "rgba(0, 0, 0, 0)");
        await Expect(pre).ToHaveCSSAsync("box-shadow", "none");
        await Expect(pre).ToHaveCSSAsync("border-top-left-radius", "0px");
        await Expect(pre).ToHaveCSSAsync("display", "block");
        await Expect(block.Locator(".bit-cdb-cod")).ToHaveCSSAsync("background-color", "rgba(0, 0, 0, 0)");

        // So it lays out as the block of one line it is: its button centered beside the code.
        var blockBox = (await block.BoundingBoxAsync())!;
        var buttonBox = (await block.Locator(":scope > .bit-cdb-cpb").BoundingBoxAsync())!;
        Assert.AreEqual(blockBox.Y + blockBox.Height / 2, buttonBox.Y + buttonBox.Height / 2, 1.5);

        var plain = (await Page.Locator("#cdb-one").BoundingBoxAsync())!;
        Assert.AreEqual(plain.Height, blockBox.Height, 1.5, "The block is as tall as one on a page that styles no pre.");
    }

    [TestMethod]
    public async Task Rtl_ACodeBlockInARightToLeftPage_ReadsLeftToRightAndIsIsolated()
    {
        await OpenAsync(Route);

        var pre = Page.Locator("#cdb-rtl .bit-cdb-pre");
        await Expect(pre).ToHaveCSSAsync("direction", "ltr");
        await Expect(pre).ToHaveCSSAsync("unicode-bidi", "isolate");
        await Expect(Page.Locator("#cdb-rtl .bit-cdb-hdr")).ToHaveCSSAsync("direction", "rtl");

        // The code starts at the left of the block.
        var preBox = (await pre.BoundingBoxAsync())!;
        var keyword = (await Page.Locator("#cdb-rtl .bit-cdb-typ").First.BoundingBoxAsync())!;
        Assert.IsTrue(keyword.X - preBox.X < 40, "The first word is at the left edge.");
    }

    // ---------- public variables, Classes and Styles ----------

    [TestMethod]
    public async Task Variables_ThePublicVariables_RestyleTheBlockAndItsTokens()
    {
        await OpenAsync(Route);

        var block = Page.Locator("#cdb-vars");
        await Expect(block).ToHaveCSSAsync("background-color", "rgb(250, 250, 240)");
        await Expect(block).ToHaveCSSAsync("color", "rgb(1, 2, 3)");
        await Expect(block).ToHaveCSSAsync("border-top-color", "rgb(4, 5, 6)");
        await Expect(block).ToHaveCSSAsync("border-top-left-radius", "12px");
        await Expect(block.Locator(".bit-cdb-hdr")).ToHaveCSSAsync("background-color", "rgb(7, 8, 9)");
        await Expect(block.Locator(".bit-cdb-hdr")).ToHaveCSSAsync("color", "rgb(10, 11, 12)");

        var pre = block.Locator(".bit-cdb-pre");
        await Expect(pre).ToHaveCSSAsync("padding-top", "24px");
        await Expect(pre).ToHaveCSSAsync("font-family", "serif");
        await Expect(pre).ToHaveCSSAsync("font-size", "20px");

        await Expect(block.Locator(".bit-cdb-kwd").First).ToHaveCSSAsync("color", "rgb(200, 0, 0)");
        await Expect(block.Locator(".bit-cdb-str")).ToHaveCSSAsync("color", "rgb(0, 200, 0)");
        await Expect(block.Locator(".bit-cdb-num")).ToHaveCSSAsync("color", "rgb(0, 0, 200)");
        await Expect(block.Locator(".bit-cdb-cmt")).ToHaveCSSAsync("color", "rgb(13, 14, 15)");

        // A variable on the Style of one block restyles that block alone.
        await Expect(Page.Locator("#cdb-cs .bit-cdb-kwd").First).Not.ToHaveCSSAsync("color", "rgb(200, 0, 0)");

        var term = Page.Locator("#cdb-vars-term");
        await Expect(term).ToHaveCSSAsync("background-color", "rgb(20, 0, 0)");
        await Expect(term).ToHaveCSSAsync("color", "rgb(230, 230, 230)");
        var prompt = term.Locator(".bit-cdb-lin").First;
        Assert.AreEqual("\"> \"", await prompt.EvaluateAsync<string>("e => getComputedStyle(e, '::before').content"));
        Assert.AreEqual("rgb(0, 150, 0)", await prompt.EvaluateAsync<string>("e => getComputedStyle(e, '::before').color"));

        // The max height is inherited from an ancestor too.
        Assert.IsTrue((await Page.Locator("#cdb-vars-max .bit-cdb-bdy").BoundingBoxAsync())!.Height <= 60.5);
    }

    [TestMethod]
    public async Task StyleAndClass_ClassesAndStyles_ReachTheirParts()
    {
        await OpenAsync(Route);

        var block = Page.Locator("#cdb-parts");
        await Expect(block).ToHaveClassAsync(HasClass("e2e-cdb-root"));
        await Expect(block).ToHaveCSSAsync("outline-color", "rgb(30, 31, 32)");
        await Expect(block.Locator(".bit-cdb-hdr")).ToHaveClassAsync(HasClass("e2e-cdb-header"));
        await Expect(block.Locator(".bit-cdb-hdr")).ToHaveCSSAsync("letter-spacing", "3px");
        await Expect(block.Locator(".bit-cdb-ttl")).ToHaveClassAsync(HasClass("e2e-cdb-title"));
        await Expect(block.Locator(".bit-cdb-lng")).ToHaveClassAsync(HasClass("e2e-cdb-language"));
        await Expect(block.Locator(".bit-cdb-cpb")).ToHaveClassAsync(HasClass("e2e-cdb-copy"));
        await Expect(block.Locator(".bit-cdb-bdy")).ToHaveClassAsync(HasClass("e2e-cdb-body"));
        await Expect(block.Locator(".bit-cdb-pre")).ToHaveClassAsync(HasClass("e2e-cdb-pre"));
        await Expect(block.Locator(".bit-cdb-pre")).ToHaveCSSAsync("padding-top", "30px");
        await Expect(block.Locator(".bit-cdb-cod")).ToHaveClassAsync(HasClass("e2e-cdb-code"));
    }

    [TestMethod]
    public async Task Print_APrintedBlock_ShowsAllOfItsCodeAndNoButton()
    {
        await OpenAsync(Route);
        await Page.EmulateMediaAsync(new() { Media = Media.Print });

        var block = Page.Locator("#cdb-long");
        await Expect(block.Locator(".bit-cdb-pre")).ToHaveCSSAsync("white-space", "pre-wrap");
        await Expect(block.Locator(".bit-cdb-bdy")).ToHaveCSSAsync("overflow-x", "visible");
        await Expect(block).ToHaveCSSAsync("break-inside", "avoid");
        await Expect(block.Locator(".bit-cdb-cpb")).ToBeHiddenAsync();

        var sizes = await block.Locator(".bit-cdb-bdy").EvaluateAsync<double[]>("e => [e.scrollWidth, e.clientWidth]");
        Assert.IsTrue(sizes[0] <= sizes[1] + 1, "Nothing of the line is left beyond the edge.");

        // A block that scrolls on the screen is printed at its full height.
        await Expect(Page.Locator("#cdb-max .bit-cdb-bdy")).ToHaveCSSAsync("max-height", "none");
    }

    // ---------- accessibility ----------

    [TestMethod]
    [DataRow("basic")]
    [DataRow("highlighting")]
    [DataRow("terminal")]
    [DataRow("copy")]
    [DataRow("scroll")]
    public async Task Axe_EverySection_HasNoViolations(string section)
    {
        await OpenAsync(Route);

        await AssertNoAxeViolationsAsync($"#{section}");
    }

    private Task PrepareClipboardAsync() => Page.AddInitScriptAsync(ClipboardRecorder);

    private async Task ExpectClipboardAsync(string expected)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        string last;

        // The copy is a round trip to the script, so the text lands a moment after the press.
        while ((last = await Page.EvaluateAsync<string>("() => (window.__e2eClipboard ?? []).at(-1) ?? ''")) != expected && watch.ElapsedMilliseconds < 15000)
        {
            await Task.Delay(100);
        }

        Assert.AreEqual(expected, last, "The clipboard holds exactly the code.");
    }
}
