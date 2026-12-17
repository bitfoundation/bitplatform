using System.Globalization;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitDiffViewer (BL-55 stage 2) on /e2e/diffviewer, in every engine: the two sides of a changed line level in one row, the
/// tints of the added and removed lines and of their changed words, the + and - beside them, the highlighting, the switch to
/// inline, the titles and the summary of the comparison; a long comparison drawing only the rows in view, scrolled to its
/// end, with each side scrolled sideways on its own by its bar, by a sideways wheel and by the arrow keys on its focused
/// bar, and the rows moved through by the keyboard; the text of new bars unscrolled after a switch of the view; the
/// no-changes and empty states; and the original on the right of a comparison read right to left.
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