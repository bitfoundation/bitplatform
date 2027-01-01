using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of BitRichTextEditor on <c>/e2e/rich-text-editor</c>: typing into the contenteditable surface and
/// the two-way HTML Value (debounced, OnChange, set and cleared by the page, sanitized on the way in), the placeholder,
/// Height/MaxHeight/Resizable/SpellCheck, every BitRichTextEditorToolbar group, every formatting command applied to a
/// selection from the toolbar and from the keyboard (inline marks, scripts, block formats, lists, task lists, indent,
/// quote and code blocks, alignment, direction, rules, clear formatting, undo/redo, fonts and colors with and without a
/// palette), the link, image, table, media, find, emoji, color and help panels, the source view, full screen,
/// custom toolbar items and order, custom keyboard shortcuts, the selection toolbar, mentions, the slash menu, the
/// markdown input rules and SmartTypography, the sanitization policy and plain-text paste, image upload, the form
/// contract (Label, Required, Description, ShowCount/MaxLength, EditForm validation, ErrorMessage, Invalid), the
/// events, the Localizer, the imperative API, ReadOnly and Disabled (with the page's handlers dropped), the BitParams
/// cascade, Style/Class/Styles/Classes and the public CSS variables, RTL, Escape inside a dialog, prerendering and
/// unmounting.
/// </summary>
[TestClass]
[E2ERetry]
public class BitRichTextEditorE2ETests : E2ETestBase
{
    private const string Route = "/e2e/rich-text-editor";

    private static readonly byte[] TinyPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    private ILocator Surface(string id) => Page.Locator($"#{id} .bit-rte-edt");

    private ILocator Btn(string id, string label) => Page.Locator($"#{id} .bit-rte-tlb button[aria-label='{label}']");

    private Task<bool> SelectTextAsync(string id, string text) => Page.Locator($"#{id}").EvaluateAsync<bool>(@"(root, text) => {
        const ed = root.querySelector('.bit-rte-edt');
        ed.focus();
        const walker = document.createTreeWalker(ed, NodeFilter.SHOW_TEXT);
        let n;
        while ((n = walker.nextNode())) {
            const i = n.nodeValue.indexOf(text);
            if (i >= 0) {
                const r = document.createRange();
                r.setStart(n, i);
                r.setEnd(n, i + text.length);
                const s = getSelection();
                s.removeAllRanges();
                s.addRange(r);
                return true;
            }
        }
        return false;
    }", text);

    // Selects from the start of the first text holding `from` to the end of the first text after it holding `to`, which
    // may be in another node: a selection across marks and blocks.
    private Task<bool> SelectAcrossAsync(string id, string from, string to) => Page.Locator($"#{id}").EvaluateAsync<bool>(@"(root, [from, to]) => {
        const ed = root.querySelector('.bit-rte-edt');
        ed.focus();
        const walker = document.createTreeWalker(ed, NodeFilter.SHOW_TEXT);
        const r = document.createRange();
        let started = false, n;
        while ((n = walker.nextNode())) {
            if (!started) {
                const i = n.nodeValue.indexOf(from);
                if (i < 0) continue;
                r.setStart(n, i);
                started = true;
                const j = n.nodeValue.indexOf(to, i);
                if (j >= 0) { r.setEnd(n, j + to.length); break; }
                continue;
            }
            const j = n.nodeValue.indexOf(to);
            if (j >= 0) { r.setEnd(n, j + to.length); break; }
        }
        if (!started || r.collapsed) return false;
        const s = getSelection();
        s.removeAllRanges();
        s.addRange(r);
        return true;
    }", new[] { from, to });

    // Puts markup into the surface the way a value set from .NET does, before anything is edited.
    private Task SetHtmlAsync(string id, string html) => Surface(id).EvaluateAsync(
        "(e, html) => BitBlazorUI.RichTextEditor.setHtml(e, html)", html);

    // Waits for the surface to hold exactly this markup, less the marker comments Blazor rendered into it, and fails
    // with what it holds instead. A style the editor wrote ends in the semicolon the browser serializes it with, which
    // the stored value does not have, so that is left out too.
    private async Task ExpectMarkupAsync(string id, string html)
    {
        const string read = "e => { const c = e.cloneNode(true); const w = document.createTreeWalker(c, NodeFilter.SHOW_COMMENT); const all = []; let n; while ((n = w.nextNode())) all.push(n); all.forEach(x => x.remove()); c.querySelectorAll('[style]').forEach(x => x.setAttribute('style', x.getAttribute('style').replace(/;\\s*$/, ''))); return c.innerHTML; }";
        try
        {
            await Surface(id).EvaluateAsync($"async (e, html) => {{ const read = {read}; for (let i = 0; i < 100; i++) {{ if (read(e) === html) return; await new Promise(r => setTimeout(r, 50)); }} throw new Error('timeout'); }}", html);
        }
        catch (PlaywrightException)
        {
            Assert.AreEqual(html, await Surface(id).EvaluateAsync<string>(read));
            throw;
        }
    }

    private Task SelectElementAsync(string id, string selector) => Page.Locator($"#{id}").EvaluateAsync(@"(root, selector) => {
        const ed = root.querySelector('.bit-rte-edt');
        ed.focus();
        const r = document.createRange();
        r.selectNodeContents(ed.querySelector(selector));
        const s = getSelection();
        s.removeAllRanges();
        s.addRange(r);
    }", selector);

    private Task CaretAtEndAsync(string id) => Page.Locator($"#{id}").EvaluateAsync(@"root => {
        const ed = root.querySelector('.bit-rte-edt');
        ed.focus();
        const walker = document.createTreeWalker(ed, NodeFilter.SHOW_TEXT);
        let last = null, n;
        while ((n = walker.nextNode())) last = n;
        const r = document.createRange();
        if (last) { r.setStart(last, last.nodeValue.length); } else { r.selectNodeContents(ed.lastElementChild || ed); r.collapse(false); }
        r.collapse(true);
        const s = getSelection();
        s.removeAllRanges();
        s.addRange(r);
    }");

    private Task<string> HtmlAsync(string id) => Surface(id).EvaluateAsync<string>("e => e.innerHTML");

    private async Task EmptyAsync(string id)
    {
        await Surface(id).ClickAsync();
        await Page.Keyboard.PressAsync("Control+a");
        await Page.Keyboard.PressAsync("Delete");
    }

    [TestMethod]
    public async Task Prerender_TheServerHtmlHoldsTheToolbarAndTheSanitizedValue()
    {
        var response = await Page.APIRequest.GetAsync($"{BaseUrl}{Route}");
        var html = await response.TextAsync();

        StringAssert.Contains(html, "<div id=\"rte-basic\" class=\"bit-rte\"><div role=\"toolbar\" aria-label=\"Formatting\"");
        StringAssert.Contains(html, "contenteditable=\"true\" data-placeholder=\"Write something...\"><p>Initial <strong>bound</strong> value</p></div>");
        StringAssert.Contains(html, "<span id=\"status\">Loading</span>");

        await OpenAsync(Route);
        await Expect(Surface("rte-basic").Locator("strong")).ToHaveTextAsync("bound");
    }

    [TestMethod]
    public async Task Value_TypingUpdatesTheBoundHtml_AfterTheDebounce_AndRaisesOnChange()
    {
        await OpenAsync(Route);

        var surface = Surface("rte-basic");
        await Expect(surface).ToHaveAttributeAsync("role", "textbox");
        await Expect(surface).ToHaveAttributeAsync("aria-multiline", "true");
        await Expect(surface).ToHaveAttributeAsync("contenteditable", "true");

        await CaretAtEndAsync("rte-basic");
        await Page.Keyboard.TypeAsync(" typed");

        await Expect(Page.Locator("#value")).ToHaveTextAsync("<p>Initial <strong>bound</strong> value typed</p>");
        await Expect(Page.Locator("#last-change")).ToHaveTextAsync("<p>Initial <strong>bound</strong> value typed</p>");
        Assert.IsTrue(int.Parse((await Page.Locator("#change-count").TextContentAsync())!) >= 1);
    }

    [TestMethod]
    public async Task Value_SetByThePage_ReachesTheSurface_AndIsSanitized()
    {
        await OpenAsync(Route);

        await Page.ClickAsync("#btn-set-value");
        await Expect(Surface("rte-basic").Locator("h2")).ToHaveTextAsync("Set from the page");
        await Expect(Surface("rte-basic").Locator("em")).ToHaveTextAsync("content");

        await Page.ClickAsync("#btn-set-unsafe");
        await Expect(Surface("rte-basic")).ToContainTextAsync("safe");
        var html = await HtmlAsync("rte-basic");
        Assert.IsFalse(html.Contains("<script", StringComparison.OrdinalIgnoreCase), html);
        Assert.IsFalse(html.Contains("onclick", StringComparison.OrdinalIgnoreCase), html);
        Assert.IsFalse(html.Contains("onerror", StringComparison.OrdinalIgnoreCase), html);
        Assert.IsFalse(html.Contains("javascript:", StringComparison.OrdinalIgnoreCase), html);
        await Surface("rte-basic").ClickAsync();
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => window.__rteInjected === undefined"));

        // Clearing the value empties the surface, which shows the placeholder again.
        await Page.ClickAsync("#btn-clear-value");
        await Expect(Surface("rte-basic")).ToHaveTextAsync("");
        await Expect(Surface("rte-basic")).ToHaveAttributeAsync("aria-placeholder", "Write something...");
        var placeholder = await Surface("rte-basic").EvaluateAsync<string>("e => getComputedStyle(e.querySelector('p') || e, '::before').content");
        StringAssert.Contains(placeholder, "Write something...");
    }

    [TestMethod]
    public async Task Size_HeightMaxHeightResizableAndSpellCheck()
    {
        await OpenAsync(Route);

        var surface = Surface("rte-size");
        StringAssert.Contains(await Page.Locator("#rte-size").GetAttributeAsync("style"), "--bit-RichTextEditor-height:8rem");
        await Expect(surface).ToHaveAttributeAsync("spellcheck", "false");
        await Expect(surface).ToHaveClassAsync(HasClass("bit-rte-edt-rsz"));
        await Expect(surface).ToHaveCSSAsync("resize", "vertical");
        var initial = (await surface.BoundingBoxAsync())!.Height;
        Assert.AreEqual(128, initial, 2, "the surface starts at Height");

        // It grows with the content up to MaxHeight, then scrolls.
        await surface.ClickAsync();
        for (var i = 0; i < 20; i++) await Page.Keyboard.PressAsync("Enter");
        await Page.WaitForFunctionAsync("() => Math.abs(document.querySelector('#rte-size .bit-rte-edt').getBoundingClientRect().height - 224) < 2");
        Assert.IsTrue(await surface.EvaluateAsync<bool>("e => e.scrollHeight > e.clientHeight"));
    }

    [TestMethod]
    [DataRow("None", new string[0])]
    [DataRow("History", new[] { "Undo", "Redo" })]
    [DataRow("BlockFormat", new[] { "Paragraph format" })]
    [DataRow("Inline", new[] { "Bold", "Italic", "Underline", "Strikethrough", "Inline code" })]
    [DataRow("Lists", new[] { "Bullet list", "Numbered list", "Task list" })]
    [DataRow("Blocks", new[] { "Block quote", "Code block" })]
    [DataRow("Link", new[] { "Insert or edit link", "Remove link" })]
    [DataRow("Alignment", new[] { "Align left", "Align center", "Align right", "Justify" })]
    [DataRow("Clear", new[] { "Clear formatting" })]
    [DataRow("Image", new[] { "Insert image", "Float image left", "Center image", "Float image right" })]
    [DataRow("Color", new[] { "Text color", "Remove text color", "Highlight color", "Remove highlight" })]
    [DataRow("Font", new[] { "Font family", "Font size" })]
    [DataRow("Indent", new[] { "Decrease indent", "Increase indent" })]
    [DataRow("Script", new[] { "Subscript", "Superscript" })]
    [DataRow("Source", new[] { "HTML source view" })]
    [DataRow("Table", new[] { "Insert table", "Insert row above", "Insert row below", "Insert column before", "Insert column after", "Delete row", "Delete column", "Toggle header row", "Merge cells", "Split cell", "Delete table" })]
    [DataRow("Media", new[] { "Embed media" })]
    [DataRow("Rule", new[] { "Horizontal rule" })]
    [DataRow("Emoji", new[] { "Insert emoji" })]
    [DataRow("Find", new[] { "Find and replace" })]
    [DataRow("FullScreen", new[] { "Toggle full screen" })]
    [DataRow("Direction", new[] { "Left to right", "Right to left" })]
    [DataRow("Help", new[] { "Keyboard shortcuts" })]
    public async Task Toolbar_EachGroup_RendersItsControls(string group, string[] labels)
    {
        await OpenAsync(Route);

        await Page.Locator("#toolbar-select").SelectOptionAsync(group);
        await Expect(Page.Locator("#toolbar-name")).ToHaveTextAsync(group);

        var controls = Page.Locator("#rte-groups .bit-rte-tlb").Locator("button, select, input");
        var names = await controls.EvaluateAllAsync<string[]>("els => els.map(e => e.getAttribute('aria-label'))");
        CollectionAssert.AreEquivalent(labels, names, $"{group}: {string.Join(", ", names)}");
        await Expect(Page.Locator("#rte-groups .bit-rte-tlb .bit-rte-grp")).ToHaveCountAsync(labels.Length == 0 ? 0 : 1);
    }

    // The divider stands ahead of its group: between the two groups it divides on one row, and past the edge of the
    // toolbar - where the root clips it - for a group that starts a wrapped row, so no row starts or ends with one.
    [TestMethod]
    [DataRow("rte-ext", false)]
    [DataRow("rte-groups", true)]
    public async Task Toolbar_ADivider_OnlyShowsBetweenTwoGroupsOfOneRow(string id, bool rtl)
    {
        await OpenAsync(Route);

        await Page.Locator("#toolbar-select").SelectOptionAsync("AllExtended");
        await Expect(Page.Locator("#rte-groups .bit-rte-grp")).ToHaveCountAsync(22);

        var result = await Page.Locator($"#{id}").EvaluateAsync<string>(@"(root, rtl) => {
            if (rtl) root.dir = 'rtl';
            root.style.width = '420px';
            const rect = el => { const r = el.getBoundingClientRect(); return rtl ? { start: -r.right, end: -r.left, top: r.top } : { start: r.left, end: r.right, top: r.top }; };
            const toolbar = rect(root.querySelector('.bit-rte-tlb'));
            const groups = [...root.querySelectorAll('.bit-rte-grp')];
            const errors = [];
            let wrapped = 0, divided = 0;
            if (getComputedStyle(groups[0], '::before').content !== 'none') errors.push('the first group has a divider');
            for (let i = 1; i < groups.length; i++) {
                const style = getComputedStyle(groups[i], '::before');
                const group = rect(groups[i]), previous = rect(groups[i - 1]);
                const start = group.start + parseFloat(style.insetInlineStart);
                const width = parseFloat(style.borderInlineStartWidth);
                const end = start + width;
                if (group.start < previous.end) {
                    wrapped++;
                    if (end > toolbar.start + 0.1) errors.push(i + ' starts a row with a divider');
                } else {
                    divided++;
                    if (!(width > 0 && start > previous.end && end < group.start)) errors.push(i + ' is not divided from the group before it');
                }
            }
            if (!wrapped || !divided) errors.push('wrapped ' + wrapped + ', divided ' + divided);
            if (getComputedStyle(root).overflowX !== 'clip') errors.push('the root does not clip');
            return errors.join('; ');
        }", rtl);

        Assert.AreEqual(string.Empty, result);
    }

    // The root clips what leaves it and the toolbar does not scroll, so a control past the edge could not be reached.
    [TestMethod]
    [DataRow("rte-ext", false)]
    [DataRow("rte-groups", true)]
    public async Task Toolbar_AGroupWiderThanTheToolbar_WrapsInsideIt(string id, bool rtl)
    {
        await OpenAsync(Route);

        await Page.Locator("#toolbar-select").SelectOptionAsync("AllExtended");
        await Expect(Page.Locator("#rte-groups .bit-rte-grp")).ToHaveCountAsync(22);

        var result = await Page.Locator($"#{id}").EvaluateAsync<string>(@"(root, rtl) => {
            if (rtl) root.dir = 'rtl';
            root.style.width = '320px';
            const toolbar = root.querySelector('.bit-rte-tlb').getBoundingClientRect();
            const controls = [...root.querySelectorAll('.bit-rte-tlb :is(button, select, input)')];
            const errors = controls.filter(c => {
                const r = c.getBoundingClientRect();
                return r.left < toolbar.left - 0.1 || r.right > toolbar.right + 0.1 || r.bottom > toolbar.bottom + 0.1;
            }).map(c => c.getAttribute('aria-label') + ' is outside the toolbar');
            const table = root.querySelector('[aria-label=""Insert table""]').closest('.bit-rte-grp');
            if (new Set([...table.children].map(c => c.getBoundingClientRect().top)).size < 2) errors.push('the table group does not wrap');
            return errors.join('; ');
        }", rtl);

        Assert.AreEqual(string.Empty, result);
    }

