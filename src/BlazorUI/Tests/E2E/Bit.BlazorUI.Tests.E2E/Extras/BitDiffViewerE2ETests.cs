using System.Globalization;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitDiffViewer (BL-55 stage 2) on /e2e/diffviewer, in every engine: the two sides of a changed line level in one row, the
/// tints of the added and removed lines and of their changed words, the + and - beside them, the highlighting, the switch to
/// inline, the titles and the summary of the comparison; a long comparison drawing only the rows in view, scrolled to its
/// end, with each side scrolled sideways on its own by its bar, by a sideways wheel and by the arrow keys on its focused
/// bar, and the rows moved through by the keyboard; the text of new bars unscrolled after a switch of the view; the
/// no-changes and empty states; and the original on the right of a comparison read right to left. Stage 3: F7 and Shift+F7
/// from change to change and from the row the arrow keys reached, with the live region's words and the wrap; the summary's
/// next button keeping the focus; and the folds of the unchanged lines opened a step at a time, by Enter and by a click.
/// Stage 4: a change's Revert and Take buttons reached by Tab from its row, reverting and taking into the bound texts, and a
/// selection keeping to the side it started in. Stage 5: wrapped lines growing their row. Large texts and the accessibility
/// pass are in <see cref="BitDiffViewerLargeE2ETests"/> and <see cref="BitDiffViewerAccessibilityE2ETests"/>.
/// </summary>
[TestClass]
[E2ERetry]
public class BitDiffViewerE2ETests : E2ETestBase
{
    private const string Url = "/e2e/diffviewer";

    private ILocator Rows(string id) => Page.Locator($"#{id} .bit-dfv-row");

