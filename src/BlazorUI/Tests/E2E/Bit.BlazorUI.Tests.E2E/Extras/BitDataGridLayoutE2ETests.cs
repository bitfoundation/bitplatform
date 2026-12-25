namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// Where BitDataGrid's parts line up (#15995): an aligned title stands over its values whether or not the column is
/// sorted, one line parts the last row from the pager and a pinned band from its neighbour, the pager keeps to one row
/// in a grid as narrow as a phone and names no count before it knows one, and the rows and the
/// header keep inside the corners (#15974).
/// </summary>
[TestClass]
[E2ERetry]
public class BitDataGridLayoutE2ETests : BitDataGridE2ETestBase
{
    private const string Url = "/e2e/data-grid/layout";

    // The left and right edges of the text an element holds, whatever box it is laid out in.
    private const string TextEdgesScript =
        """
        el => {
            const range = document.createRange();
            range.selectNodeContents(el);
            const rect = range.getBoundingClientRect();
            return [rect.left, rect.right];
        }
        """;

    // The width of the line between two neighbouring cells, for each row of the grid.
    private const string FrozenEndLinesScript =
        """
        el => [...el.querySelectorAll('.bit-dtg-frozen-end')].map(cell => {
            const before = getComputedStyle(cell.previousElementSibling);
            return parseFloat(before.borderInlineEndWidth) + parseFloat(getComputedStyle(cell).borderInlineStartWidth);
        })
        """;

    private Task<double[]> TextEdgesAsync(ILocator locator) => locator.First.EvaluateAsync<double[]>(TextEdgesScript);

    [TestMethod]
    [DataRow("grid-align", 1, true, DisplayName = "End")]
    [DataRow("grid-align", 2, true, DisplayName = "Right")]
    [DataRow("grid-align", 3, false, DisplayName = "Left")]
    [DataRow("grid-align", 4, false, DisplayName = "Start")]
    [DataRow("grid-align", 5, true, DisplayName = "End, not sortable")]
    [DataRow("grid-align-plain", 1, true, DisplayName = "End, not bordered")]
    [DataRow("grid-align-plain", 5, true, DisplayName = "End, neither bordered nor sortable")]
    [DataRow("grid-align-rtl", 1, false, DisplayName = "End, right to left")]
    [DataRow("grid-align-rtl", 2, true, DisplayName = "Right, right to left")]
    [DataRow("grid-align-rtl", 3, false, DisplayName = "Left, right to left")]
    [DataRow("grid-align-rtl", 4, true, DisplayName = "Start, right to left")]
    public async Task Header_AnAlignedTitle_StandsOverItsValuesSortedOrNot(string id, int ariaColIndex, bool right)
    {
        await OpenAsync(Url);

        var edge = right ? 1 : 0;
        var header = HeaderCell(id, ariaColIndex);
        var title = header.Locator(".bit-dtg-htitle");
        var values = (await TextEdgesAsync(Cell(id, 0, ariaColIndex).Locator(".bit-dtg-cell-text")))[edge];

        Assert.AreEqual(values, (await TextEdgesAsync(title))[edge], 0.5, "The title does not stand over its values.");

        if (ariaColIndex == 5) return;

        await header.Locator("button.bit-dtg-htext").ClickAsync();
        await Expect(header).ToHaveAttributeAsync("aria-sort", "ascending");
        Assert.AreEqual(values, (await TextEdgesAsync(title))[edge], 0.5, "Sorting the column moved its title.");
    }

    // The arrow stands before an end-aligned title, whose overflow would run past the start of the label, over the arrow.
    [TestMethod]
    public async Task Header_AnEndAlignedTitleWiderThanItsColumn_LeavesTheSortArrowInTheLabel()
    {
        await OpenAsync(Url);

        var label = HeaderCell("grid-narrow", 1).Locator("button.bit-dtg-htext");
        await label.ClickAsync();
        var arrow = await BoxAsync(label.Locator(".bit-dtg-sort-icon"));
        var box = await BoxAsync(label);

        Assert.IsTrue(arrow.X >= box.X - 0.5 && arrow.X + arrow.Width <= box.X + box.Width + 0.5, "The label clips its sort arrow.");
    }