    // An app can restyle the toolbar into one row that scrolls, which has to overflow rather than squeeze its groups.
    [TestMethod]
    public async Task Toolbar_RestyledIntoOneScrollingRow_KeepsItsGroupsOnOneLine()
    {
        await OpenAsync(Route);

        var result = await Page.Locator("#rte-ext").EvaluateAsync<string>(@"root => {
            root.style.width = '800px';
            const toolbar = root.querySelector('.bit-rte-tlb');
            toolbar.style.flexWrap = 'nowrap';
            toolbar.style.overflowX = 'auto';
            const errors = [...root.querySelectorAll('.bit-rte-grp')].filter(g => {
                const rects = [...g.children].map(c => c.getBoundingClientRect());
                return rects.some(r => r.top >= rects[0].bottom);
            }).map(g => g.firstElementChild.getAttribute('aria-label') + ' starts a group that wraps');
            if (toolbar.scrollWidth <= toolbar.clientWidth) errors.push('the toolbar does not scroll');
            return errors.join('; ');
        }");

        Assert.AreEqual(string.Empty, result);
    }

    [TestMethod]
    public async Task Toolbar_AllAndAllExtended_RenderTheirGroups()
    {
        await OpenAsync(Route);

        await Expect(Page.Locator("#rte-groups .bit-rte-grp")).ToHaveCountAsync(8);
        await Page.Locator("#toolbar-select").SelectOptionAsync("AllExtended");
        await Expect(Page.Locator("#rte-groups .bit-rte-grp")).ToHaveCountAsync(22);
    }

    [TestMethod]
    [DataRow("Bold", "b")]
    [DataRow("Italic", "i")]
    [DataRow("Underline", "u")]
    [DataRow("Strikethrough", "strike")]
    [DataRow("Inline code", "code")]
    [DataRow("Subscript", "sub")]
    [DataRow("Superscript", "sup")]
    public async Task Inline_EachMark_IsAppliedToTheSelection_AndReportedOnItsButton(string label, string tag)
    {
        await OpenAsync(Route);

        Assert.IsTrue(await SelectTextAsync("rte-ext", "beta"));
        var button = Btn("rte-ext", label);
        await button.ClickAsync();

        await Expect(Surface("rte-ext").Locator(tag)).ToHaveTextAsync("beta");
        await Expect(Page.Locator("#ext-value")).ToContainTextAsync($"<{tag}>beta</{tag}>");
        await Expect(button).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(button).ToHaveClassAsync(HasClass("bit-rte-act"));

        // Applied again, it comes off.
        await button.ClickAsync();
        await Expect(Surface("rte-ext").Locator(tag)).ToHaveCountAsync(0);
        await Expect(button).ToHaveAttributeAsync("aria-pressed", "false");
    }

    // The marks are the editor's own DOM edits rather than the engines' execCommand, so each one leaves exactly this
    // markup in Chromium, Firefox and WebKit alike.
    [TestMethod]
    [DataRow("Bold", "<p>alpha beta gamma</p>", "beta", "beta", "<p>alpha <b>beta</b> gamma</p>")]
    [DataRow("Bold", "<p>alpha <i>beta</i> gamma</p>", "pha", "be", "<p>al<b>pha </b><i><b>be</b>ta</i> gamma</p>")]
    [DataRow("Bold", "<p><b>alpha beta gamma</b></p>", "beta", "beta", "<p><b>alpha </b>beta<b> gamma</b></p>")]
    [DataRow("Bold", "<p><strong>alpha beta</strong> gamma</p>", "beta", "beta", "<p><strong>alpha </strong>beta gamma</p>")]
    [DataRow("Bold", "<p><b>alpha</b> beta</p>", "alpha", "beta", "<p><b>alpha beta</b></p>")]
    [DataRow("Italic", "<p>alpha</p><p>beta</p>", "pha", "be", "<p>al<i>pha</i></p><p><i>be</i>ta</p>")]
    [DataRow("Underline", "<p>alpha beta gamma</p>", "beta", "beta", "<p>alpha <u>beta</u> gamma</p>")]
    [DataRow("Strikethrough", "<p><s>alpha beta</s></p>", "alpha", "alpha", "<p>alpha<s> beta</s></p>")]
    [DataRow("Subscript", "<p>x<sup>2</sup></p>", "2", "2", "<p>x<sub>2</sub></p>")]
    [DataRow("Superscript", "<p>alpha beta gamma</p>", "beta", "beta", "<p>alpha <sup>beta</sup> gamma</p>")]
    [DataRow("Inline code", "<p>alpha <code>beta</code> gamma</p>", "beta", "beta", "<p>alpha beta gamma</p>")]
    [DataRow("Clear formatting", "<p><b>al<a href=\"https://example.com/\">pha</a></b> <span style=\"color: red\">beta</span> <u><i>gamma</i></u></p>", "al", "gamma", "<p>al<a href=\"https://example.com/\">pha</a> beta gamma</p>")]
    public async Task Marks_EachCommand_WritesTheSameMarkupInEveryEngine(string label, string start, string from, string to, string expected)
    {
        await OpenAsync(Route);

        await SetHtmlAsync("rte-ext", start);
        await ExpectMarkupAsync("rte-ext", start);
        Assert.IsTrue(await SelectAcrossAsync("rte-ext", from, to));
        await Btn("rte-ext", label).ClickAsync();

        await ExpectMarkupAsync("rte-ext", expected);
        await Expect(Page.Locator("#ext-value")).ToHaveTextAsync(expected);

        // A mark is one step.
        await Btn("rte-ext", "Undo").ClickAsync();
        await ExpectMarkupAsync("rte-ext", start);
    }

    [TestMethod]
    public async Task Marks_AppliedAgainOverTheSelection_ComeOffTheSameText()
    {
        await OpenAsync(Route);

        Assert.IsTrue(await SelectAcrossAsync("rte-ext", "pha", "be"));
        await Btn("rte-ext", "Bold").ClickAsync();
        await Expect(Page.Locator("#ext-value")).ToHaveTextAsync("<p>al<b>pha be</b>ta gamma</p>");
        // The selection stays on what was marked, so the same button takes it off again.
        await Expect(Btn("rte-ext", "Bold")).ToHaveAttributeAsync("aria-pressed", "true");
        await Btn("rte-ext", "Bold").ClickAsync();
        await Expect(Page.Locator("#ext-value")).ToHaveTextAsync("<p>alpha beta gamma</p>");
        await Expect(Btn("rte-ext", "Bold")).ToHaveAttributeAsync("aria-pressed", "false");
    }

    [TestMethod]
    public async Task Marks_SetAtACaret_ApplyToTheTextTypedThere()
    {
        await OpenAsync(Route);

        var bold = Btn("rte-ext", "Bold");
        await CaretAtEndAsync("rte-ext");
        await bold.ClickAsync();
        await Expect(bold).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Btn("rte-ext", "Undo")).ToBeDisabledAsync();

        await Page.Keyboard.TypeAsync("XY");
        await Expect(Page.Locator("#ext-value")).ToHaveTextAsync("<p>alpha beta gamma<b>XY</b></p>");

        // Turned off at the caret, the text typed next is out of the mark again.
        await bold.ClickAsync();
        await Expect(bold).ToHaveAttributeAsync("aria-pressed", "false");
        await Page.Keyboard.TypeAsync("Z");
        await Expect(Page.Locator("#ext-value")).ToHaveTextAsync("<p>alpha beta gamma<b>XY</b>Z</p>");