    private ILocator Row(string id, int line) => Rows(id).Filter(new() { Has = Page.Locator($".bit-dfv-ono .bit-dfv-lno", new() { HasTextString = line.ToString(CultureInfo.InvariantCulture) }) }).First;

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) =>
        await locator.BoundingBoxAsync() ?? throw new AssertFailedException("The element has no box.");

    [TestMethod]
    public async Task SideBySide_ARowHoldsBothSidesOfAChangedLine_Tinted_AndMarked()
    {
        await OpenAsync(Url);

        await Expect(Page.Locator("#dfv-code .bit-dfv-ott")).ToHaveTextAsync("a/Greeter.cs");
        await Expect(Page.Locator("#dfv-code .bit-dfv-mtt")).ToHaveTextAsync("b/Greeter.cs");
        await Expect(Page.Locator("#dfv-code [role=grid]")).ToHaveAttributeAsync("aria-label", "Comparison of a/Greeter.cs and b/Greeter.cs");
        await Expect(Page.Locator("#dfv-summary")).ToHaveTextAsync("3 +4 -3");

        // Line 5 of each: the signature, changed.
        var row = Rows("dfv-code").Nth(4);
        var old = row.Locator(".bit-dfv-old");
        var @new = row.Locator(".bit-dfv-new");
        await Expect(old).ToHaveClassAsync(HasClass("bit-dfv-rem"));
        await Expect(@new).ToHaveClassAsync(HasClass("bit-dfv-add"));
        Assert.AreEqual((await BoxAsync(old)).Y, (await BoxAsync(@new)).Y, 0.5, "Both sides of the line are level.");
        Assert.IsTrue((await BoxAsync(old)).X < (await BoxAsync(@new)).X, "The original is on the start side.");

        await Expect(row.Locator(".bit-dfv-ono .bit-dfv-mrk")).ToHaveTextAsync("-");
        await Expect(row.Locator(".bit-dfv-nno .bit-dfv-mrk")).ToHaveTextAsync("+");
        await Expect(@new.Locator("ins.bit-dfv-wrd")).ToContainTextAsync(["bool shout = false"]);

        // The tints: the line's, and its changed words' stronger one; none on an unchanged line.
        var lineTint = await old.EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor");
        var wordTint = await @new.Locator("ins.bit-dfv-wrd").First.EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor");
        var plain = await Rows("dfv-code").Nth(2).Locator(".bit-dfv-old").EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor");
        Assert.AreNotEqual(plain, lineTint);
        Assert.AreNotEqual(lineTint, wordTint);
        StringAssert.Matches(plain, new System.Text.RegularExpressions.Regex(@"^(transparent|rgba\(0, 0, 0, 0\))$"));

        // An ins and a del are drawn with no line under or through them.
        Assert.AreEqual("none", await @new.Locator("ins.bit-dfv-wrd").First.EvaluateAsync<string>("e => getComputedStyle(e).textDecorationLine"));
    }

    [TestMethod]
    public async Task TheHighlighting_ColorsEachSideWhole_AndTheNumbersAreNeverSelected()
    {
        await OpenAsync(Url);

        // The second line of a comment opened on the first, cut around its changed words.
        var comment = Rows("dfv-code").Nth(1).Locator(".bit-dfv-new .bit-dfv-cmt").First;
        await Expect(comment).ToContainTextAsync("of the world");
        var keyword = Rows("dfv-code").Nth(2).Locator(".bit-dfv-old .bit-dfv-kwd").First;
        await Expect(keyword).ToHaveTextAsync("public");
        Assert.AreNotEqual(await comment.EvaluateAsync<string>("e => getComputedStyle(e).color"),
                           await keyword.EvaluateAsync<string>("e => getComputedStyle(e).color"));

        Assert.AreEqual("none", await Rows("dfv-code").First.Locator(".bit-dfv-ono").EvaluateAsync<string>("e => getComputedStyle(e).userSelect || getComputedStyle(e).webkitUserSelect"));
    }

    [TestMethod]
    public async Task Inline_PutsTheRemovedLinesAboveTheAddedOnes_InOneColumn()
    {
        await OpenAsync(Url);

        await Page.Locator("#dfv-inline").ClickAsync();
        await Expect(Page.Locator("#dfv-code")).ToHaveClassAsync(HasClass("bit-dfv-inl"));
        await Expect(Page.Locator("#dfv-code .bit-dfv-old")).ToHaveCountAsync(0);

        // Lines 1, 2 removed, 2 added, 3, 4, 5 removed, 5 added...
        var texts = await Page.Locator("#dfv-code .bit-dfv-txt .bit-dfv-cod").AllTextContentsAsync();
        Assert.AreEqual("   of the world. */", texts[1]);
        Assert.AreEqual("   of the world, by name. */", texts[2]);
        await Expect(Rows("dfv-code").Nth(1).Locator(".bit-dfv-txt")).ToHaveClassAsync(HasClass("bit-dfv-rem"));
        await Expect(Rows("dfv-code").Nth(2).Locator(".bit-dfv-txt")).ToHaveClassAsync(HasClass("bit-dfv-add"));

        var removed = await BoxAsync(Rows("dfv-code").Nth(1).Locator(".bit-dfv-txt"));
        var added = await BoxAsync(Rows("dfv-code").Nth(2).Locator(".bit-dfv-txt"));
        Assert.AreEqual(removed.X, added.X, 0.5);
        Assert.IsTrue(added.Y > removed.Y);
    }

    [TestMethod]
    public async Task ALongComparison_DrawsOnlyTheRowsInView_AndScrollsToItsEnd()
    {
        await OpenAsync(Url);

        var grid = Page.Locator("#dfv-long [role=grid]");
        await Expect(grid).ToHaveAttributeAsync("aria-rowcount", "10001");
        Assert.IsTrue(await Rows("dfv-long").CountAsync() < 120, "Only a window of the rows is drawn.");

        await grid.EvaluateAsync("e => e.scrollTop = e.scrollHeight");
        await Expect(Page.Locator("#dfv-long .bit-dfv-row[aria-rowindex='10001'] .bit-dfv-old .bit-dfv-cod")).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("^Line 10000: "));
        Assert.IsTrue(await Rows("dfv-long").CountAsync() < 120);

        // The keyboard moves through the rows, the list scrolling along.
        await grid.EvaluateAsync("e => e.scrollTop = 0");
        await Expect(Page.Locator("#dfv-long .bit-dfv-row[aria-rowindex='1']")).ToBeVisibleAsync();
        await Page.Locator("#dfv-long .bit-dfv-row[aria-rowindex='1']").FocusAsync();
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Page.Locator("#dfv-long .bit-dfv-row[aria-rowindex='2']")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Control+End");
        await Expect(Page.Locator("#dfv-long .bit-dfv-row[aria-rowindex='10001']")).ToBeFocusedAsync();
    }

    // Waits for the left edge of the element the selector finds to come before x.
    private Task WaitForLeftOfAsync(string selector, double x) =>
        Page.WaitForFunctionAsync("([s, x]) => { const e = document.querySelector(s); return !!e && e.getBoundingClientRect().left < x; }",
                                  new object[] { selector, x });

    [TestMethod]
    public async Task EachSide_ScrollsSidewaysOnItsOwn_ByItsBar_AndBySidewaysWheel()
    {
        await OpenAsync(Url);

        const string first = "#dfv-long .bit-dfv-row[aria-rowindex='1']";
        var oldStart = (await BoxAsync(Page.Locator($"{first} .bit-dfv-old .bit-dfv-cod"))).X;
        var newStart = (await BoxAsync(Page.Locator($"{first} .bit-dfv-new .bit-dfv-cod"))).X;

        var oldBar = Page.Locator("#dfv-long .bit-dfv-hso");
        Assert.IsTrue(await oldBar.EvaluateAsync<bool>("e => e.scrollWidth > e.clientWidth"), "The long lines overflow their side.");

        await oldBar.EvaluateAsync("e => e.scrollLeft = 200");
        await WaitForLeftOfAsync($"{first} .bit-dfv-old .bit-dfv-cod", oldStart - 150);
        Assert.AreEqual(newStart, (await BoxAsync(Page.Locator($"{first} .bit-dfv-new .bit-dfv-cod"))).X, 0.5, "The other side stays where it was.");

        // A sideways wheel over the modified side scrolls that side alone.
        var newBox = await BoxAsync(Page.Locator($"{first} .bit-dfv-new"));
        await Page.Mouse.MoveAsync(newBox.X + newBox.Width / 2, newBox.Y + newBox.Height / 2);
        await Page.Mouse.WheelAsync(120, 0);
        await WaitForLeftOfAsync($"{first} .bit-dfv-new .bit-dfv-cod", newStart - 60);
        Assert.IsTrue(await Page.Locator("#dfv-long .bit-dfv-hsn").EvaluateAsync<double>("e => e.scrollLeft") > 60);
        Assert.IsTrue((await BoxAsync(Page.Locator($"{first} .bit-dfv-old .bit-dfv-cod"))).X < oldStart - 150, "The original side stays scrolled.");

        // A row drawn later, scrolled into view, takes its side's offset as it is drawn.
        await Page.Locator("#dfv-long [role=grid]").EvaluateAsync("e => e.scrollTop = 20000");
        const string later = "#dfv-long .bit-dfv-row[aria-rowindex='1005']";
        await Expect(Page.Locator(later)).ToBeAttachedAsync();
        Assert.IsTrue((await BoxAsync(Page.Locator($"{later} .bit-dfv-old .bit-dfv-cod"))).X < oldStart - 150);
        Assert.IsTrue((await BoxAsync(Page.Locator($"{later} .bit-dfv-new .bit-dfv-cod"))).X < newStart - 60);
    }

    [TestMethod]
    public async Task EachSidesBar_IsFocusable_AndTheArrowKeysScrollItsSide()
    {
        await OpenAsync(Url);

        const string first = "#dfv-long .bit-dfv-row[aria-rowindex='1']";
        var oldStart = (await BoxAsync(Page.Locator($"{first} .bit-dfv-old .bit-dfv-cod"))).X;
        var newStart = (await BoxAsync(Page.Locator($"{first} .bit-dfv-new .bit-dfv-cod"))).X;

        var oldBar = Page.Locator("#dfv-long .bit-dfv-hso");
        await oldBar.FocusAsync();
        await Expect(oldBar).ToBeFocusedAsync();
        await Expect(oldBar).ToHaveAttributeAsync("role", "scrollbar");

        for (var i = 0; i < 5; i++) await Page.Keyboard.PressAsync("ArrowRight");
        await WaitForLeftOfAsync($"{first} .bit-dfv-old .bit-dfv-cod", oldStart - 20);
        Assert.AreEqual(newStart, (await BoxAsync(Page.Locator($"{first} .bit-dfv-new .bit-dfv-cod"))).X, 0.5, "The other side stays where it was.");
        Assert.AreNotEqual("0", await oldBar.GetAttributeAsync("aria-valuenow"), "The bar says how far it is scrolled.");
    }

    [TestMethod]
    public async Task SwitchingTheView_StartsTheTextOfItsNewBarsUnscrolled()
    {
        await OpenAsync(Url);

        const string first = "#dfv-code .bit-dfv-row[aria-rowindex='5']";

        // Narrow enough for the code to overflow its side, then scrolled.
        await Page.Locator("#dfv-code").EvaluateAsync("e => e.style.width = '420px'");
        var oldBar = Page.Locator("#dfv-code .bit-dfv-hso");
        await Page.WaitForFunctionAsync("() => { const e = document.querySelector('#dfv-code .bit-dfv-hso'); return e.scrollWidth > e.clientWidth; }");
        var oldStart = (await BoxAsync(Page.Locator($"{first} .bit-dfv-old .bit-dfv-cod"))).X;
        await oldBar.EvaluateAsync("e => e.scrollLeft = 40");
        await WaitForLeftOfAsync($"{first} .bit-dfv-old .bit-dfv-cod", oldStart - 20);

        // Inline and back: the new bars are unscrolled, and so is the text they move.
        await Page.Locator("#dfv-inline").ClickAsync();
        await Expect(Page.Locator("#dfv-code .bit-dfv-hsi")).ToBeAttachedAsync();
        await Page.Locator("#dfv-inline").ClickAsync();
        await Expect(Page.Locator("#dfv-code .bit-dfv-hso")).ToBeAttachedAsync();

        Assert.AreEqual(0, await Page.Locator("#dfv-code .bit-dfv-hso").EvaluateAsync<double>("e => e.scrollLeft"));
        await Page.WaitForFunctionAsync("([s, x]) => { const e = document.querySelector(s); return !!e && Math.abs(e.getBoundingClientRect().left - x) < 0.5; }",
                                        new object[] { $"{first} .bit-dfv-old .bit-dfv-cod", (double)oldStart });
    }

    private ILocator GridRow(string id, int rowIndex) => Page.Locator($"#{id} .bit-dfv-row[aria-rowindex='{rowIndex.ToString(CultureInfo.InvariantCulture)}']");

    // Waits for the row to be in the view of its list, which scrolls on its own: the page around it may have the list
    // itself out of the window.
    private Task WaitForInListAsync(string id, int rowIndex) =>
        Page.WaitForFunctionAsync("([g, r]) => { const grid = document.querySelector(g); const row = grid && grid.querySelector(r); if (!row) return false; " +
                                  "const a = grid.getBoundingClientRect(), b = row.getBoundingClientRect(); return b.top >= a.top - 0.5 && b.bottom <= a.bottom + 0.5; }",
                                  new object[] { $"#{id} [role=grid]", $".bit-dfv-row[aria-rowindex='{rowIndex.ToString(CultureInfo.InvariantCulture)}']" });

    [TestMethod]
    public async Task F7_GoesFromChangeToChange_FromTheRowTheUserIsOn_AndSaysWhichOne()
    {
        await OpenAsync(Url);

        // Line 120 changed (row 120), line 5000 removed (row 5000), a line added before line 9990 (row 9990, the modified's 9989).
        await Expect(Page.Locator("#dfv-long .bit-dfv-scn")).ToHaveTextAsync("3 changes");
        var live = Page.Locator("#dfv-long .bit-dfv-liv");

        await GridRow("dfv-long", 1).FocusAsync();
        await Page.Keyboard.PressAsync("F7");
        await Expect(GridRow("dfv-long", 120)).ToBeFocusedAsync();
        await WaitForInListAsync("dfv-long", 120);
        await Expect(live).ToHaveTextAsync("Change 1 of 3: line 120 removed, line 120 added.");

        await Page.Keyboard.PressAsync("F7");
        await Expect(GridRow("dfv-long", 5000)).ToBeFocusedAsync();
        await Expect(live).ToHaveTextAsync("Change 2 of 3: line 5000 removed.");

        // The arrow keys go on from there, and F7 from the row they reached.
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(GridRow("dfv-long", 5001)).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Shift+F7");
        await Expect(GridRow("dfv-long", 5000)).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Shift+F7");
        await Page.Keyboard.PressAsync("Shift+F7");
        await Expect(GridRow("dfv-long", 9990)).ToBeFocusedAsync();
        await Expect(live).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("^Change 3 of 3: line 9989 added\\. Back at the last change\\.\\s?$"));
    }

    [TestMethod]
    public async Task TheNextChangeButton_MakesTheChangeTheCurrentRow_AndKeepsTheFocus()
    {
        await OpenAsync(Url);

        // Pressed from the keyboard: WebKit does not focus a button it clicks.
        var next = Page.Locator("#dfv-long .bit-dfv-ncb");
        await next.FocusAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(GridRow("dfv-long", 120)).ToHaveAttributeAsync("tabindex", "0");
        await WaitForInListAsync("dfv-long", 120);
        await Expect(next).ToBeFocusedAsync();

        // F7 on the button goes on, the focus still on the button.
        await Page.Keyboard.PressAsync("F7");
        await Expect(GridRow("dfv-long", 5000)).ToHaveAttributeAsync("tabindex", "0");
        await Expect(next).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task AFold_ShowsItsLines_AStepAtATime_AllOnEnter_OrAllOnAClick()
    {
        await OpenAsync(Url);

        var grid = Page.Locator("#dfv-fold [role=grid]");
        var live = Page.Locator("#dfv-fold .bit-dfv-liv");
        await Expect(grid).ToHaveAttributeAsync("aria-rowcount", "17");
        await Expect(GridRow("dfv-fold", 1).Locator(".bit-dfv-fal")).ToHaveTextAsync("46 unchanged lines");
        await Expect(GridRow("dfv-fold", 9).Locator(".bit-dfv-fal")).ToHaveTextAsync("93 unchanged lines");

        // Down from the lines above the middle fold: 20 more, the fold moving under them and taking the focus.
        await GridRow("dfv-fold", 9).Locator(".bit-dfv-fxb").First.ClickAsync();
        await Expect(grid).ToHaveAttributeAsync("aria-rowcount", "37");
        await Expect(GridRow("dfv-fold", 29).Locator(".bit-dfv-fal")).ToHaveTextAsync("73 unchanged lines");
        await Expect(GridRow("dfv-fold", 29)).ToBeFocusedAsync();
        await Expect(live).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("^20 unchanged lines shown\\.\\s?$"));
        await Expect(GridRow("dfv-fold", 28).Locator(".bit-dfv-old .bit-dfv-cod")).ToHaveTextAsync("Line 73");

        // Enter on the fold's row shows the rest, its first line taking the row.
        await Page.Keyboard.PressAsync("Enter");
        await Expect(grid).ToHaveAttributeAsync("aria-rowcount", "109");
        await Expect(GridRow("dfv-fold", 29)).ToBeFocusedAsync();
        await Expect(GridRow("dfv-fold", 29).Locator(".bit-dfv-old .bit-dfv-cod")).ToHaveTextAsync("Line 74");
        await Expect(live).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("^73 unchanged lines shown\\.\\s?$"));

        // A click on the first fold shows all its lines: the list is scrolled back up to it first, as the moves took it down.
        await grid.EvaluateAsync("e => e.scrollTop = 0");
        await GridRow("dfv-fold", 1).Locator(".bit-dfv-fal").ClickAsync();
        await Expect(grid).ToHaveAttributeAsync("aria-rowcount", "154");
        await Expect(GridRow("dfv-fold", 1).Locator(".bit-dfv-old .bit-dfv-cod")).ToHaveTextAsync("Line 1");
    }

    [TestMethod]
    public async Task AChangesButtons_AreReachedByTab_AndRevertAndTakeTheBoundTexts()
    {
        await OpenAsync(Url);

        var live = Page.Locator("#dfv-act .bit-dfv-liv");
        var take = GridRow("dfv-act", 2).Locator(".bit-dfv-atk");
        var revert = GridRow("dfv-act", 2).Locator(".bit-dfv-arv");
        await Expect(revert).ToHaveTextAsync("Revert");
        await Expect(revert).ToHaveAttributeAsync("tabindex", "-1");

        // The grid is one tab stop: on the change's first row, Tab reaches its buttons, Take then Revert.
        await GridRow("dfv-act", 2).FocusAsync();
        await Expect(revert).ToHaveAttributeAsync("tabindex", "0");
        await Page.Keyboard.PressAsync("Tab");
        await Expect(take).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Tab");
        await Expect(revert).ToBeFocusedAsync();

        // Reverted: the modified takes the original's line back, the comparison follows, and the focus is on the line's row.
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Page.Locator("#dfv-act-modified")).ToHaveTextAsync("a|b|c|d|e|F|g|h|");
        await Expect(Page.Locator("#dfv-act .bit-dfv-scn")).ToHaveTextAsync("2 changes");
        await Expect(live).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("^Change 1 reverted\\.\\s?$"));
        await Expect(GridRow("dfv-act", 2)).ToBeFocusedAsync();
        await Expect(GridRow("dfv-act", 2).Locator(".bit-dfv-act")).ToHaveCountAsync(0);

        // Leaving a change's row takes its buttons out of the tab order again.
        await GridRow("dfv-act", 6).FocusAsync();
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(GridRow("dfv-act", 6).Locator(".bit-dfv-arv")).ToHaveAttributeAsync("tabindex", "-1");

        // Taken by a click: the original takes the added line.
        await GridRow("dfv-act", 8).Locator(".bit-dfv-atk").ClickAsync();
        await Expect(Page.Locator("#dfv-act-original")).ToHaveTextAsync("a|b|c|d|e|f|g|h|");
        await Expect(Page.Locator("#dfv-act .bit-dfv-scn")).ToHaveTextAsync("1 change");
        await Expect(live).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("^Change 2 taken into the original\\.\\s?$"));
    }

    [TestMethod]
    public async Task ASelection_KeepsToTheSideItStartedIn()
    {
        await OpenAsync(Url);

        // From the start of the original's first line to the end of the modified's fourth: only the original is selected.
        var from = await BoxAsync(Rows("dfv-code").Nth(0).Locator(".bit-dfv-old .bit-dfv-cod"));
        var to = await BoxAsync(Rows("dfv-code").Nth(3).Locator(".bit-dfv-new"));
        await Page.Mouse.MoveAsync(from.X + 1, from.Y + from.Height / 2);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync(to.X + to.Width - 2, to.Y + to.Height / 2, new() { Steps = 8 });
        await Page.Mouse.UpAsync();

        await Expect(Page.Locator("#dfv-code .bit-dfv-bdy")).ToHaveAttributeAsync("data-bit-dfv-sel", "o");
        Assert.AreEqual("none", await Rows("dfv-code").First.Locator(".bit-dfv-new").EvaluateAsync<string>("e => getComputedStyle(e).userSelect || getComputedStyle(e).webkitUserSelect"));

        var selected = await Page.EvaluateAsync<string>("() => getSelection().toString()");
        StringAssert.Contains(selected, "Greets the people");
        StringAssert.Contains(selected, "of the world. */");
        Assert.IsFalse(selected.Contains("by name", StringComparison.Ordinal), $"The modified's text was selected: {selected}");
    }

    [TestMethod]
    public async Task WrappedLines_GrowTheirRow_WhichTheListLaysTheNextRowsUnder()
    {
        await OpenAsync(Url);

        await Expect(Page.Locator("#dfv-wrap")).ToHaveClassAsync(HasClass("bit-dfv-wrp"));
        await Expect(Page.Locator("#dfv-wrap .bit-dfv-hsb")).ToHaveCountAsync(0);

        // Row 2's line wraps on both sides: the row is several lines high, its sides level, and row 3 below it, measured.
        var first = await BoxAsync(Rows("dfv-wrap").Nth(0));
        await Page.WaitForFunctionAsync("() => { const r = document.querySelectorAll('#dfv-wrap .bit-dfv-row'); return r.length === 3 && r[2].getBoundingClientRect().top >= r[1].getBoundingClientRect().bottom - 0.5; }");
        var wrapped = await BoxAsync(Rows("dfv-wrap").Nth(1));
        var next = await BoxAsync(Rows("dfv-wrap").Nth(2));
        Assert.IsTrue(wrapped.Height >= 2 * first.Height - 0.5, $"The wrapped row is {wrapped.Height}px high, a line {first.Height}px.");
        Assert.AreEqual(wrapped.Y + wrapped.Height, next.Y, 0.5, "The next row starts where the wrapped one ends.");

        var old = await BoxAsync(Rows("dfv-wrap").Nth(1).Locator(".bit-dfv-old"));
        var @new = await BoxAsync(Rows("dfv-wrap").Nth(1).Locator(".bit-dfv-new"));
        Assert.AreEqual(old.Y, @new.Y, 0.5, "Both sides of the line are level.");

        // Nothing is cut off at the side's edge.
        Assert.IsFalse(await Rows("dfv-wrap").Nth(1).Locator(".bit-dfv-new").EvaluateAsync<bool>("e => e.scrollWidth > e.clientWidth + 1"));
    }

    [TestMethod]
    public async Task TwoEqualTexts_SaySo_AndTwoEmptyOnes_ShowTheEmptyText()
    {
        await OpenAsync(Url);

        await Expect(Page.Locator("#dfv-same .bit-dfv-noc")).ToHaveTextAsync("No changes");
        await Expect(Rows("dfv-same")).ToHaveCountAsync(2);
        await Expect(Page.Locator("#dfv-empty .bit-dfv-emp")).ToHaveTextAsync("Nothing to compare");
        await Expect(Page.Locator("#dfv-empty [role=grid]")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task RightToLeft_TheOriginalStandsOnTheRight_AndItsTextStillReadsLeftToRight()
    {
        await OpenAsync(Url);

        var row = Rows("dfv-rtl").Nth(1);
        var old = await BoxAsync(row.Locator(".bit-dfv-old"));
        var @new = await BoxAsync(row.Locator(".bit-dfv-new"));
        Assert.IsTrue(old.X > @new.X, "The original is on the start side, at the right.");
        Assert.AreEqual("ltr", await row.Locator(".bit-dfv-old").EvaluateAsync<string>("e => getComputedStyle(e).direction"));

        // The scroll bars stand under their own sides.
        var bar = await BoxAsync(Page.Locator("#dfv-rtl .bit-dfv-hso"));
        Assert.AreEqual(old.X, bar.X, 1);
    }
}