    [TestMethod]
    [DataRow("grid-edges", ".bit-dtg-body > .bit-dtg-row", DisplayName = "The last row")]
    [DataRow("grid-edges-footer", ".bit-dtg-footer > .bit-dtg-row", DisplayName = "The footer")]
    public async Task Pager_TheLineOfTheRowAboveIt_IsThePagersOwn(string id, string row)
    {
        await OpenAsync(Url);

        var last = await BoxAsync(Grid(id).Locator(row).Last);
        var pager = await BoxAsync(Pagers(id));

        Assert.AreEqual(1, last.Y + last.Height - pager.Y, 0.1, "The line of the row and the one of the pager do not lie on each other.");

        // The overlap is the line's alone: the viewport scrolls no further for it.
        Assert.AreEqual(0, await Viewport(id).EvaluateAsync<double>("el => el.scrollHeight - el.clientHeight"));
    }

    [TestMethod]
    public async Task Frozen_TheEdgeOfAnEndPinnedColumn_IsOneLine()
    {
        await OpenAsync(Url);

        var lines = await Grid("grid-edges-frozen").EvaluateAsync<double[]>(FrozenEndLinesScript);

        // The header, the filter row, five rows and the footer.
        Assert.HasCount(8, lines);
        Assert.IsTrue(lines.All(line => line == 1), $"The edge of the pinned column is {string.Join(", ", lines)}px wide.");
    }

    [TestMethod]
    public async Task Pager_InAGridAsNarrowAsAPhone_KeepsToOneRow()
    {
        await OpenAsync(Url);

        var pager = Pagers("grid-phone");
        var info = await BoxAsync(pager.Locator(".bit-dtg-pager-info"));
        var buttons = await BoxAsync(pager.Locator(".bit-dtg-pager-buttons"));
        Assert.IsTrue(buttons.Y < info.Y + info.Height && info.X + info.Width <= buttons.X, "The pager wraps.");

        // The page is the part that gives way, for the eye alone.
        await Expect(pager.Locator(".bit-dtg-pager-current")).ToHaveTextAsync("Page 1 of 10");
        Assert.IsTrue((await BoxAsync(pager.Locator(".bit-dtg-pager-current"))).Width <= 1, "The page is shown.");
        Assert.IsTrue((await BoxAsync(Pagers("grid-edges").Locator(".bit-dtg-pager-current"))).Width > 40, "A wide pager does not show its page.");
    }

    // The columns are 200px wide together, so the pager alone gives the grid the width it shows all its parts at.
    [TestMethod]
    public async Task Pager_InAGridAsWideAsItsContent_KeepsToOneRowWithItsPage()
    {
        await OpenAsync(Url);

        var pager = Pagers("grid-shrink");
        var info = await BoxAsync(pager.Locator(".bit-dtg-pager-info"));
        var buttons = await BoxAsync(pager.Locator(".bit-dtg-pager-buttons"));
        Assert.IsTrue(buttons.Y < info.Y + info.Height && info.X + info.Width <= buttons.X, "The pager wraps.");
        Assert.IsTrue((await BoxAsync(pager.Locator(".bit-dtg-pager-current"))).Width > 40, "The pager does not show its page.");

        // The grid still takes its width from its content, and what the pager asks for takes no room of its own.
        var grid = await BoxAsync(Grid("grid-shrink"));
        var pagerBox = await BoxAsync(pager);
        Assert.IsTrue(grid.Width < (await BoxAsync(Page.Locator("#shrink-room"))).Width, "The grid fills its parent.");
        Assert.AreEqual(1, grid.Y + grid.Height - (pagerBox.Y + pagerBox.Height), 0.1, "There is room under the pager besides the border.");

        // Where there is less room than that, it gives way rather than push the grid out of its parent.
        var phone = await BoxAsync(Grid("grid-shrink-phone"));
        Assert.IsTrue(phone.Width <= 360.5, $"The grid is {phone.Width}px wide in a parent of 360px.");
    }