        // A mark set at a caret is gone once the caret moves.
        await Btn("rte-ext", "Italic").ClickAsync();
        await Expect(Btn("rte-ext", "Italic")).ToHaveAttributeAsync("aria-pressed", "true");
        await Page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Btn("rte-ext", "Italic")).ToHaveAttributeAsync("aria-pressed", "false");
        await Page.Keyboard.TypeAsync("W");
        await Expect(Surface("rte-ext").Locator("i")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task Marks_TheBrowsersOwnFormatInput_RunsTheEditorsCommand()
    {
        await OpenAsync(Route);

        Assert.IsTrue(await SelectTextAsync("rte-ext", "beta"));
        await Surface("rte-ext").EvaluateAsync(
            "e => e.dispatchEvent(new InputEvent('beforeinput', { inputType: 'formatItalic', bubbles: true, cancelable: true }))");
        await Expect(Page.Locator("#ext-value")).ToHaveTextAsync("<p>alpha <i>beta</i> gamma</p>");
        await Expect(Btn("rte-ext", "Italic")).ToHaveAttributeAsync("aria-pressed", "true");
    }

    [TestMethod]
    [DataRow("h1")]
    [DataRow("h2")]
    [DataRow("h3")]
    [DataRow("h4")]
    [DataRow("h5")]
    [DataRow("h6")]
    [DataRow("blockquote")]
    [DataRow("pre")]
    [DataRow("p")]
    public async Task BlockFormat_EachFormat_ReplacesTheBlockAtTheCaret(string format)
    {
        await OpenAsync(Route);

        await SelectTextAsync("rte-ext", "beta");
        var select = Page.Locator("#rte-ext select[aria-label='Paragraph format']");
        if (format == "p")
        {
            await select.SelectOptionAsync("h2");
            await Expect(Surface("rte-ext").Locator("h2")).ToHaveCountAsync(1);
            await SelectTextAsync("rte-ext", "beta");
        }

        await select.SelectOptionAsync(format);
        await Expect(Surface("rte-ext").Locator($"{format}")).ToContainTextAsync("alpha beta gamma");
        await Expect(Page.Locator("#ext-value")).ToContainTextAsync($"<{format}");
        await Expect(select).ToHaveValueAsync(format);
    }

    [TestMethod]
    public async Task Lists_BulletNumberedAndTaskLists()
    {
        await OpenAsync(Route);

        await SelectTextAsync("rte-ext", "beta");
        await Btn("rte-ext", "Bullet list").ClickAsync();
        await Expect(Surface("rte-ext").Locator("ul > li")).ToHaveTextAsync("alpha beta gamma");
        await Expect(Btn("rte-ext", "Bullet list")).ToHaveAttributeAsync("aria-pressed", "true");

        await Btn("rte-ext", "Numbered list").ClickAsync();
        await Expect(Surface("rte-ext").Locator("ol > li")).ToHaveTextAsync("alpha beta gamma");
        await Expect(Surface("rte-ext").Locator("ul")).ToHaveCountAsync(0);
        await Expect(Btn("rte-ext", "Numbered list")).ToHaveAttributeAsync("aria-pressed", "true");

        await Btn("rte-ext", "Task list").ClickAsync();
        var tasks = Surface("rte-ext").Locator("ul.bit-rte-tasks > li");
        await Expect(tasks).ToHaveCountAsync(1);
        await Expect(tasks).ToHaveAttributeAsync("data-checked", "false");
        await Expect(Page.Locator("#ext-value")).ToContainTextAsync("bit-rte-tasks");
        await Expect(Btn("rte-ext", "Task list")).ToHaveAttributeAsync("aria-pressed", "true");

        // Ticking the box of an item checks it.
        var box = await tasks.BoundingBoxAsync();
        var rtl = await tasks.EvaluateAsync<bool>("li => getComputedStyle(li).direction === 'rtl'");
        await Page.Mouse.ClickAsync(rtl ? box!.X + box.Width - 6 : box!.X + 6, box.Y + box.Height / 2);
        await Expect(tasks).ToHaveAttributeAsync("data-checked", "true");
    }

    // The lists and their indentation are the editor's own DOM edits rather than the engines' execCommand, so each one
    // leaves exactly this markup in Chromium, Firefox and WebKit alike.
    [TestMethod]
    [DataRow("Bullet list", "<p>alpha</p><p>beta</p>", "alpha", "beta", "<ul><li>alpha</li><li>beta</li></ul>")]
    [DataRow("Numbered list", "<p dir=\"rtl\">alpha</p>", "alpha", "alpha", "<ol><li dir=\"rtl\">alpha</li></ol>")]
    [DataRow("Bullet list", "<ul><li>alpha</li><li>beta</li><li>gamma</li></ul>", "beta", "beta", "<ul><li>alpha</li></ul><p>beta</p><ul><li>gamma</li></ul>")]
    [DataRow("Numbered list", "<ul><li>alpha</li><li>beta</li></ul>", "alpha", "alpha", "<ol><li>alpha</li><li>beta</li></ol>")]
    [DataRow("Numbered list", "<ul class=\"bit-rte-tasks\"><li data-checked=\"true\">alpha</li></ul>", "alpha", "alpha", "<ol><li>alpha</li></ol>")]
    [DataRow("Bullet list", "<ul><li>alpha</li></ul><p>beta</p>", "beta", "beta", "<ul><li>alpha</li><li>beta</li></ul>")]
    [DataRow("Bullet list", "<h2>alpha</h2>", "alpha", "alpha", "<ul><li><h2>alpha</h2></li></ul>")]
    [DataRow("Increase indent", "<ul><li>alpha</li><li>beta</li><li>gamma</li></ul>", "beta", "gamma", "<ul><li>alpha<ul><li>beta</li><li>gamma</li></ul></li></ul>")]
    [DataRow("Increase indent", "<ul><li>alpha</li><li>beta</li></ul>", "alpha", "alpha", "<ul><li>alpha</li><li>beta</li></ul>")]
    [DataRow("Decrease indent", "<ul><li>alpha<ul><li>beta</li><li>gamma</li></ul></li></ul>", "beta", "beta", "<ul><li>alpha</li><li>beta<ul><li>gamma</li></ul></li></ul>")]
    [DataRow("Decrease indent", "<ul><li>alpha</li><li>beta</li></ul>", "alpha", "alpha", "<p>alpha</p><ul><li>beta</li></ul>")]
    public async Task Lists_EachCommand_WritesTheSameMarkupInEveryEngine(string control, string start, string from, string to, string expected)
    {
        await OpenAsync(Route);

        await SetHtmlAsync("rte-ext", start);
        await ExpectMarkupAsync("rte-ext", start);
        Assert.IsTrue(await SelectAcrossAsync("rte-ext", from, to));
        await Btn("rte-ext", control).ClickAsync();

        await ExpectMarkupAsync("rte-ext", expected);
        if (expected != start)
        {
            await Expect(Page.Locator("#ext-value")).ToHaveTextAsync(expected);

            // A list command is one step.
            await Btn("rte-ext", "Undo").ClickAsync();
            await ExpectMarkupAsync("rte-ext", start);
        }
    }

    [TestMethod]
    public async Task Lists_TheToolbarFollowsTheListAtTheCaret()
    {
        await OpenAsync(Route);

        await SetHtmlAsync("rte-ext", "<ol><li>alpha</li></ol><ul><li>beta</li></ul><ul class=\"bit-rte-tasks\"><li data-checked=\"false\">gamma</li></ul>");
        await SelectTextAsync("rte-ext", "alpha");
        await Expect(Btn("rte-ext", "Numbered list")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Btn("rte-ext", "Bullet list")).ToHaveAttributeAsync("aria-pressed", "false");
        await SelectTextAsync("rte-ext", "beta");
        await Expect(Btn("rte-ext", "Bullet list")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Btn("rte-ext", "Numbered list")).ToHaveAttributeAsync("aria-pressed", "false");
        await SelectTextAsync("rte-ext", "gamma");
        await Expect(Btn("rte-ext", "Task list")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Btn("rte-ext", "Bullet list")).ToHaveAttributeAsync("aria-pressed", "false");
    }

    [TestMethod]
    public async Task Indent_OutsideAList_StepsTheMarginOnTheStartingSide()
    {
        await OpenAsync(Route);

        await SetHtmlAsync("rte-ext", "<p>alpha</p><p dir=\"rtl\">beta</p>");
        await SelectAcrossAsync("rte-ext", "alpha", "beta");
        await Btn("rte-ext", "Increase indent").ClickAsync();
        await Expect(Surface("rte-ext").Locator("p").First).ToHaveCSSAsync("margin-left", "40px");
        await Expect(Surface("rte-ext").Locator("p").Last).ToHaveCSSAsync("margin-right", "40px");
        await Expect(Page.Locator("#ext-value")).ToContainTextAsync("<p style=\"margin-left: 40px\">alpha</p>");

        await SelectAcrossAsync("rte-ext", "alpha", "beta");
        await Btn("rte-ext", "Increase indent").ClickAsync();
        await Expect(Surface("rte-ext").Locator("p").First).ToHaveCSSAsync("margin-left", "80px");

        await SelectAcrossAsync("rte-ext", "alpha", "beta");
        await Btn("rte-ext", "Decrease indent").ClickAsync();
        await SelectAcrossAsync("rte-ext", "alpha", "beta");
        await Btn("rte-ext", "Decrease indent").ClickAsync();
        await ExpectMarkupAsync("rte-ext", "<p>alpha</p><p dir=\"rtl\">beta</p>");
    }

    [TestMethod]
    public async Task Indent_NestsAListItem_AndOutdentBringsItBack()
    {
        await OpenAsync(Route);

        await Surface("rte-ext").ClickAsync();
        await Page.Keyboard.PressAsync("Control+a");
        await Page.Keyboard.TypeAsync("one");
        await Page.Keyboard.PressAsync("Enter");
        await Page.Keyboard.TypeAsync("two");
        await Expect(Surface("rte-ext").Locator("p")).ToHaveCountAsync(2);
        await Page.Keyboard.PressAsync("Control+a");
        await Btn("rte-ext", "Bullet list").ClickAsync();
        await Expect(Surface("rte-ext").Locator("ul > li")).ToHaveCountAsync(2);

        await SelectTextAsync("rte-ext", "two");
        await Btn("rte-ext", "Increase indent").ClickAsync();
        await Expect(Surface("rte-ext").Locator("ul ul > li, ul > li > ul > li")).ToHaveTextAsync("two");

        await Btn("rte-ext", "Decrease indent").ClickAsync();
        await Expect(Surface("rte-ext").Locator("ul ul")).ToHaveCountAsync(0);
        await Expect(Surface("rte-ext").Locator("ul > li")).ToHaveCountAsync(2);
    }

    [TestMethod]
    public async Task Blocks_QuoteAndCodeBlockToggle()
    {
        await OpenAsync(Route);

        await SelectTextAsync("rte-ext", "beta");
        await Btn("rte-ext", "Block quote").ClickAsync();
        await Expect(Surface("rte-ext").Locator("blockquote")).ToContainTextAsync("alpha beta gamma");
        await Expect(Btn("rte-ext", "Block quote")).ToHaveAttributeAsync("aria-pressed", "true");
        await Btn("rte-ext", "Block quote").ClickAsync();
        await Expect(Surface("rte-ext").Locator("blockquote")).ToHaveCountAsync(0);

        await Btn("rte-ext", "Code block").ClickAsync();
        await Expect(Surface("rte-ext").Locator("pre")).ToContainTextAsync("alpha beta gamma");
        await Expect(Btn("rte-ext", "Code block")).ToHaveAttributeAsync("aria-pressed", "true");
    }

    // The block formats are the editor's own DOM edits rather than the engines' formatBlock, so each one leaves exactly
    // this markup in Chromium, Firefox and WebKit alike. A format is picked from the paragraph format list, or with the
    // toolbar button `control` names.
    [TestMethod]
    [DataRow("h2", "", "<p>alpha beta gamma</p>", "beta", "beta", "<h2>alpha beta gamma</h2>")]
    [DataRow("h1", "", "<p dir=\"rtl\">alpha</p><p style=\"text-align: center\">beta</p>", "pha", "be", "<h1 dir=\"rtl\">alpha</h1><h1 style=\"text-align: center\">beta</h1>")]
    [DataRow("pre", "", "<p>alpha <b>beta</b></p>", "alpha", "alpha", "<pre>alpha <b>beta</b></pre>")]
    [DataRow("p", "", "<pre>one\ntwo</pre>", "one", "one", "<p>one<br>two</p>")]
    [DataRow("blockquote", "", "<p>alpha</p><p>beta</p><p>gamma</p>", "beta", "beta", "<p>alpha</p><blockquote><p>beta</p></blockquote><p>gamma</p>")]
    [DataRow("blockquote", "", "<p>alpha</p><p>beta</p><p>gamma</p>", "alpha", "beta", "<blockquote><p>alpha</p><p>beta</p></blockquote><p>gamma</p>")]
    [DataRow("", "Block quote", "<blockquote><p>alpha</p><p>beta</p><p>gamma</p></blockquote>", "beta", "beta", "<blockquote><p>alpha</p></blockquote><p>beta</p><blockquote><p>gamma</p></blockquote>")]
    [DataRow("h3", "", "<blockquote><p>alpha</p></blockquote>", "alpha", "alpha", "<blockquote><h3>alpha</h3></blockquote>")]
    public async Task Blocks_EachFormat_WritesTheSameMarkupInEveryEngine(string format, string control, string start, string from, string to, string expected)
    {
        await OpenAsync(Route);

        await SetHtmlAsync("rte-ext", start);
        await ExpectMarkupAsync("rte-ext", start);
        Assert.IsTrue(await SelectAcrossAsync("rte-ext", from, to));
        if (control.Length > 0) await Btn("rte-ext", control).ClickAsync();
        else await Page.Locator("#rte-ext select[aria-label='Paragraph format']").SelectOptionAsync(format);

        await ExpectMarkupAsync("rte-ext", expected);
        await Expect(Page.Locator("#ext-value")).ToHaveTextAsync(expected);

        // A format is one step.
        await Btn("rte-ext", "Undo").ClickAsync();
        await ExpectMarkupAsync("rte-ext", start);
    }

    [TestMethod]
    public async Task Blocks_TheFormatListFollowsTheBlockAtTheCaret_AQuotedParagraphReadingAsAQuote()
    {
        await OpenAsync(Route);

        var select = Page.Locator("#rte-ext select[aria-label='Paragraph format']");
        await SetHtmlAsync("rte-ext", "<h4>alpha</h4><blockquote><p>beta</p></blockquote><pre>gamma</pre>");
        await SelectTextAsync("rte-ext", "alpha");
        await Expect(select).ToHaveValueAsync("h4");
        await SelectTextAsync("rte-ext", "beta");
        await Expect(select).ToHaveValueAsync("blockquote");
        await Expect(Btn("rte-ext", "Block quote")).ToHaveAttributeAsync("aria-pressed", "true");
        await SelectTextAsync("rte-ext", "gamma");
        await Expect(select).ToHaveValueAsync("pre");
        await Expect(Btn("rte-ext", "Code block")).ToHaveAttributeAsync("aria-pressed", "true");
    }

    [TestMethod]
    [DataRow("Align left", "left")]
    [DataRow("Align center", "center")]
    [DataRow("Align right", "right")]
    [DataRow("Justify", "justify")]
    public async Task Alignment_EachButton_AlignsTheBlock(string label, string align)
    {
        await OpenAsync(Route);

        await SelectTextAsync("rte-ext", "beta");
        await Btn("rte-ext", label).ClickAsync();

        var block = Surface("rte-ext").Locator("p, div").First;
        await Expect(block).ToHaveCSSAsync("text-align", align == "left" ? new Regex("^(left|start)$") : new Regex($"^{align}$"));
        await Expect(Btn("rte-ext", label)).ToHaveAttributeAsync("aria-pressed", "true");
        if (align != "left") await Expect(Page.Locator("#ext-value")).ToContainTextAsync($"text-align: {align}");
    }

    // The alignment is the editor's own text-align style rather than the engines' execCommand (Gecko wrote an align
    // attribute), so each button leaves exactly this markup in Chromium, Firefox and WebKit alike. A block that is laid
    // out that way already, by its direction, carries no style.
    [TestMethod]
    [DataRow("Align center", "<p>alpha</p><p>beta</p>", "alpha", "beta", "<p style=\"text-align: center\">alpha</p><p style=\"text-align: center\">beta</p>")]
    [DataRow("Align left", "<p style=\"text-align: center\">alpha</p>", "alpha", "alpha", "<p>alpha</p>")]
    [DataRow("Align left", "<p dir=\"rtl\">alpha</p>", "alpha", "alpha", "<p dir=\"rtl\" style=\"text-align: left\">alpha</p>")]
    [DataRow("Align right", "<p dir=\"rtl\" style=\"text-align: center\">alpha</p>", "alpha", "alpha", "<p dir=\"rtl\">alpha</p>")]
    [DataRow("Justify", "<p align=\"center\">alpha</p>", "alpha", "alpha", "<p style=\"text-align: justify\">alpha</p>")]
    [DataRow("Align right", "<p style=\"margin-left: 40px\">alpha</p>", "alpha", "alpha", "<p style=\"margin-left: 40px; text-align: right\">alpha</p>")]
    [DataRow("Align center", "<ul><li>alpha</li><li>beta</li></ul>", "beta", "beta", "<ul><li>alpha</li><li style=\"text-align: center\">beta</li></ul>")]
    [DataRow("Align right", "<h2>alpha</h2>", "alpha", "alpha", "<h2 style=\"text-align: right\">alpha</h2>")]
    public async Task Alignment_EachButton_WritesTheSameMarkupInEveryEngine(string control, string start, string from, string to, string expected)
    {
        await OpenAsync(Route);

        await SetHtmlAsync("rte-ext", start);
        await ExpectMarkupAsync("rte-ext", start);
        Assert.IsTrue(await SelectAcrossAsync("rte-ext", from, to));
        await Btn("rte-ext", control).ClickAsync();

        await ExpectMarkupAsync("rte-ext", expected);
        await Expect(Btn("rte-ext", control)).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Page.Locator("#ext-value")).ToHaveTextAsync(expected);

        // An alignment is one step.
        await Btn("rte-ext", "Undo").ClickAsync();
        await ExpectMarkupAsync("rte-ext", start);
    }

    // The colors and fonts are the editor's own spans rather than the engines' execCommand (which wrote <font> in some
    // engines and split the spans differently in each), so each control leaves exactly this markup in Chromium, Firefox
    // and WebKit alike. The colors are picked from the palette's swatches (Red, Green, Blue): Playwright's WebKit never
    // reports a value filled into a native color input.
    [TestMethod]
    [DataRow("Text color", "Red", "<p>alpha beta</p>", "beta", "beta", "<p>alpha <span style=\"color: rgb(255, 0, 0)\">beta</span></p>")]
    [DataRow("Text color", "Red", "<p><b>alpha</b> beta</p>", "alpha", "beta", "<p><span style=\"color: rgb(255, 0, 0)\"><b>alpha</b> beta</span></p>")]
    [DataRow("Text color", "Blue", "<p><span style=\"color: rgb(255, 0, 0)\">alpha beta gamma</span></p>", "beta", "beta", "<p><span style=\"color: rgb(255, 0, 0)\">alpha </span><span style=\"color: rgb(0, 0, 255)\">beta</span><span style=\"color: rgb(255, 0, 0)\"> gamma</span></p>")]
    [DataRow("Highlight color", "Green", "<p><span style=\"color: rgb(255, 0, 0)\">alpha</span></p>", "alpha", "alpha", "<p><span style=\"color: rgb(255, 0, 0); background-color: rgb(0, 170, 0)\">alpha</span></p>")]
    [DataRow("Remove text color", "", "<p><span style=\"color: rgb(255, 0, 0)\">alpha beta gamma</span></p>", "beta", "beta", "<p><span style=\"color: rgb(255, 0, 0)\">alpha </span>beta<span style=\"color: rgb(255, 0, 0)\"> gamma</span></p>")]
    [DataRow("Remove highlight", "", "<p style=\"background-color: rgb(0, 170, 0)\">alpha</p>", "alpha", "alpha", "<p>alpha</p>")]
    [DataRow("Font family", "Georgia", "<p>alpha</p><p>beta</p>", "alpha", "beta", "<p><span style=\"font-family: Georgia\">alpha</span></p><p><span style=\"font-family: Georgia\">beta</span></p>")]
    [DataRow("Font size", "20px", "<p><a href=\"https://bitplatform.dev\">alpha</a></p>", "alpha", "alpha", "<p><a href=\"https://bitplatform.dev\"><span style=\"font-size: 20px\">alpha</span></a></p>")]
    public async Task Styles_EachControl_WritesTheSameMarkupInEveryEngine(string control, string value, string start, string from, string to, string expected)
    {
        await OpenAsync(Route);

        await SetHtmlAsync("rte-colors", start);
        await ExpectMarkupAsync("rte-colors", start);
        Assert.IsTrue(await SelectAcrossAsync("rte-colors", from, to));
        await StyleAsync(control, value);

        await ExpectMarkupAsync("rte-colors", expected);
        await Expect(Page.Locator("#color-value")).ToHaveTextAsync(expected);

        // A color or a font is one step.
        await Surface("rte-colors").FocusAsync();
        await Page.Keyboard.PressAsync("Control+z");
        await ExpectMarkupAsync("rte-colors", start);
    }

    // A color or a font picked at a caret is for the text typed there next, as it was with the engines' commands.
    [TestMethod]
    public async Task Styles_PickedAtACaret_StyleWhatIsTypedNext()
    {
        await OpenAsync(Route);

        await SetHtmlAsync("rte-colors", "<p>alpha</p>");
        await SelectTextAsync("rte-colors", "alpha");
        await Page.Keyboard.PressAsync("End");
        // Nothing in the markup changes until something is typed, so each pick is waited for where the editor keeps it
        // (the command has put the focus back in the text by then).
        const string pending = "async (e, p) => { for (let i = 0; i < 100; i++) { const s = e._pendingMarks && e._pendingMarks.styles; if (s && p in s) return true; await new Promise(r => setTimeout(r, 50)); } return false; }";
        await StyleAsync("Text color", "Red");
        Assert.IsTrue(await Surface("rte-colors").EvaluateAsync<bool>(pending, "color"));
        await StyleAsync("Font size", "20px");
        Assert.IsTrue(await Surface("rte-colors").EvaluateAsync<bool>(pending, "font-size"));
        await Page.Keyboard.TypeAsync("xy");
        await ExpectMarkupAsync("rte-colors", "<p>alpha<span style=\"color: rgb(255, 0, 0); font-size: 20px\">xy</span></p>");
    }

    // Picks a color, a font or a removal on the palette editor's toolbar.
    private async Task StyleAsync(string control, string value)
    {
        switch (control)
        {
            case "Text color":
            case "Highlight color":
                await Btn("rte-colors", control).ClickAsync();
                await Page.Locator("#rte-colors .bit-rte-swatches button").Nth(Array.IndexOf(new[] { "Red", "Green", "Blue" }, value)).ClickAsync();
                break;
            case "Font family":
            case "Font size":
                await Page.Locator($"#rte-colors select[aria-label='{control}']").SelectOptionAsync(value);
                break;
            default:
                await Btn("rte-colors", control).ClickAsync();
                break;
        }
    }

    // A link is the editor's own anchor rather than the engines' execCommand, which made several anchors across a
    // selection of several elements; and removing a link takes every link the selection touches, whole.
    [TestMethod]
    [DataRow("Link", "<p>alpha beta</p>", "alpha", "beta", "<p><a href=\"https://bitplatform.dev\">alpha beta</a></p>")]
    [DataRow("Link", "<p><b>alpha</b> beta</p>", "alpha", "beta", "<p><a href=\"https://bitplatform.dev\"><b>alpha</b> beta</a></p>")]
    [DataRow("Link", "<p>alpha</p><p>beta</p>", "alpha", "beta", "<p><a href=\"https://bitplatform.dev\">alpha</a></p><p><a href=\"https://bitplatform.dev\">beta</a></p>")]
    [DataRow("Link", "<p>one <a href=\"https://example.com\">two</a> three</p>", "one", "three", "<p><a href=\"https://bitplatform.dev\">one two three</a></p>")]
    [DataRow("Unlink", "<p><a href=\"https://example.com\">alpha beta</a></p>", "beta", "beta", "<p>alpha beta</p>")]
    [DataRow("Unlink", "<p><a href=\"https://example.com\">alpha</a> and <a href=\"https://example.com\">beta</a></p>", "alpha", "beta", "<p>alpha and beta</p>")]
    public async Task Links_EachCommand_WritesTheSameMarkupInEveryEngine(string command, string start, string from, string to, string expected)
    {
        await OpenAsync(Route);

        await SetHtmlAsync("rte-ext", start);
        await ExpectMarkupAsync("rte-ext", start);
        Assert.IsTrue(await SelectAcrossAsync("rte-ext", from, to));
        if (command == "Link")
        {
            await Page.Keyboard.PressAsync("Control+k");
            var url = Page.Locator("#rte-ext .bit-rte-bar[role='group'][aria-label='Insert or edit link'] input[type='url']");
            await Expect(url).ToBeFocusedAsync();
            await url.FillAsync("https://bitplatform.dev");
            await url.PressAsync("Enter");
        }
        else
        {
            await Page.Keyboard.PressAsync("Control+Shift+KeyK");
        }

        await ExpectMarkupAsync("rte-ext", expected);
        await Expect(Page.Locator("#ext-value")).ToHaveTextAsync(expected);

        // A link is one step.
        await Btn("rte-ext", "Undo").ClickAsync();
        await ExpectMarkupAsync("rte-ext", start);
    }

    // Inserting is the editor's own DOM edit rather than the engines' insertHTML (which Blink restyled after the page's
    // stylesheets and put a list inside the paragraph it went into), so each insert leaves exactly this markup in
    // Chromium, Firefox and WebKit alike. The | in the expected markup is where the caret is left: a ! typed next lands
    // there. (Behind a mark, the engines differ on whether typing goes on inside it, so that row has no |.)
    [TestMethod]
    [DataRow("<p>alpha beta</p>", "beta", "beta", "<b>x</b>", "<p>alpha <b>x</b></p>")]
    [DataRow("<p>alpha beta</p>", "beta", "beta", "<p>one</p><p>two</p>", "<p>alpha </p><p>one</p><p>two|</p>")]
    [DataRow("<p>alpha beta gamma</p>", "beta", "beta", "<ul><li>x</li></ul>", "<p>alpha </p><ul><li>x|</li></ul><p> gamma</p>")]
    [DataRow("<p>alpha beta</p>", "beta", "beta", "lead<p>mid</p>trail", "<p>alpha lead</p><p>mid</p><p>trail|</p>")]
    [DataRow("<p>alpha</p><p>beta</p>", "pha", "be", "X", "<p>alX|ta</p>")]
    [DataRow("<h2>alpha beta</h2>", "alpha", "alpha", "<p>x</p>", "<p>x|</p><h2> beta</h2>")]
    public async Task Insert_Markup_WritesTheSameMarkupInEveryEngine(string start, string from, string to, string html, string expected)
    {
        await OpenAsync(Route);

        await SetHtmlAsync("rte-ext", start);
        await ExpectMarkupAsync("rte-ext", start);
        Assert.IsTrue(await SelectAcrossAsync("rte-ext", from, to));
        await InsertHtmlAsync("rte-ext", html);

        await ExpectMarkupAsync("rte-ext", expected.Replace("|", ""));
        await Expect(Page.Locator("#ext-value")).ToHaveTextAsync(expected.Replace("|", ""));
        if (!expected.Contains('|')) return;
        await Page.Keyboard.TypeAsync("!");
        await ExpectMarkupAsync("rte-ext", expected.Replace("|", "!"));
    }

    [TestMethod]
    public async Task Insert_ARuleAtTheEndOfALine_LeavesAParagraphToTypeIn()
    {
        await OpenAsync(Route);

        await SetHtmlAsync("rte-ext", "<p>alpha</p>");
        await SelectTextAsync("rte-ext", "alpha");
        await Page.Keyboard.PressAsync("End");
        await Btn("rte-ext", "Horizontal rule").ClickAsync();
        await ExpectMarkupAsync("rte-ext", "<p>alpha</p><hr><p><br></p>");

        await Btn("rte-ext", "Undo").ClickAsync();
        await ExpectMarkupAsync("rte-ext", "<p>alpha</p>");
    }

    // A paste goes through the same insertion: pasted paragraphs split the one they go into.
    [TestMethod]
    public async Task Paste_Paragraphs_SplitTheParagraphTheyGoInto()
    {
        await OpenAsync(Route);

        await SetHtmlAsync("rte-ext", "<p>alpha beta gamma</p>");
        Assert.IsTrue(await SelectAcrossAsync("rte-ext", "beta", "beta"));
        await Surface("rte-ext").EvaluateAsync(@"e => {
            const data = new DataTransfer();
            data.setData('text/html', '<p>one</p><p>two</p>');
            data.setData('text/plain', 'one\ntwo');
            // Firefox ignores the clipboardData a script hands a ClipboardEvent, so the data goes on as a property.
            const paste = new Event('paste', { bubbles: true, cancelable: true });
            Object.defineProperty(paste, 'clipboardData', { value: data });
            e.dispatchEvent(paste);
        }");

        await ExpectMarkupAsync("rte-ext", "<p>alpha </p><p>one</p><p>two</p><p> gamma</p>");
        await Expect(Page.Locator("#ext-value")).ToHaveTextAsync("<p>alpha </p><p>one</p><p>two</p><p> gamma</p>");
    }

    // Every command is the editor's own, so a name it does not know reaches the browser no more: it is refused, and
    // the app hears of it through OnError.
    [TestMethod]
    public async Task Commands_AnUnknownName_IsRefusedThroughOnError()
    {
        await OpenAsync(Route);

        await Surface("rte-api").ClickAsync();
        await Page.Locator("#btn-api-unknown").ClickAsync();
        await Expect(Page.Locator("#api-error")).ToHaveTextAsync("command-failed");
        await ExpectMarkupAsync("rte-api", "<p>hello world</p>");
    }

    // Inserts markup at the selection through the bridge InsertHtmlAsync calls, with the selection as the editor's own.
    private Task InsertHtmlAsync(string id, string html) => Surface(id).EvaluateAsync(@"(e, html) => {
        e._range = getSelection().getRangeAt(0).cloneRange();
        BitBlazorUI.RichTextEditor.insertHtml(e, html);
    }", html);

    [TestMethod]
    public async Task Direction_SetsTheDirectionOfTheBlock()
    {
        await OpenAsync(Route);

        await SelectTextAsync("rte-ext", "beta");
        await Btn("rte-ext", "Right to left").ClickAsync();
        await Expect(Surface("rte-ext").Locator("[dir='rtl']")).ToContainTextAsync("alpha beta gamma");
        await Expect(Btn("rte-ext", "Right to left")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Page.Locator("#ext-value")).ToContainTextAsync("dir=\"rtl\"");

        await Btn("rte-ext", "Left to right").ClickAsync();
        await Expect(Btn("rte-ext", "Left to right")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Surface("rte-ext").Locator("[dir='rtl']")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task RuleClearFormattingAndHistory()
    {
        await OpenAsync(Route);

        await CaretAtEndAsync("rte-ext");
        await Btn("rte-ext", "Horizontal rule").ClickAsync();
        await Expect(Surface("rte-ext").Locator("hr")).ToHaveCountAsync(1);
        await Expect(Page.Locator("#ext-value")).ToContainTextAsync("<hr>");

        await Btn("rte-ext", "Undo").ClickAsync();
        await Expect(Surface("rte-ext").Locator("hr")).ToHaveCountAsync(0);
        await Btn("rte-ext", "Redo").ClickAsync();
        await Expect(Surface("rte-ext").Locator("hr")).ToHaveCountAsync(1);

        await SelectTextAsync("rte-ext", "beta");
        await Btn("rte-ext", "Bold").ClickAsync();
        await Btn("rte-ext", "Italic").ClickAsync();
        await Expect(Surface("rte-ext").Locator("strong, b")).ToHaveCountAsync(1);
        await SelectTextAsync("rte-ext", "beta");
        await Btn("rte-ext", "Clear formatting").ClickAsync();
        await Expect(Surface("rte-ext").Locator("strong, b, em, i")).ToHaveCountAsync(0);
        await Expect(Surface("rte-ext")).ToContainTextAsync("alpha beta gamma");
    }

    [TestMethod]
    [DataRow("Control+b", "b")]
    [DataRow("Control+i", "i")]
    [DataRow("Control+u", "u")]
    [DataRow("Control+Shift+KeyX", "strike")]
    [DataRow("Control+e", "code")]
    public async Task Shortcuts_InlineMarks(string keys, string tag)
    {
        await OpenAsync(Route);

        await SelectTextAsync("rte-ext", "beta");
        await Page.Keyboard.PressAsync(keys);
        await Expect(Surface("rte-ext").Locator(tag)).ToHaveTextAsync("beta");
        await Expect(Page.Locator("#ext-value")).ToContainTextAsync($"<{tag}>beta</{tag}>");
    }

    [TestMethod]
    public async Task Shortcuts_ListsRemoveFormatUndoAndRedo()
    {
        await OpenAsync(Route);

        await SelectTextAsync("rte-ext", "beta");
        await Page.Keyboard.PressAsync("Control+Shift+Digit8");
        await Expect(Surface("rte-ext").Locator("ul > li")).ToHaveCountAsync(1);
        await Page.Keyboard.PressAsync("Control+Shift+Digit7");
        await Expect(Surface("rte-ext").Locator("ol > li")).ToHaveCountAsync(1);
        await Page.Keyboard.PressAsync("Control+Shift+Digit9");
        await Expect(Surface("rte-ext").Locator("ul.bit-rte-tasks > li")).ToHaveCountAsync(1);

        await Page.Keyboard.PressAsync("Control+z");
        await Expect(Surface("rte-ext").Locator("ul.bit-rte-tasks")).ToHaveCountAsync(0);
        await Page.Keyboard.PressAsync("Control+y");
        await Expect(Surface("rte-ext").Locator("ul.bit-rte-tasks")).ToHaveCountAsync(1);

        await SelectTextAsync("rte-ext", "beta");
        await Page.Keyboard.PressAsync("Control+b");
        await Expect(Surface("rte-ext").Locator("b")).ToHaveCountAsync(1);
        // The bold comes back from the circuit as a render, which drops a selection made before it: once the toolbar
        // shows it, that render is in.
        await Expect(Btn("rte-ext", "Bold")).ToHaveAttributeAsync("aria-pressed", "true");
        await SelectTextAsync("rte-ext", "beta");
        await Page.Keyboard.PressAsync("Control+Backslash");
        await Expect(Surface("rte-ext").Locator("b")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task Fonts_FamilyAndSize_StyleTheSelection()
    {
        await OpenAsync(Route);

        await SelectTextAsync("rte-ext", "beta");
        await Page.Locator("#rte-ext select[aria-label='Font family']").SelectOptionAsync("Georgia");
        await Expect(Page.Locator("#ext-value")).ToContainTextAsync("Georgia");
        var family = await Surface("rte-ext").EvaluateAsync<string>(@"e => { const w = document.createTreeWalker(e, NodeFilter.SHOW_TEXT); let n; while ((n = w.nextNode())) if (n.nodeValue.includes('beta')) return getComputedStyle(n.parentElement).fontFamily; return ''; }");
        StringAssert.Contains(family, "Georgia");

        await SelectTextAsync("rte-ext", "beta");
        await Page.Locator("#rte-ext select[aria-label='Font size']").SelectOptionAsync("24px");
        await Expect(Page.Locator("#ext-value")).ToContainTextAsync("24px");
        var size = await Surface("rte-ext").EvaluateAsync<string>(@"e => { const w = document.createTreeWalker(e, NodeFilter.SHOW_TEXT); let n; while ((n = w.nextNode())) if (n.nodeValue.includes('beta')) return getComputedStyle(n.parentElement).fontSize; return ''; }");
        Assert.AreEqual("24px", size);
    }

    [TestMethod]
    public async Task Colors_NativePickers_PaintTheTextAndTheHighlight_AndRemoveThem()
    {
        await OpenAsync(Route);

        await SelectTextAsync("rte-ext", "beta");
        await PickAsync("Text color", "#ff0000");
        await Expect(Page.Locator("#ext-value")).ToContainTextAsync(new Regex("color: (rgb\\(255, 0, 0\\)|#ff0000)"));

        await SelectTextAsync("rte-ext", "gamma");
        await PickAsync("Highlight color", "#00ff00");
        await Expect(Page.Locator("#ext-value")).ToContainTextAsync(new Regex("background-color: (rgb\\(0, 255, 0\\)|#00ff00)"));

        await SelectTextAsync("rte-ext", "beta");
        await Btn("rte-ext", "Remove text color").ClickAsync();
        await Expect(Page.Locator("#ext-value")).Not.ToContainTextAsync(new Regex("[^-]color: (rgb\\(255, 0, 0\\)|#ff0000)"));
        await SelectTextAsync("rte-ext", "gamma");
        await Btn("rte-ext", "Remove highlight").ClickAsync();
        await Expect(Page.Locator("#ext-value")).Not.ToContainTextAsync("background-color");

        async Task PickAsync(string label, string color)
        {
            var input = Page.Locator($"#rte-ext input[aria-label='{label}']");
            if (await input.EvaluateAsync<bool>("i => i.type === 'color'"))
            {
                await input.FillAsync(color);
                return;
            }

            // WebKit on Windows has no color input, only a text box in its place, which raises its change as it is left - by
            // when the editor, told of the lost focus, may have written the color of its selection back into it.
            await input.EvaluateAsync("(i, color) => { i.value = color; i.dispatchEvent(new Event('change', { bubbles: true })); }", color);
        }
    }

    [TestMethod]
    public async Task Colors_APalette_OpensAPanelOfSwatches()
    {
        await OpenAsync(Route);

        await SelectTextAsync("rte-colors", "paint");
        var textColor = Btn("rte-colors", "Text color");
        await textColor.ClickAsync();
        await Expect(textColor).ToHaveAttributeAsync("aria-expanded", "true");
        var panel = Page.Locator("#" + await textColor.GetAttributeAsync("aria-controls"));
        await Expect(panel).ToBeVisibleAsync();
        await Expect(panel.Locator(".bit-rte-swatches button")).ToHaveCountAsync(3);
        await Expect(panel.Locator(".bit-rte-swatches button").First).ToBeFocusedAsync();

        // The arrow keys walk the swatches; Enter picks one.
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(panel.Locator(".bit-rte-swatches button").Nth(1)).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Page.Locator("#color-value")).ToContainTextAsync(new Regex("color: (rgb\\(0, 170, 0\\)|#00aa00)"));
        await Expect(panel).ToHaveCountAsync(0);

        // The highlight panel picks with the pointer; the fonts come from the parameters.
        await SelectTextAsync("rte-colors", "me");
        await Btn("rte-colors", "Highlight color").ClickAsync();
        await Page.Locator("#rte-colors .bit-rte-swatches button").Nth(2).ClickAsync();
        await Expect(Page.Locator("#color-value")).ToContainTextAsync(new Regex("background-color: (rgb\\(0, 0, 255\\)|#0000ff)"));

        var families = await Page.Locator("#rte-colors select[aria-label='Font family'] option").AllTextContentsAsync();
        CollectionAssert.AreEqual(new[] { "Font", "Georgia", "Courier New" }, families.ToArray());
        var sizes = await Page.Locator("#rte-colors select[aria-label='Font size'] option").AllTextContentsAsync();
        CollectionAssert.AreEqual(new[] { "Size", "12px", "20px" }, sizes.ToArray());
    }

    [TestMethod]
    public async Task Links_ThePanelAddsEditsOpensAndRemovesALink()
    {
        await OpenAsync(Route);

        await SelectTextAsync("rte-links", "site");
        await Page.Keyboard.PressAsync("Control+k");
        var panel = Page.Locator("#rte-links .bit-rte-bar[role='group']");
        await Expect(panel).ToBeVisibleAsync();
        await Expect(panel).ToHaveAttributeAsync("aria-label", "Insert or edit link");
        var url = panel.Locator("input[type='url']");
        await Expect(url).ToBeFocusedAsync();
        await Expect(Btn("rte-links", "Insert or edit link")).ToHaveAttributeAsync("aria-expanded", "true");

        await url.FillAsync("https://bitplatform.dev");
        await panel.Locator("input[type='checkbox']").CheckAsync();
        await url.PressAsync("Enter");

        var link = Surface("rte-links").Locator("a");
        await Expect(link).ToHaveTextAsync("site");
        await Expect(link).ToHaveAttributeAsync("href", "https://bitplatform.dev");
        await Expect(link).ToHaveAttributeAsync("target", "_blank");
        await Expect(link).ToHaveAttributeAsync("rel", new Regex("noopener"));
        await Expect(Page.Locator("#link-value")).ToContainTextAsync("href=\"https://bitplatform.dev\"");
        await Expect(panel).ToHaveCountAsync(0);

        // With the caret in the link, the panel edits it, offers to open it and to remove it.
        await SelectElementAsync("rte-links", "a");
        await Expect(Btn("rte-links", "Insert or edit link")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Btn("rte-links", "Remove link")).ToBeEnabledAsync();
        await Btn("rte-links", "Insert or edit link").ClickAsync();
        await Expect(panel.Locator("a", new() { HasTextString = "Open" })).ToHaveAttributeAsync("href", "https://bitplatform.dev");
        await panel.Locator("button", new() { HasTextString = "Remove" }).ClickAsync();
        await Expect(Surface("rte-links").Locator("a")).ToHaveCountAsync(0);
        await Expect(Surface("rte-links")).ToContainTextAsync("visit the site now");
    }

    [TestMethod]
    public async Task Links_AnUnsafeUrlIsRefused_AndTheUnlinkShortcutRemovesALink()
    {
        await OpenAsync(Route);

        await SelectTextAsync("rte-links", "site");
        await Btn("rte-links", "Insert or edit link").ClickAsync();
        var panel = Page.Locator("#rte-links .bit-rte-bar[role='group']");
        await panel.Locator("input[type='url']").FillAsync("javascript:alert(1)");
        await panel.Locator("button", new() { HasTextString = "Apply" }).ClickAsync();
        await Expect(Surface("rte-links").Locator("a")).ToHaveCountAsync(0);
        await Expect(Page.Locator("#link-errors")).Not.ToHaveTextAsync("0");
        await Expect(Page.Locator("#link-error")).Not.ToBeEmptyAsync();
        await Expect(Page.Locator("#rte-links .bit-rte-err")).ToHaveAttributeAsync("role", "alert");

        await panel.Locator("input[type='url']").FillAsync("https://example.com");
        await panel.Locator("input[aria-label='Link text']").FillAsync("ignored");
        await panel.Locator("button", new() { HasTextString = "Apply" }).ClickAsync();
        await Expect(Surface("rte-links").Locator("a")).ToHaveAttributeAsync("href", "https://example.com");

        await SelectElementAsync("rte-links", "a");
        await Page.Keyboard.PressAsync("Control+Shift+KeyK");
        await Expect(Surface("rte-links").Locator("a")).ToHaveCountAsync(0);

        // Cancel closes the panel and puts the focus back in the text.
        await SelectTextAsync("rte-links", "visit");
        await Page.Keyboard.PressAsync("Control+k");
        await panel.Locator("button", new() { HasTextString = "Cancel" }).ClickAsync();
        await Expect(panel).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task Links_ATypedUrlBecomesALink_UnlessAutoLinkIsOff()
    {
        await OpenAsync(Route);

        await CaretAtEndAsync("rte-links");
        await Page.Keyboard.TypeAsync(" https://example.org ");
        await Expect(Surface("rte-links").Locator("a[href='https://example.org']")).ToHaveCountAsync(1);

        await Surface("rte-autolink-off").ClickAsync();
        await Page.Keyboard.TypeAsync("see https://example.org ");
        await Expect(Page.Locator("#autolink-value")).ToContainTextAsync("https://example.org");
        await Expect(Surface("rte-autolink-off").Locator("a")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task Images_ThePanelInsertsAnImage_AndTheAlignButtonsFloatIt()
    {
        await OpenAsync(Route);

        await CaretAtEndAsync("rte-images");
        var imageButton = Btn("rte-images", "Insert image");
        await Expect(Btn("rte-images", "Float image left")).ToBeDisabledAsync();
        await imageButton.ClickAsync();
        var panel = Page.Locator("#rte-images .bit-rte-bar[role='group']");
        await Expect(panel).ToHaveAttributeAsync("aria-label", "Insert image");
        await Expect(panel.Locator("input[type='url']")).ToBeFocusedAsync();
        await panel.Locator("input[type='url']").FillAsync("not a url");
        await panel.Locator("button", new() { HasTextString = "Insert" }).ClickAsync();
        await Expect(Page.Locator("#rte-images .bit-rte-err")).ToHaveTextAsync("That image URL is not valid.");
        await Expect(Page.Locator("#image-error")).ToHaveTextAsync("invalid-url");

        await panel.Locator("input[type='url']").FillAsync($"{BaseUrl}/samples/mdv-sample.png");
        await panel.Locator("input[aria-label='Alternative text']").FillAsync("logo");
        await panel.Locator("input[type='number']").FillAsync("30");
        await panel.Locator("button", new() { HasTextString = "Insert" }).ClickAsync();

        var image = Surface("rte-images").Locator("img");
        await Expect(image).ToHaveAttributeAsync("src", $"{BaseUrl}/samples/mdv-sample.png");
        await Expect(Page.Locator("#rte-images .bit-rte-err")).ToHaveCountAsync(0);
        await Expect(image).ToHaveAttributeAsync("alt", "logo");
        await Expect(image).ToHaveJSPropertyAsync("width", 30);
        await Expect(Page.Locator("#image-value")).ToContainTextAsync("alt=\"logo\"");

        // A selected image enables the float buttons and turns the panel into an editor of it.
        await image.ClickAsync();
        await Expect(Btn("rte-images", "Edit image")).ToHaveCountAsync(1);
        await Expect(Btn("rte-images", "Float image left")).ToBeEnabledAsync();
        await Btn("rte-images", "Float image left").ClickAsync();
        await Expect(image).ToHaveCSSAsync("float", "left");
        await Expect(Btn("rte-images", "Float image left")).ToHaveAttributeAsync("aria-pressed", "true");
        await Btn("rte-images", "Float image right").ClickAsync();
        await Expect(image).ToHaveCSSAsync("float", "right");
        await Btn("rte-images", "Center image").ClickAsync();
        await Expect(image).ToHaveCSSAsync("float", "none");
        await Expect(Btn("rte-images", "Center image")).ToHaveAttributeAsync("aria-pressed", "true");
    }

    [TestMethod]
    public async Task Images_ADroppedImage_IsUploaded_AndOneTooLargeIsRefused()
    {
        await OpenAsync(Route);

        async Task DropAsync(string id, string name, int size)
        {
            await Page.Locator($"#{id}").EvaluateAsync(@"(root, d) => {
                const bytes = new Uint8Array(d.size);
                bytes.set(d.png.slice(0, Math.min(d.png.length, d.size)));
                const dt = new DataTransfer();
                dt.items.add(new File([bytes], d.name, { type: 'image/png' }));
                const ed = root.querySelector('.bit-rte-edt');
                const r = ed.getBoundingClientRect();
                const opts = { dataTransfer: dt, bubbles: true, cancelable: true, clientX: r.left + 10, clientY: r.top + 10 };
                ed.dispatchEvent(new DragEvent('dragover', opts));
                ed.dispatchEvent(new DragEvent('drop', opts));
            }", new { name, size, png = TinyPng.Select(b => (int)b).ToArray() });
        }

        await CaretAtEndAsync("rte-images");
        await DropAsync("rte-images", "dropped.png", TinyPng.Length);
        await Expect(Surface("rte-images").Locator("img[src='/samples/mdv-sample.png']")).ToHaveCountAsync(1);
        await Expect(Page.Locator("#last-upload")).ToHaveTextAsync($"dropped.png|image/png|{TinyPng.Length}");

        await DropAsync("rte-images", "huge.png", 5000);
        await Expect(Page.Locator("#image-error")).Not.ToBeEmptyAsync();
        await Expect(Page.Locator("#uploads")).ToHaveTextAsync("1");
        await Expect(Page.Locator("#rte-images .bit-rte-err")).ToHaveAttributeAsync("role", "alert");

        // With no upload handler, an image is embedded as a data URL.
        await CaretAtEndAsync("rte-images-inline");
        await DropAsync("rte-images-inline", "inline.png", TinyPng.Length);
        await Expect(Surface("rte-images-inline").Locator("img[src^='data:image/png;base64,']")).ToHaveCountAsync(1);
    }

    [TestMethod]
    public async Task Tables_ThePanelInsertsATable_AndTheOpsEditIt()
    {
        await OpenAsync(Route);

        await CaretAtEndAsync("rte-tables");
        await Expect(Btn("rte-tables", "Insert row below")).ToBeDisabledAsync();
        await Btn("rte-tables", "Insert table").ClickAsync();
        var panel = Page.Locator("#rte-tables .bit-rte-bar[role='group']");
        await Expect(panel).ToHaveAttributeAsync("aria-label", "Insert table");
        await panel.Locator("input[type='number']").Nth(0).FillAsync("2");
        await panel.Locator("input[type='number']").Nth(1).FillAsync("3");
        await panel.Locator("input[type='checkbox']").CheckAsync();
        await panel.Locator("button", new() { HasTextString = "Insert" }).ClickAsync();

        var table = Surface("rte-tables").Locator("table");
        await Expect(table).ToHaveCountAsync(1);
        await Expect(table.Locator("th")).ToHaveCountAsync(3);
        await Expect(table.Locator("tr")).ToHaveCountAsync(2);
        await Expect(Page.Locator("#table-value")).ToContainTextAsync("<table");

        // The caret is in the table: the ops are enabled.
        async Task OpAsync(string label)
        {
            await table.Locator("td").Last.ClickAsync();
            await Expect(Btn("rte-tables", label)).ToBeEnabledAsync();
            await Btn("rte-tables", label).ClickAsync();
        }

        await OpAsync("Insert row below");
        await Expect(table.Locator("tr")).ToHaveCountAsync(3);
        await OpAsync("Insert row above");
        await Expect(table.Locator("tr")).ToHaveCountAsync(4);
        await OpAsync("Delete row");
        await Expect(table.Locator("tr")).ToHaveCountAsync(3);
        await OpAsync("Insert column after");
        await Expect(table.Locator("tr").First.Locator("th, td")).ToHaveCountAsync(4);
        await OpAsync("Insert column before");
        await Expect(table.Locator("tr").First.Locator("th, td")).ToHaveCountAsync(5);
        await OpAsync("Delete column");
        await Expect(table.Locator("tr").First.Locator("th, td")).ToHaveCountAsync(4);

        await OpAsync("Toggle header row");
        await Expect(table.Locator("th")).ToHaveCountAsync(0);
        await OpAsync("Toggle header row");
        await Expect(table.Locator("th")).ToHaveCountAsync(4);

        await OpAsync("Delete table");
        await Expect(Surface("rte-tables").Locator("table")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task Media_EmbedsAnAllowedVideo_AndRefusesAnyOtherUrl()
    {
        await Page.RouteAsync("https://www.youtube-nocookie.com/**", route => route.FulfillAsync(new() { Status = 200, ContentType = "text/html", Body = "<html></html>" }));
        await OpenAsync(Route);

        await CaretAtEndAsync("rte-media");
        await Btn("rte-media", "Embed media").ClickAsync();
        var panel = Page.Locator("#rte-media .bit-rte-bar[role='group']");
        await Expect(panel).ToHaveAttributeAsync("aria-label", "Embed media");
        await panel.Locator("input[type='url']").FillAsync("https://evil.example.com/video");
        await panel.Locator("button", new() { HasTextString = "Embed" }).ClickAsync();
        await Expect(Page.Locator("#media-error")).Not.ToBeEmptyAsync();
        await Expect(Surface("rte-media").Locator("iframe")).ToHaveCountAsync(0);

        await panel.Locator("input[type='url']").FillAsync("https://www.youtube.com/watch?v=dQw4w9WgXcQ");
        await panel.Locator("button", new() { HasTextString = "Embed" }).ClickAsync();
        await Expect(Surface("rte-media").Locator("iframe")).ToHaveAttributeAsync("src", "https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ");
        await Expect(Page.Locator("#media-value")).ToContainTextAsync("youtube-nocookie.com/embed/dQw4w9WgXcQ");

        await CaretAtEndAsync("rte-media");
        await Btn("rte-media", "Horizontal rule").ClickAsync();
        await Expect(Surface("rte-media").Locator("hr")).ToHaveCountAsync(1);
    }

    [TestMethod]
    public async Task Find_CountsWalksAndReplacesMatches_WithoutLeakingMarksIntoTheValue()
    {
        await OpenAsync(Route);

        await Btn("rte-find", "Find and replace").ClickAsync();
        var panel = Page.Locator("#rte-find .bit-rte-bar[role='search']");
        await Expect(panel).ToBeVisibleAsync();
        var find = panel.Locator("input[aria-label='Find']");
        await Expect(find).ToBeFocusedAsync();
        var count = panel.Locator(".bit-rte-find-count");

        await find.FillAsync("cat");
        await Expect(count).ToHaveTextAsync("1 of 3");
        await Expect(Surface("rte-find").Locator("mark.bit-rte-find")).ToHaveCountAsync(3);
        var markBackground = await Surface("rte-find").Locator("mark.bit-rte-find").First.EvaluateAsync<string>("m => getComputedStyle(m).backgroundColor");
        Assert.AreNotEqual("rgba(0, 0, 0, 0)", markBackground);

        await panel.Locator("input[aria-label='Whole word']").CheckAsync();
        await Expect(count).ToHaveTextAsync(new Regex("^(1 of 2|2 matches)$"));
        await panel.Locator("input[aria-label='Match case']").CheckAsync();
        await Expect(count).ToHaveTextAsync("1 match");
        await panel.Locator("input[aria-label='Match case']").UncheckAsync();
        await Expect(count).ToHaveTextAsync(new Regex("^(1 of 2|2 matches)$"));

        // The step is waited for to land before the count is taken as where it went: "of 2" is already what the count
        // reads before it, and taking that as the current match would measure every step after against the wrong one.
        var start = await count.TextContentAsync();
        await panel.Locator("button[aria-label='Next match']").ClickAsync();
        await Expect(count).Not.ToHaveTextAsync(start!);
        await Expect(count).ToHaveTextAsync(new Regex("of 2$"));
        var current = await count.TextContentAsync();
        await panel.Locator("button[aria-label='Next match']").ClickAsync();
        await Expect(count).Not.ToHaveTextAsync(current!);
        await panel.Locator("button[aria-label='Previous match']").ClickAsync();
        await Expect(count).ToHaveTextAsync(current!);
        await Expect(Surface("rte-find").Locator("mark.bit-rte-find-cur")).ToHaveCountAsync(1);
        await panel.Locator("button[aria-label='Previous match']").ClickAsync();
        await panel.Locator("button[aria-label='Next match']").ClickAsync();
        await Expect(count).ToHaveTextAsync(current!);

        await panel.Locator("input[aria-label='Replace with']").FillAsync("dog");
        await panel.Locator("button", new() { HasTextString = "Replace" }).First.ClickAsync();
        await Expect(Surface("rte-find")).ToContainTextAsync("dog");
        await PressWithFocusAsync(panel.Locator("button[aria-label='Replace all']"));
        await Expect(count).ToHaveTextAsync(new Regex("replaced$"));
        await Expect(Page.Locator("#find-value")).ToHaveTextAsync("<p>The dog sat. The dog ran. A category.</p>");
        await Expect(Page.Locator("#find-value")).Not.ToContainTextAsync("bit-rte-find");

        await Page.Keyboard.PressAsync("Escape");
        await Expect(panel).ToHaveCountAsync(0);
        await Expect(Surface("rte-find").Locator("mark")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task Sanitization_APolicyKeepsOnlyItsTags_AndThePastesFollowIt()
    {
        await OpenAsync(Route);

        // The data is handed to the event as its own clipboardData rather than through the constructor, which
        // WebKit refuses and Firefox gives an empty one of its own instead.
        async Task PasteAsync(string id, string text, string html)
        {
            await Page.Locator($"#{id}").EvaluateAsync(@"(root, d) => {
                const ed = root.querySelector('.bit-rte-edt');
                ed.focus();
                const dt = new DataTransfer();
                dt.setData('text/plain', d.text);
                dt.setData('text/html', d.html);
                const e = new ClipboardEvent('paste', { bubbles: true, cancelable: true });
                Object.defineProperty(e, 'clipboardData', { value: dt });
                ed.dispatchEvent(e);
            }", new { text, html });
        }

        const string rich = "<h1>Title</h1><p><strong>bold</strong> <span style=\"color:red\">red</span> <a href=\"http://insecure.example.com\">http</a></p><script>window.__rteInjected = 1</script>";

        await CaretAtEndAsync("rte-policy");
        await PasteAsync("rte-policy", "Title bold red http", rich);
        await Expect(Surface("rte-policy").Locator("strong")).ToHaveTextAsync("bold");
        await Expect(Page.Locator("#policy-value")).ToContainTextAsync("<strong>bold</strong>");
        Assert.IsFalse((await HtmlAsync("rte-policy")).Contains("<script", StringComparison.OrdinalIgnoreCase));
        var policyHtml = (await Page.Locator("#policy-value").TextContentAsync())!;
        Assert.IsFalse(policyHtml.Contains("<h1", StringComparison.OrdinalIgnoreCase), policyHtml);
        Assert.IsFalse(policyHtml.Contains("http://insecure", StringComparison.OrdinalIgnoreCase), policyHtml);
        Assert.IsFalse(policyHtml.Contains("<script", StringComparison.OrdinalIgnoreCase), policyHtml);
        Assert.IsFalse(policyHtml.Contains("style=", StringComparison.OrdinalIgnoreCase), policyHtml);

        await Surface("rte-plain").ClickAsync();
        await PasteAsync("rte-plain", "Plain only", "<h1>Plain</h1><p><strong>only</strong></p>");
        await Expect(Surface("rte-plain")).ToContainTextAsync("Plain only");
        await Expect(Surface("rte-plain").Locator("h1, strong")).ToHaveCountAsync(0);
        await Expect(Page.Locator("#plain-value")).ToContainTextAsync("Plain only");
        await Expect(Page.Locator("#plain-value")).Not.ToContainTextAsync("<strong>");

        await Surface("rte-rich-paste").ClickAsync();
        await PasteAsync("rte-rich-paste", "Title bold red http", rich);
        await Expect(Surface("rte-rich-paste").Locator("strong")).ToHaveTextAsync("bold");
        await Expect(Surface("rte-rich-paste").Locator("script")).ToHaveCountAsync(0);
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => window.__rteInjected === undefined"));
    }

    [TestMethod]
    public async Task Source_TheSourceViewShowsAndEditsTheHtml()
    {
        await OpenAsync(Route);

        var toggle = Btn("rte-policy", "HTML source view");
        await toggle.ClickAsync();
        await Expect(toggle).ToHaveAttributeAsync("aria-pressed", "true");
        var source = Page.Locator("#rte-policy textarea.bit-rte-src");
        await Expect(source).ToBeVisibleAsync();
        await Expect(source).ToHaveAttributeAsync("aria-label", "HTML source");
        await Expect(source).ToHaveValueAsync(new Regex("<p>policy</p>"));
        await Expect(Surface("rte-policy")).ToBeHiddenAsync();
        // Editing commands are off while the source is shown.
        await Expect(Btn("rte-policy", "Bold")).ToBeDisabledAsync();

        await source.FillAsync("<p><strong>edited</strong> <u>gone</u></p><script>x()</script>");
        await toggle.ClickAsync();
        await Expect(source).ToHaveCountAsync(0);
        await Expect(Surface("rte-policy").Locator("strong")).ToHaveTextAsync("edited");
        await Expect(Surface("rte-policy").Locator("u, script")).ToHaveCountAsync(0);
        await Expect(Page.Locator("#policy-value")).ToContainTextAsync("<strong>edited</strong>");
    }

    [TestMethod]
    public async Task Source_TypingFastOverASlowConnection_KeepsEveryKey()
    {
        await SlowDownTheConnectionAsync();
        await OpenAsync(Route);

        var toggle = Btn("rte-policy", "HTML source view");
        await toggle.ClickAsync();
        var source = Page.Locator("#rte-policy textarea.bit-rte-src");
        await Expect(source).ToBeVisibleAsync();
        await source.FillAsync("");

        await TypeFastAsync(source, "<p>abcdefghij</p>");

        await Expect(source).ToHaveValueAsync("<p>abcdefghij</p>");
        await toggle.ClickAsync();
        await Expect(Surface("rte-policy")).ToHaveTextAsync("abcdefghij");
    }

    [TestMethod]
    public async Task Typing_MarkdownInputRules_TurnMarkersIntoBlocksAndMarks()
    {
        await OpenAsync(Route);

        var surface = Surface("rte-typing");
        await surface.ClickAsync();

        await Page.Keyboard.TypeAsync("# Heading");
        await Expect(surface.Locator("h1")).ToHaveTextAsync("Heading");
        await Page.Keyboard.PressAsync("Enter");

        await Page.Keyboard.TypeAsync("- item");
        await Expect(surface.Locator("ul > li")).ToHaveTextAsync("item");
        await Page.Keyboard.PressAsync("Enter");
        await Page.Keyboard.PressAsync("Enter");

        await Page.Keyboard.TypeAsync("1. first");
        await Expect(surface.Locator("ol > li")).ToHaveTextAsync("first");
        await Page.Keyboard.PressAsync("Enter");
        await Page.Keyboard.PressAsync("Enter");

        await Page.Keyboard.TypeAsync("> quoted");
        await Expect(surface.Locator("blockquote")).ToContainTextAsync("quoted");
        await Page.Keyboard.PressAsync("Enter");
        await Page.Keyboard.PressAsync("Enter");

        await Page.Keyboard.TypeAsync("[] todo");
        await Expect(surface.Locator("ul.bit-rte-tasks > li")).ToHaveTextAsync("todo");
        await Page.Keyboard.PressAsync("Enter");
        await Page.Keyboard.PressAsync("Enter");

        await Page.Keyboard.TypeAsync("some **strong** and `code` ");
        await Expect(surface.Locator("strong")).ToHaveTextAsync("strong");
        await Expect(surface.Locator("code")).ToHaveTextAsync("code");
        await Expect(Page.Locator("#typing-value")).ToContainTextAsync("<strong>strong</strong>");
    }

    [TestMethod]
    public async Task Typing_SmartTypography_ReplacesShorthandsAsTyped()
    {
        await OpenAsync(Route);

        await Surface("rte-typing").ClickAsync();
        await Page.Keyboard.TypeAsync("\"Quote\" a -- b (c) wait... x -> y ");
        await Expect(Surface("rte-typing")).ToContainTextAsync("“Quote” a — b © wait… x → y");
    }

    [TestMethod]
    public async Task Typing_TheSlashMenu_FiltersAndAppliesACommand()
    {
        await OpenAsync(Route);

        await Surface("rte-typing").ClickAsync();
        await Page.Keyboard.TypeAsync("/");
        var filter = Page.Locator("#rte-typing .bit-rte-slash input[role='combobox']");
        await Expect(filter).ToBeFocusedAsync();
        var options = Page.Locator("#rte-typing .bit-rte-slash [role='option']");
        await Expect(options).ToHaveCountAsync(10);
        await Expect(options.First).ToHaveAttributeAsync("aria-selected", "true");

        // Filled in one go rather than typed: the filter is bound through the circuit, and on a loaded one the render of
        // a keystroke can come back after the keys typed since and put the shorter filter back over them.
        await filter.FillAsync("numb");
        await Expect(options).ToHaveCountAsync(1);
        await Expect(options).ToHaveTextAsync("Numbered list");
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Page.Locator("#rte-typing .bit-rte-slash")).ToHaveCountAsync(0);
        await Expect(Surface("rte-typing").Locator("ol")).ToHaveCountAsync(1);
        await Expect(Surface("rte-typing")).Not.ToContainTextAsync("/");

        // Arrow keys walk the options; Escape dismisses the menu.
        await Page.Keyboard.TypeAsync("x");
        await Page.Keyboard.PressAsync("Enter");
        await Page.Keyboard.PressAsync("Enter");
        await Page.Keyboard.TypeAsync("/");
        await Expect(filter).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(options.Nth(1)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(filter).ToHaveAttributeAsync("aria-activedescendant", (await options.Nth(1).GetAttributeAsync("id"))!);
        await Page.Keyboard.PressAsync("Escape");
        await Expect(Page.Locator("#rte-typing .bit-rte-slash")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task Shortcuts_ACustomMapBindsBlocksAndOverridesBuiltIns()
    {
        await OpenAsync(Route);

        await SelectTextAsync("rte-shortcuts", "text");
        await Page.Keyboard.PressAsync("Control+Shift+Digit1");
        await Expect(Surface("rte-shortcuts").Locator("h1")).ToHaveTextAsync("shortcut text");
        await Page.Keyboard.PressAsync("Control+Shift+Digit1");
        await Expect(Surface("rte-shortcuts").Locator("h1")).ToHaveCountAsync(0);

        await Page.Keyboard.PressAsync("Control+Shift+KeyQ");
        await Expect(Surface("rte-shortcuts").Locator("blockquote")).ToHaveCountAsync(1);

        // Ctrl+B was rebound to italic.
        await SelectTextAsync("rte-shortcuts", "text");
        await Page.Keyboard.PressAsync("Control+b");
        await Expect(Surface("rte-shortcuts").Locator("i")).ToHaveTextAsync("text");
        await Expect(Surface("rte-shortcuts").Locator("b, strong")).ToHaveCountAsync(0);
        await Expect(Btn("rte-shortcuts", "Italic")).ToHaveAttributeAsync("aria-keyshortcuts", new Regex("Control\\+B"));
    }

    [TestMethod]
    public async Task Help_AltZeroOpensTheShortcutsPanel_AndEscapeClosesIt()
    {
        await OpenAsync(Route);

        await Surface("rte-shortcuts").ClickAsync();
        await Page.Keyboard.PressAsync("Alt+Digit0");
        var panel = Page.Locator("#rte-shortcuts .bit-rte-help");
        await Expect(panel).ToBeVisibleAsync();
        var list = panel.Locator(".bit-rte-help-scroll");
        await Expect(list).ToBeFocusedAsync();
        await Expect(list).ToHaveAttributeAsync("role", "region");
        await Expect(Btn("rte-shortcuts", "Keyboard shortcuts")).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(panel.Locator("tbody tr").First).ToBeVisibleAsync();
        Assert.IsTrue(await panel.Locator("tbody tr").CountAsync() > 5);
        await Expect(panel.Locator("kbd", new() { HasTextString = "Ctrl+Shift+1" })).ToHaveCountAsync(1);

        await Page.Keyboard.PressAsync("Escape");
        await Expect(panel).ToHaveCountAsync(0);
        await Expect(Surface("rte-shortcuts")).ToBeFocusedAsync();

        // The surface is described by the hint that says where the help is.
        var hintId = (await Surface("rte-shortcuts").GetAttributeAsync("aria-describedby"))!.Split(' ').Last();
        await Expect(Page.Locator($"#{hintId}")).ToHaveTextAsync("Press Alt+0 for keyboard shortcuts.");
    }

    [TestMethod]
    public async Task QuickToolbar_FloatsOverASelection_AndFormatsIt()
    {
        await OpenAsync(Route);

        var quick = Page.Locator("#rte-quick .bit-rte-quick");
        await Expect(quick).ToHaveCountAsync(0);
        await Expect(Page.Locator("#rte-quick .bit-rte-tlb")).ToHaveCountAsync(0);

        await SelectTextAsync("rte-quick", "toolbar");
        await Expect(quick).ToBeVisibleAsync();
        await Expect(quick).ToHaveAttributeAsync("role", "toolbar");
        await Expect(quick).ToHaveAttributeAsync("aria-label", "Selection formatting");

        // It sits near the selection.
        var selection = await Page.EvaluateAsync<double[]>("() => { const r = getSelection().getRangeAt(0).getBoundingClientRect(); return [r.left, r.top, r.bottom]; }");
        var box = (await quick.BoundingBoxAsync())!;
        Assert.IsTrue(Math.Abs(box.Y + box.Height - selection[1]) < 80 || Math.Abs(box.Y - selection[2]) < 80, "the selection toolbar is far from the selection");

        await quick.Locator("button[aria-label='Bold']").ClickAsync();
        await Expect(Surface("rte-quick").Locator("b")).ToHaveTextAsync("toolbar");
        await Expect(quick.Locator("button[aria-label='Bold']")).ToHaveAttributeAsync("aria-pressed", "true");

        // A collapsed caret hides it.
        await CaretAtEndAsync("rte-quick");
        await Expect(quick).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task Mentions_AtOpensSuggestions_AndEnterInsertsAChip()
    {
        await OpenAsync(Route);

        await Surface("rte-mentions").ClickAsync();
        await Page.Keyboard.TypeAsync("hi @");
        var search = Page.Locator("#rte-mentions .bit-rte-mention-menu input[role='combobox']");
        await Expect(search).ToBeFocusedAsync();
        var options = Page.Locator("#rte-mentions .bit-rte-mention-menu [role='option']");
        await Expect(options).ToHaveCountAsync(3);

        await Page.Keyboard.TypeAsync("al");
        await Expect(options).ToHaveCountAsync(1);
        await Expect(options.Locator(".bit-rte-mention-name")).ToHaveTextAsync("Alan Turing");
        await Expect(options.Locator(".bit-rte-mention-desc")).ToHaveTextAsync("Computer scientist");
        await Page.Keyboard.PressAsync("Enter");

        var chip = Surface("rte-mentions").Locator("span.bit-rte-mention");
        await Expect(chip).ToHaveTextAsync("@Alan Turing");
        await Expect(chip).ToHaveAttributeAsync("data-mention-id", "u2");
        await Expect(Page.Locator("#last-mention")).ToHaveTextAsync("u2:Alan Turing");
        await Expect(Page.Locator("#mention-value")).ToContainTextAsync("data-mention-id=\"u2\"");

        // A search with no match says so; Escape dismisses it.
        await Page.Keyboard.TypeAsync(" @");
        await Expect(search).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("zz");
        await Expect(Page.Locator("#rte-mentions .bit-rte-mention-menu .bit-rte-emoji-empty")).ToHaveTextAsync("No matches");
        await Page.Keyboard.PressAsync("Escape");
        await Expect(Page.Locator("#rte-mentions .bit-rte-mention-menu")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task Emoji_ThePanelSearchesAndInsertsAnEmoji()
    {
        await OpenAsync(Route);

        await Page.Locator("#toolbar-select").SelectOptionAsync("Emoji");
        await Surface("rte-groups").ClickAsync();
        await Btn("rte-groups", "Insert emoji").ClickAsync();
        var panel = Page.Locator("#rte-groups .bit-rte-emoji-panel");
        await Expect(panel).ToBeVisibleAsync();
        await Expect(panel.Locator("input[aria-label='Search emoji']")).ToBeFocusedAsync();
        Assert.IsTrue(await panel.Locator(".bit-rte-emoji").CountAsync() > 20);

        await panel.Locator("input[aria-label='Search emoji']").FillAsync("zzzz-none");
        await Expect(panel.Locator(".bit-rte-emoji-empty")).ToHaveTextAsync("No matches");
        await panel.Locator("input[aria-label='Search emoji']").FillAsync("");

        var first = panel.Locator(".bit-rte-emoji").First;
        var glyph = (await first.TextContentAsync())!;
        await first.ClickAsync();
        await Expect(Surface("rte-groups")).ToContainTextAsync(glyph);
    }

    [TestMethod]
    public async Task FullScreen_CoversTheViewport_AndEscapeLeavesIt()
    {
        await OpenAsync(Route);

        await Page.Locator("#toolbar-select").SelectOptionAsync("FullScreen");
        var root = Page.Locator("#rte-groups");
        var toggle = Btn("rte-groups", "Toggle full screen");
        await toggle.ClickAsync();
        await Expect(root).ToHaveClassAsync(HasClass("bit-rte-fsc"));
        await Expect(toggle).ToHaveAttributeAsync("aria-pressed", "true");
        // Against the viewport the page has in full screen, which in Firefox is the whole screen rather than the size
        // the browser context gives the page outside it; read together, so a resize cannot fall between the two.
        var sizes = await root.EvaluateAsync<double[]>("el => { const r = el.getBoundingClientRect(); return [r.width, r.height, innerWidth, innerHeight]; }");
        Assert.AreEqual(sizes[2], sizes[0], 2);
        Assert.AreEqual(sizes[3], sizes[1], 2);

        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => document.fullscreenElement !== null"), "the browser is not in full screen");

        await toggle.ClickAsync();
        await Expect(toggle).ToHaveAttributeAsync("aria-pressed", "false");
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => document.fullscreenElement === null"));

        // Leaving full screen through the browser (Escape, its own UI) is followed.
        await toggle.ClickAsync();
        await Expect(root).ToHaveClassAsync(HasClass("bit-rte-fsc"));
        await Page.EvaluateAsync("() => document.exitFullscreen()");
        await Expect(root).Not.ToHaveClassAsync(HasClass("bit-rte-fsc"));
    }

    [TestMethod]
    public async Task CustomToolbar_OrderAndCustomItems()
    {
        await OpenAsync(Route);

        var groups = Page.Locator("#rte-custom .bit-rte-tlb > *");
        var stamp = Page.Locator("#rte-custom .bit-rte-tlb button[aria-label='Insert stamp']");
        await Expect(stamp).ToHaveCountAsync(1);
        await Expect(stamp).ToContainTextAsync("Stamp");
        // The custom item comes first, then the inline group, then the history group.
        var firstLabel = await groups.First.EvaluateAsync<string>("e => e.matches('button') ? e.getAttribute('aria-label') : e.querySelector('button').getAttribute('aria-label')");
        Assert.AreEqual("Insert stamp", firstLabel);
        var lastLabel = await groups.Last.EvaluateAsync<string>("e => e.querySelector('button')?.getAttribute('aria-label') ?? e.getAttribute('aria-label')");
        Assert.AreEqual("Undo", lastLabel);

        await CaretAtEndAsync("rte-custom");
        await stamp.ClickAsync();
        await Expect(Surface("rte-custom")).ToContainTextAsync("custom[STAMP]");
        await Expect(Page.Locator("#custom-value")).ToContainTextAsync("[STAMP]");

        // IsActive follows the selection state.
        await SelectTextAsync("rte-custom", "custom");
        await Btn("rte-custom", "Bold").ClickAsync();
        await SelectTextAsync("rte-custom", "cust");
        await Expect(stamp).ToHaveClassAsync(HasClass("bit-rte-act"));
    }

    [TestMethod]
    public async Task ToolbarKeyboard_IsOneTabStop_WithArrowKeys()
    {
        await OpenAsync(Route);

        var controls = Page.Locator("#rte-basic .bit-rte-tlb").Locator("button, select");
        var stops = await controls.EvaluateAllAsync<string[]>("els => els.map(e => String(e.getAttribute('tabindex')))");
        Assert.AreEqual(1, stops.Count(t => t != "-1"), "the toolbar is not one tab stop");

        // The arrows walk the enabled controls, and the stop is the first of them: Undo and Redo are disabled until
        // there is something to undo or redo.
        var buttons = Page.Locator("#rte-basic .bit-rte-tlb").Locator("button:not([disabled]), select:not([disabled])");
        Assert.AreNotEqual("-1", await buttons.First.GetAttributeAsync("tabindex"));

        await buttons.First.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(buttons.Nth(1)).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("End");
        await Expect(buttons.Last).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Home");
        await Expect(buttons.First).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowLeft");
        await Expect(buttons.Last).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task Form_LabelRequiredDescriptionAndCount()
    {
        await OpenAsync(Route);

        var root = Page.Locator("#rte-form-editor");
        var label = root.Locator(".bit-rte-lbl");
        await Expect(label).ToHaveTextAsync("Description");
        await Expect(label).ToHaveClassAsync(HasClass("bit-rte-req"));
        var surface = Surface("rte-form-editor");
        await Expect(surface).ToHaveAttributeAsync("aria-labelledby", (await label.GetAttributeAsync("id"))!);
        await Expect(surface).ToHaveAttributeAsync("aria-required", "true");
        Assert.IsNull(await surface.GetAttributeAsync("aria-label"));
        await Expect(Page.GetByRole(AriaRole.Textbox, new() { Name = "Description" })).ToHaveCountAsync(1);

        var describedBy = (await surface.GetAttributeAsync("aria-describedby"))!;
        var description = root.Locator(".bit-rte-dsc");
        await Expect(description).ToHaveTextAsync("Plain words work best.");
        StringAssert.Contains(describedBy, (await description.GetAttributeAsync("id"))!);

        var count = root.Locator(".bit-rte-cnt");
        await Expect(count).ToContainTextAsync("0 words · 0/40 chars");

        await label.ClickAsync();
        await Expect(surface).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("one two");
        await Expect(count).ToContainTextAsync("2 words · 7/40 chars");
    }

    [TestMethod]
    public async Task Form_ValidationRunsAsTyped_MaxLengthIsEnforced_AndAValidFormSubmits()
    {
        await OpenAsync(Route);

        var root = Page.Locator("#rte-form-editor");
        var surface = Surface("rte-form-editor");
        await surface.ClickAsync();
        await Page.Keyboard.TypeAsync("short");
        await Expect(Page.Locator("#form .validation-message")).ToHaveTextAsync("Write at least 20 characters.");
        await Expect(root).ToHaveClassAsync(HasClass("bit-inv"));
        await Expect(surface).ToHaveAttributeAsync("aria-invalid", "true");

        await Page.Keyboard.TypeAsync(" but now it is long enough to pass the limit check");
        await Expect(root.Locator(".bit-rte-cnt")).ToContainTextAsync("/40 chars");
        await Expect(root.Locator(".bit-rte-cnt-over")).ToHaveTextAsync("limit reached");
        var text = await surface.InnerTextAsync();
        Assert.IsTrue(text.Trim().Length <= 40, $"MaxLength let {text.Trim().Length} characters in");
        await Expect(Page.Locator("#form .validation-message")).ToHaveCountAsync(0);
        await Expect(root).Not.ToHaveClassAsync(HasClass("bit-inv"));

        await Page.ClickAsync("#btn-submit");
        await Expect(Page.Locator("#valid-submits")).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task Form_ErrorMessageAndInvalid_MarkTheEditor()
    {
        await OpenAsync(Route);

        var root = Page.Locator("#rte-error");
        await Expect(root).Not.ToHaveClassAsync(HasClass("bit-inv"));
        var borderBefore = await root.EvaluateAsync<string>("r => getComputedStyle(r).borderTopColor");

        await Page.ClickAsync("#btn-set-error");
        var message = root.Locator(".bit-rte-erm");
        await Expect(message).ToHaveTextAsync("The server rejected it.");
        await Expect(root).ToHaveClassAsync(HasClass("bit-inv"));
        await Expect(Surface("rte-error")).ToHaveAttributeAsync("aria-invalid", "true");
        StringAssert.Contains(await Surface("rte-error").GetAttributeAsync("aria-describedby"), (await message.GetAttributeAsync("id"))!);
        Assert.AreNotEqual(borderBefore, await root.EvaluateAsync<string>("r => getComputedStyle(r).borderTopColor"));

        // Editing the value clears the error the page set (@bind-Value:after is the page's), Invalid alone marks it too.
        await Page.ClickAsync("#btn-toggle-invalid");
        await Expect(root).ToHaveClassAsync(HasClass("bit-inv"));
    }

    [TestMethod]
    public async Task Events_FocusBlurAndSelectionChange()
    {
        await OpenAsync(Route);

        await SelectTextAsync("rte-events", "bold");
        await Expect(Page.Locator("#focus-count")).ToHaveTextAsync("1");
        await Expect(Page.Locator("#selection-state")).ToHaveTextAsync(new Regex("^bold:True\\|italic:False\\|block:p\\|"));

        await SelectTextAsync("rte-events", "events");
        await Expect(Page.Locator("#selection-state")).ToHaveTextAsync(new Regex("^bold:False\\|italic:False\\|block:p\\|"));

        await Page.Locator("#after-events").FocusAsync();
        await Expect(Page.Locator("#blur-count")).ToHaveTextAsync("1");
    }

    // The selection is reported only when what it says changed: a caret moving through text formatted
    // alike reports nothing (each move reported the same snapshot and rendered the editor for it), while one reaching
    // other formatting reports it once.
    [TestMethod]
    public async Task Events_ACaretMovingThroughTextFormattedAlike_ReportsNothing()
    {
        await OpenAsync(Route);

        await SelectTextAsync("rte-events", "events");
        await Expect(Page.Locator("#selection-state")).ToHaveTextAsync(new Regex("^bold:False\\|italic:False\\|block:p\\|"));
        await Page.Keyboard.PressAsync("ArrowLeft");
        await Page.WaitForTimeoutAsync(300);
        var reports = await Page.Locator("#selection-reports").TextContentAsync();

        // What the script sends .NET, counted on the reference it calls: not even sent, rather than sent and dropped.
        await Surface("rte-events").EvaluateAsync("""
            el => {
                const ref = el._dotNetRef;
                const call = ref.invokeMethodAsync.bind(ref);
                window.__rteSelectionCalls = 0;
                ref.invokeMethodAsync = (method, ...args) => {
                    if (method === 'OnSelectionChanged') window.__rteSelectionCalls++;
                    return call(method, ...args);
                };
            }
            """);

        for (var i = 0; i < 4; i++) await Page.Keyboard.PressAsync("ArrowRight");
        await Page.WaitForTimeoutAsync(300);

        await Expect(Page.Locator("#selection-reports")).ToHaveTextAsync(reports!);
        Assert.AreEqual(0, await Page.EvaluateAsync<int>("() => window.__rteSelectionCalls"), "the script sent the same snapshot again");

        await SelectTextAsync("rte-events", "bold");
        await Expect(Page.Locator("#selection-state")).ToHaveTextAsync(new Regex("^bold:True\\|"));
        await Expect(Page.Locator("#selection-reports")).ToHaveTextAsync((int.Parse(reports!) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));

        // The colors are read off the selection too: the highlight of what is marked.
        await SelectTextAsync("rte-events", "marked");
        await Expect(Page.Locator("#selection-state")).ToHaveTextAsync(new Regex("^bold:False\\|.*\\|back:#ffff00$"));
    }

    // The first change is reported as it happens, so the toolbar answers a click without waiting for a frame and its render
    // does not hold up what is typed right after it. The changes that follow are reported once, with the next frame.
    [TestMethod]
    public async Task Events_TheFirstSelectionChange_IsReportedWithoutWaitingForAFrame()
    {
        await OpenAsync(Route);
        await SelectTextAsync("rte-events", "events");
        await Expect(Page.Locator("#selection-state")).ToHaveTextAsync(new Regex("^bold:False\\|"));
        // Long enough for the frame that reports after this one, if any, to be over.
        await Page.WaitForTimeoutAsync(300);

        // The frames asked for from here on are held until the test lets them go.
        await Surface("rte-events").EvaluateAsync("""
            el => {
                const ref = el._dotNetRef;
                const call = ref.invokeMethodAsync.bind(ref);
                window.__rteSelectionCalls = [];
                ref.invokeMethodAsync = (method, ...args) => {
                    if (method === 'OnSelectionChanged') window.__rteSelectionCalls.push(args[0].bold + '|' + args[0].backColor);
                    return call(method, ...args);
                };
                const frame = window.requestAnimationFrame.bind(window);
                const held = [];
                window.requestAnimationFrame = callback => held.push(callback);
                window.__letFramesGo = () => {
                    window.requestAnimationFrame = frame;
                    held.splice(0).forEach(callback => frame(callback));
                };
            }
            """);

        await SelectTextAsync("rte-events", "bold");
        await Page.WaitForFunctionAsync("() => window.__rteSelectionCalls.length > 0");
        Assert.AreEqual("true|null", await Page.EvaluateAsync<string>("() => window.__rteSelectionCalls.join()"), "the first change");

        await SelectTextAsync("rte-events", "events");
        await Page.WaitForTimeoutAsync(100);
        await SelectTextAsync("rte-events", "marked");
        await Page.WaitForTimeoutAsync(100);
        Assert.AreEqual("true|null", await Page.EvaluateAsync<string>("() => window.__rteSelectionCalls.join()"), "the changes before the next frame");

        await Page.EvaluateAsync("() => window.__letFramesGo()");
        await Expect(Page.Locator("#selection-state")).ToHaveTextAsync(new Regex("^bold:False\\|.*\\|back:#ffff00$"));
        Assert.AreEqual("true|null,false|#ffff00", await Page.EvaluateAsync<string>("() => window.__rteSelectionCalls.join()"), "one report for the changes since the first");
    }

    [TestMethod]
    public async Task Localization_TheLocalizerReplacesTheStringsItKnows()
    {
        await OpenAsync(Route);

        await Expect(Page.Locator("#rte-localized .bit-rte-tlb")).ToHaveAttributeAsync("aria-label", "Formatierung");
        await Expect(Surface("rte-localized")).ToHaveAttributeAsync("aria-label", "Texteditor");
        await Expect(Btn("rte-localized", "Fett")).ToHaveAttributeAsync("title", "Fett (Strg+B)");
        await Expect(Btn("rte-localized", "Kursiv")).ToHaveCountAsync(1);
        await Expect(Btn("rte-localized", "Suchen und ersetzen")).ToHaveCountAsync(1);
        await Expect(Page.Locator("#rte-localized select[aria-label='Paragraph format'] option[value='p']")).ToHaveTextAsync("Standard");
        await Expect(Page.Locator("#rte-localized .bit-rte-hint")).ToHaveTextAsync("Alt+0 zeigt die Tastenkürzel.");
        // A key it does not know keeps the English default.
        await Expect(Btn("rte-localized", "Underline")).ToHaveCountAsync(1);
    }

    [TestMethod]
    public async Task Api_EveryPublicMethod()
    {
        await OpenAsync(Route);

        await Page.ClickAsync("#btn-api-focus");
        await Expect(Surface("rte-api")).ToBeFocusedAsync();

        await Page.ClickAsync("#btn-api-get-html");
        await Expect(Page.Locator("#api-result")).ToHaveTextAsync("html:<p>hello world</p>");
        await Page.ClickAsync("#btn-api-get-text");
        await Expect(Page.Locator("#api-result")).ToHaveTextAsync("text:hello world");
        await Page.ClickAsync("#btn-api-counts");
        await Expect(Page.Locator("#api-result")).ToHaveTextAsync("counts:11:2:False");

        await SelectTextAsync("rte-api", "world");
        await Page.ClickAsync("#btn-api-get-selected");
        await Expect(Page.Locator("#api-result")).ToHaveTextAsync("selected:world");
        await SelectTextAsync("rte-api", "world");
        await Page.ClickAsync("#btn-api-bold");
        await Expect(Surface("rte-api").Locator("b")).ToHaveTextAsync("world");

        await CaretAtEndAsync("rte-api");
        await Page.ClickAsync("#btn-api-insert-text");
        await Expect(Surface("rte-api")).ToContainTextAsync("world <text>");
        await Page.ClickAsync("#btn-api-insert-html");
        await Expect(Surface("rte-api").Locator("em")).ToHaveTextAsync("emph");
        await Expect(Surface("rte-api").Locator("script")).ToHaveCountAsync(0);

        await Page.ClickAsync("#btn-api-undo");
        await Expect(Surface("rte-api").Locator("em")).ToHaveCountAsync(0);
        await Page.ClickAsync("#btn-api-redo");
        await Expect(Surface("rte-api").Locator("em")).ToHaveCountAsync(1);

        await Page.ClickAsync("#btn-api-set-html");
        await Expect(Surface("rte-api").Locator("h2")).ToHaveTextAsync("Set by API");
        await Expect(Page.Locator("#api-value")).ToHaveTextAsync("<h2>Set by API</h2><p>two words</p>");

        await Page.ClickAsync("#btn-api-select-all");
        await Page.WaitForFunctionAsync("() => getSelection().toString().includes('Set by API') && getSelection().toString().includes('two words')");
        await Expect(Surface("rte-api")).ToBeFocusedAsync();

        await Page.ClickAsync("#btn-api-clear");
        await Expect(Surface("rte-api")).ToHaveTextAsync("");
        await Page.ClickAsync("#btn-api-counts");
        await Expect(Page.Locator("#api-result")).ToHaveTextAsync("counts:0:0:True");
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => window.__rteInjected === undefined"));
    }

    [TestMethod]
    public async Task ReadOnly_TheSurfaceIsAReadableTabStop()
    {
        await OpenAsync(Route);

        var root = Page.Locator("#rte-readonly");
        await Expect(root).ToHaveClassAsync(HasClass("bit-rte-ro"));
        var surface = Surface("rte-readonly");
        await Expect(surface).ToHaveAttributeAsync("contenteditable", "false");
        await Expect(surface).ToHaveAttributeAsync("aria-readonly", "true");
        await Expect(surface).ToHaveAttributeAsync("tabindex", "0");

        await surface.FocusAsync();
        await Expect(surface).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("typed");
        await Expect(surface).ToHaveTextAsync("Read-only content with find me twice: find me.");

        // Every control of the toolbar is off, the find panel (whose replace edits) included; the text stays selectable.
        await Expect(Btn("rte-readonly-toolbar", "Bold")).ToBeDisabledAsync();
        await Expect(Btn("rte-readonly-toolbar", "Bold")).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(Btn("rte-readonly-toolbar", "Find and replace")).ToBeDisabledAsync();
        await SelectTextAsync("rte-readonly", "content");
        Assert.AreEqual("content", await Page.EvaluateAsync<string>("() => getSelection().toString()"));
    }

    [TestMethod]
    public async Task Disabled_MarksEveryPart_AndDropsThePagesActivationHandlers()
    {
        await OpenAsync(Route);

        var root = Page.Locator("#rte-disabled");
        await Expect(root).ToHaveClassAsync(HasClass("bit-dis"));
        var surface = Surface("rte-disabled");
        await Expect(surface).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(surface).ToHaveAttributeAsync("contenteditable", "false");
        Assert.IsNull(await surface.GetAttributeAsync("tabindex"));
        await Expect(Btn("rte-disabled", "Bold")).ToBeDisabledAsync();
        await Expect(Btn("rte-disabled", "Bold")).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(Btn("rte-disabled", "Keyboard shortcuts")).ToBeDisabledAsync();

        await surface.ClickAsync(new() { Force = true });
        await root.Locator(".bit-rte-lbl").ClickAsync(new() { Force = true });
        await root.DispatchEventAsync("click");
        await surface.HoverAsync(new() { Force = true });
        await Expect(Page.Locator("#disabled-hovers")).Not.ToHaveTextAsync("0");
        await Expect(Page.Locator("#disabled-clicks")).ToHaveTextAsync("0");
        await Expect(Page.Locator("#disabled-keys")).ToHaveTextAsync("0");

        await Page.ClickAsync("#btn-toggle-disabled");
        await Expect(root).Not.ToHaveClassAsync(HasClass("bit-dis"));
        await Expect(surface).ToHaveAttributeAsync("contenteditable", "true");
        Assert.IsNull(await surface.GetAttributeAsync("aria-disabled"));
        await Expect(Btn("rte-disabled", "Bold")).ToBeEnabledAsync();
        await surface.ClickAsync();
        await Expect(Page.Locator("#disabled-clicks")).Not.ToHaveTextAsync("0");
        await Page.Keyboard.PressAsync("a");
        await Expect(Page.Locator("#disabled-keys")).Not.ToHaveTextAsync("0");
    }

    [TestMethod]
    public async Task Cascading_BitParams_SetDefaultsAndAnEditorsOwnValueWins()
    {
        await OpenAsync(Route);

        await Expect(Surface("rte-cascaded")).ToHaveAttributeAsync("aria-placeholder", "Cascaded placeholder");
        await Expect(Surface("rte-cascaded")).ToHaveClassAsync(HasClass("cascaded-editor"));
        await Expect(Page.Locator("#rte-cascaded .bit-rte-tlb")).ToHaveCountAsync(0);
        StringAssert.Contains(await Page.Locator("#rte-cascaded").GetAttributeAsync("style"), "--bit-RichTextEditor-height:9rem");

        await Expect(Surface("rte-cascaded-own")).ToHaveAttributeAsync("aria-placeholder", "My own placeholder");
        await Expect(Page.Locator("#rte-cascaded-own .bit-rte-tlb")).ToHaveCountAsync(1);
    }

    [TestMethod]
    public async Task StyleClassStylesAndClasses_ReachTheirParts()
    {
        await OpenAsync(Route);

        await Expect(Page.Locator("#rte-style")).ToHaveClassAsync(HasClass("custom-class"));
        await Expect(Page.Locator("#rte-style")).ToHaveCSSAsync("border-top-color", "rgb(165, 42, 42)");
        await Expect(Page.Locator("#rte-style")).ToHaveCSSAsync("margin-top", "7px");

        var root = Page.Locator("#rte-styles");
        await Expect(root).ToHaveClassAsync(HasClass("c-root"));
        await Expect(root).ToHaveCSSAsync("outline-color", "rgb(1, 1, 1)");
        var parts = new (string Selector, string Class, string Property, string Value)[]
        {
            (".bit-rte-lbl", "c-label", "color", "rgb(2, 2, 2)"),
            (".bit-rte-tlb", "c-toolbar", "background-color", "rgb(3, 3, 3)"),
            (".bit-rte-grp", "c-group", "padding-top", "3px"),
            (".bit-rte-tlb button", "c-button", "color", "rgb(4, 4, 4)"),
            (".bit-rte-edt", "c-editor", "color", "rgb(5, 5, 5)"),
            (".bit-rte-ftr", "c-footer", "background-color", "rgb(6, 6, 6)"),
            (".bit-rte-dsc", "c-description", "color", "rgb(7, 7, 7)"),
            (".bit-rte-cnt", "c-count", "color", "rgb(8, 8, 8)"),
        };
        foreach (var (selector, cls, property, value) in parts)
        {
            var part = root.Locator(selector).First;
            await Expect(part).ToHaveClassAsync(HasClass(cls));
            await Expect(part).ToHaveCSSAsync(property, value);
        }
    }

    [TestMethod]
    public async Task CssVariables_SetOnAnAncestor_RestyleTheEditor()
    {
        await OpenAsync(Route);

        var checks = new (string Selector, string Property, string Expected)[]
        {
            ("", "color", "rgb(11, 12, 13)"),
            ("", "background-color", "rgb(250, 240, 230)"),
            ("", "border-top-color", "rgb(1, 2, 3)"),
            ("", "border-top-width", "4px"),
            ("", "border-top-left-radius", "13px"),
            (" .bit-rte-tlb", "border-bottom-color", "rgb(4, 5, 6)"),
            (" .bit-rte-tlb", "background-color", "rgb(140, 150, 160)"),
            (" .bit-rte-edt", "padding-top", "17px"),
            (" .bit-rte-edt", "min-height", "150px"),
            (" .bit-rte-edt", "font-size", "19px"),
            (" .bit-rte-edt", "line-height", "38px"),
            (" .bit-rte-edt a", "color", "rgb(20, 30, 40)"),
            (" .bit-rte-edt code", "background-color", "rgb(50, 60, 70)"),
            (" .bit-rte-edt blockquote", "border-left-color", "rgb(80, 90, 100)"),
            (" .bit-rte-edt td", "border-top-color", "rgb(110, 120, 130)"),
            (" .bit-rte-tlb button", "width", "41px"),
            (" .bit-rte-tlb button", "color", "rgb(170, 180, 190)"),
            (" .bit-rte-tlb button", "border-top-left-radius", "9px"),
            (" .bit-rte-dsc", "color", "rgb(21, 22, 23)"),
            (" .bit-rte-cnt", "color", "rgb(24, 25, 26)"),
            (" .bit-rte-ftr", "background-color", "rgb(27, 28, 29)"),
        };

        foreach (var (selector, property, expected) in checks)
        {
            Assert.AreEqual(expected, await ComputedStyleAsync($"#rte-vars{selector}", property), $"{selector} {property}");
            Assert.AreNotEqual(expected, await ComputedStyleAsync($"#rte-vars-default{selector}", property), $"default {selector} {property}");
        }

        StringAssert.Contains(await ComputedStyleAsync("#rte-vars .bit-rte-edt", "font-family"), "Georgia");
        Assert.AreEqual("150px", await ComputedStyleAsync("#rte-vars .bit-rte-edt", "min-height"));
    }

    [TestMethod]
    public async Task Rtl_FlipsTheEditor_AndTheDirectionButtonsSetTheBlock()
    {
        await OpenAsync(Route);

        var root = Page.Locator("#rte-rtl");
        await Expect(root).ToHaveAttributeAsync("dir", "rtl");
        await Expect(root).ToHaveClassAsync(HasClass("bit-rtl"));

        foreach (var id in new[] { "rte-rtl", "rte-rtl-inherited" })
        {
            var toolbar = (await Page.Locator($"#{id} .bit-rte-tlb").BoundingBoxAsync())!;
            var first = (await Page.Locator($"#{id} .bit-rte-tlb button").First.BoundingBoxAsync())!;
            Assert.IsTrue(first.X > toolbar.X + toolbar.Width / 2, $"{id}: the first button is not on the right");
        }

        await SelectTextAsync("rte-rtl", "سلام");
        await Btn("rte-rtl", "Left to right").ClickAsync();
        await Expect(Surface("rte-rtl").Locator("[dir='ltr']")).ToHaveCountAsync(1);
        await Expect(Page.Locator("#rtl-value")).ToContainTextAsync("dir=\"ltr\"");

        // The toolbar's arrows follow what is on screen, over the enabled controls (Redo is disabled here).
        var buttons = Page.Locator("#rte-rtl .bit-rte-tlb").Locator("button:not([disabled]), select:not([disabled])");
        await buttons.First.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowLeft");
        await Expect(buttons.Nth(1)).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task Escape_InADialog_ClosesTheLinkPanelFirst_AndTheDialogOnTheNextPress()
    {
        await OpenAsync(Route);

        await Page.ClickAsync("#btn-open-dialog");
        await Expect(Page.Locator("#dialog-open")).ToHaveTextAsync("True");
        await Expect(Surface("rte-dialog")).ToBeVisibleAsync();
        // The shortcut is the script's, which the editor of a dialog opened just now is wired to a round trip after it
        // shows: pressed before that, Ctrl+K is the browser's.
        await Page.WaitForFunctionAsync("ed => typeof ed._onKeyDown === 'function'", await Surface("rte-dialog").ElementHandleAsync());

        await SelectTextAsync("rte-dialog", "dialog");
        await Page.Keyboard.PressAsync("Control+k");
        var panel = Page.Locator("#rte-dialog .bit-rte-bar[role='group']");
        await Expect(panel).ToBeVisibleAsync();
        await Expect(panel).ToHaveAttributeAsync("data-bit-esc", "claim");
        // The panel claims the Escapes pressed in it, and its field takes the focus a round trip after the panel shows:
        // an Escape pressed before that is pressed in the text, and is the dialog's.
        await Expect(panel.Locator("input[type='url']")).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Escape");
        await Expect(panel).ToHaveCountAsync(0);
        await Expect(Page.Locator("#dialog-open")).ToHaveTextAsync("True");

        await Surface("rte-dialog").FocusAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Expect(Page.Locator("#dialog-open")).ToHaveTextAsync("False");
    }

    [TestMethod]
    public async Task AutoFocus_MovesTheFocusIntoTheEditorOnLoad()
    {
        await OpenAsync("/e2e/rich-text-editor/autofocus");

        await Expect(Page.Locator("#rte-autofocus .bit-rte-edt")).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task Base_VisibilityAndHtmlAttributes_ReachTheRoot()
    {
        await OpenAsync("/e2e/rich-text-editor/autofocus");

        var root = Page.Locator("#rte-visibility");
        await Expect(root).ToHaveAttributeAsync("data-test", "rte-data");
        await Expect(root).ToHaveAttributeAsync("title", "Editor title");
        await Expect(root).ToBeVisibleAsync();

        await Page.ClickAsync("#btn-visibility");
        await Expect(Page.Locator("#visibility")).ToHaveTextAsync("Hidden");
        await Expect(root).ToHaveCSSAsync("visibility", "hidden");
        Assert.IsTrue((await root.BoundingBoxAsync())!.Height > 0, "a hidden editor keeps its box");

        await Page.ClickAsync("#btn-visibility");
        await Expect(Page.Locator("#visibility")).ToHaveTextAsync("Collapsed");
        await Expect(root).ToHaveCSSAsync("display", "none");

        await Page.ClickAsync("#btn-visibility");
        await Expect(root).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task Lifecycle_Unmount_DisposesWithoutAnError()
    {
        await OpenAsync(Route);

        await Btn("rte-unmount", "Toggle full screen").ClickAsync();
        await Expect(Page.Locator("#rte-unmount")).ToHaveClassAsync(HasClass("bit-rte-fsc"));

        await Page.Locator("#btn-toggle-mount").DispatchEventAsync("click");
        await Expect(Page.Locator("#mounted")).ToHaveTextAsync("False");
        await Expect(Page.Locator("#rte-unmount")).ToHaveCountAsync(0);

        await Page.ClickAsync("#btn-toggle-mount");
        await Expect(Surface("rte-unmount")).ToHaveTextAsync("unmount me");
        await Expect(Page.Locator("#rte-unmount")).Not.ToHaveClassAsync(HasClass("bit-rte-fsc"));

        Assert.IsFalse(await IsCircuitDeadAsync());
        await AssertNoServerErrorsAsync();
    }

    [TestMethod]
    public async Task History_TypingIsUndoneAWordAtATime_AndRedoneAgain()
    {
        await OpenAsync(Route);

        var surface = Surface("rte-ext");
        var undo = Btn("rte-ext", "Undo");
        var redo = Btn("rte-ext", "Redo");
        await Expect(undo).ToBeDisabledAsync();
        await Expect(redo).ToBeDisabledAsync();

        await CaretAtEndAsync("rte-ext");
        await Page.Keyboard.TypeAsync(" one two");
        await Expect(surface).ToContainTextAsync("two");
        // Text typed and not yet closed by a space is already something to undo.
        await Expect(undo).ToBeEnabledAsync();

        await Page.Keyboard.PressAsync("Control+z");
        await Expect(surface).Not.ToContainTextAsync("two");
        await Expect(surface).ToContainTextAsync("one");
        await Expect(Page.Locator("#ext-value")).Not.ToContainTextAsync("two");
        await Expect(redo).ToBeEnabledAsync();

        await Page.Keyboard.PressAsync("Control+z");
        await Expect(surface).Not.ToContainTextAsync("one");

        await redo.ClickAsync();
        await Expect(surface).ToContainTextAsync("one");
        await Page.Keyboard.PressAsync("Control+y");
        await Expect(surface).ToContainTextAsync("two");
        await Expect(redo).ToBeDisabledAsync();
    }

    [TestMethod]
    public async Task History_ANewEditAfterAnUndo_ClearsTheRedoSteps()
    {
        await OpenAsync(Route);

        await CaretAtEndAsync("rte-ext");
        await Btn("rte-ext", "Horizontal rule").ClickAsync();
        await Expect(Surface("rte-ext").Locator("hr")).ToHaveCountAsync(1);

        await Btn("rte-ext", "Undo").ClickAsync();
        await Expect(Surface("rte-ext").Locator("hr")).ToHaveCountAsync(0);
        await Expect(Btn("rte-ext", "Redo")).ToBeEnabledAsync();

        await CaretAtEndAsync("rte-ext");
        await Page.Keyboard.TypeAsync("x");
        await Expect(Btn("rte-ext", "Redo")).ToBeDisabledAsync();
    }

    [TestMethod]
    public async Task History_AnInputRuleIsUndoneBackToTheTextAsTyped()
    {
        await OpenAsync(Route);

        var surface = Surface("rte-typing");
        await surface.ClickAsync();
        await Page.Keyboard.TypeAsync("**bold**");
        await Expect(surface.Locator("strong")).ToHaveTextAsync("bold");

        await Page.Keyboard.PressAsync("Control+z");
        await Expect(surface.Locator("strong")).ToHaveCountAsync(0);
        await Expect(surface).ToContainTextAsync("**bold**");

        await Page.Keyboard.PressAsync("Control+y");
        await Expect(surface.Locator("strong")).ToHaveTextAsync("bold");
    }

    [TestMethod]
    public async Task History_TheBrowsersOwnUndoAndRedoReachTheEditorsHistory()
    {
        await OpenAsync(Route);

        var surface = Surface("rte-ext");
        await CaretAtEndAsync("rte-ext");
        await Btn("rte-ext", "Horizontal rule").ClickAsync();
        await Expect(surface.Locator("hr")).ToHaveCountAsync(1);

        // What the browser's Edit menu, a gesture or an assistive tool raises: the editor takes it, the native stack never
        // runs.
        const string Raise = "(e, type) => e.dispatchEvent(new InputEvent('beforeinput', { inputType: type, cancelable: true, bubbles: true }))";
        await surface.EvaluateAsync(Raise, "historyUndo");
        await Expect(surface.Locator("hr")).ToHaveCountAsync(0);
        await Expect(Page.Locator("#ext-value")).Not.ToContainTextAsync("<hr>");

        await surface.EvaluateAsync(Raise, "historyRedo");
        await Expect(surface.Locator("hr")).ToHaveCountAsync(1);
        await Expect(Page.Locator("#ext-value")).ToContainTextAsync("<hr>");
    }
}