    [TestMethod]
    public async Task Pager_BeforeTheFirstPageIsIn_NamesNoCount()
    {
        await OpenAsync(Url);

        await Page.Locator("#btn-first-read").ClickAsync();
        var pager = Pagers("grid-first-read");
        await Expect(MessageRow("grid-first-read")).ToContainTextAsync("Loading");
        await Expect(pager.Locator(".bit-dtg-pager-info > span")).ToHaveTextAsync("");
        await Expect(pager.Locator(".bit-dtg-pager-current")).ToHaveTextAsync("");
        var before = await BoxAsync(pager);

        await Page.Locator("#btn-answer").ClickAsync();

        await Expect(pager.Locator(".bit-dtg-pager-info > span")).ToHaveTextAsync("1–10 of 95");
        await Expect(pager.Locator(".bit-dtg-pager-current")).ToHaveTextAsync("Page 1 of 10");
        Assert.AreEqual(before.Height, (await BoxAsync(pager)).Height, 0.5, "The pager grows as its first page comes in.");
    }

    // A point a few pixels into the corner of the grid's box is outside its rounding of 24px, so nothing of it is there.
    // WebKit draws the rows clipped to the corner as well, but still finds them there by the point.
    [TestMethod]
    public async Task Corners_TheRowsOfAGridWithoutAPager_KeepInsideItsRoundedBottomCorners()
    {
        const string id = "grid-corners";
        await OpenAsync(Url);

        await Expect(Viewport(id)).ToHaveCSSAsync("border-bottom-left-radius", "24px");
        await Expect(Viewport(id)).ToHaveCSSAsync("border-bottom-right-radius", "24px");
        await Expect(Viewport("grid-edges")).ToHaveCSSAsync("border-bottom-left-radius", "0px");

        if (IsWebKit) return;

        await Grid(id).ScrollIntoViewIfNeededAsync();
        var inside = await Grid(id).EvaluateAsync<bool[]>(
            """
            el => {
                const rect = el.getBoundingClientRect();
                return [rect.left + 4, rect.right - 4].map(x => el.contains(document.elementFromPoint(x, rect.bottom - 4)));
            }
            """);

        CollectionAssert.AreEqual(new[] { false, false }, inside, "A part of the grid is drawn over its rounded corners.");
    }

    // The header is the first thing drawn in a grid with no toolbar, or with an empty one, which takes no room.
    [TestMethod]
    [DataRow("grid-corners", DisplayName = "No toolbar")]
    [DataRow("grid-corners-empty-toolbar", DisplayName = "An empty toolbar")]
    public async Task Corners_TheHeaderOfAGridWithNothingAboveIt_KeepsInsideItsRoundedTopCorners(string id)
    {
        await OpenAsync(Url);

        await Expect(Viewport(id)).ToHaveCSSAsync("border-top-left-radius", "24px");
        await Expect(Viewport(id)).ToHaveCSSAsync("border-top-right-radius", "24px");

        if (IsWebKit) return;

        await Grid(id).ScrollIntoViewIfNeededAsync();
        var inside = await Grid(id).EvaluateAsync<bool[]>(
            """
            el => {
                const rect = el.getBoundingClientRect();
                return [rect.left + 4, rect.right - 4].map(x => el.contains(document.elementFromPoint(x, rect.top + 4)));
            }
            """);

        CollectionAssert.AreEqual(new[] { false, false }, inside, "A part of the grid is drawn over its rounded corners.");
    }

    [TestMethod]
    [DataRow("grid-corners-toolbar", DisplayName = "A toolbar")]
    [DataRow("grid-corners-pager", DisplayName = "A pager")]
    public async Task Corners_TheHeaderUnderAnotherPartOfTheGrid_IsSquare(string id)
    {
        await OpenAsync(Url);

        await Expect(Viewport(id)).ToHaveCSSAsync("border-top-left-radius", "0px");
        await Expect(Viewport(id)).ToHaveCSSAsync("border-top-right-radius", "0px");
    }
}
