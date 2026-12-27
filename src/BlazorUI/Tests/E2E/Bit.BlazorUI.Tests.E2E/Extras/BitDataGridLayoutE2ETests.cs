namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// Where BitDataGrid's parts line up (#15995): an aligned title stands over its values whether or not the column is
/// sorted, one line parts the last row from the pager and a pinned band from its neighbour, the pager keeps to one row
/// in a grid as narrow as a phone and names no count before it knows one, the rows and the
/// header keep inside the corners (#15974), and the messages of a grid stay in the middle of what is in view of it (#15966).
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

    // How far the middle of what a message row holds is from the middle of the visible part of its viewport.
    private const string MessageOffsetScript =
        """
        el => {
            const viewport = el.closest('.bit-dtg-viewport');
            const rects = [...el.firstElementChild.children].map(child => child.getBoundingClientRect());
            const middle = (Math.min(...rects.map(r => r.left)) + Math.max(...rects.map(r => r.right))) / 2;
            return Math.abs(middle - (viewport.getBoundingClientRect().left + viewport.clientLeft + viewport.clientWidth / 2));
        }
        """;

    private Task ExpectMessageInTheMiddleAsync(string id, string message)
        => UntilAsync(async () => await MessageRow(id).EvaluateAsync<double>(MessageOffsetScript) < 1.5, message);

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

    // With the range of tens and of thousands of rows, and with the 40px controls of Material as with the 32px ones (#16036).
    // The font is pinned, for the engines fall back to ones of different widths.
    private Task SetPagerAsync(string id, int width, int control = 32)
        => Grid(id).EvaluateAsync(
            "(el, [width, size]) => el.parentElement.style.cssText = `width: ${width}px; --bit-siz-ctrl-md: ${size}px; --bit-DataGrid-font-family: Arial, sans-serif`",
            new[] { width, control });

    [TestMethod]
    [DataRow("grid-phone", 32, "11–20 of 95", DisplayName = "Tens of rows")]
    [DataRow("grid-phone", 40, "11–20 of 95", DisplayName = "Tens of rows, large controls")]
    [DataRow("grid-phone-many", 32, "1221–1230 of 1234", DisplayName = "Thousands of rows")]
    [DataRow("grid-phone-many", 40, "1221–1230 of 1234", DisplayName = "Thousands of rows, large controls")]
    public async Task Pager_AtAnyWidth_KeepsToOneRowAndItsPageSize(string id, int control, string range)
    {
        await OpenAsync(Url);

        var pager = Pagers(id);
        await SetPagerAsync(id, 700, control);
        if (id == "grid-phone")
        {
            await pager.GetByRole(AriaRole.Button, new() { Name = "Next page" }).ClickAsync();
        }
        else
        {
            await pager.GetByRole(AriaRole.Button, new() { Name = "Last page" }).ClickAsync();
            await pager.GetByRole(AriaRole.Button, new() { Name = "Previous page" }).ClickAsync();
        }
        await Expect(pager.Locator(".bit-dtg-pager-info > span")).ToHaveTextAsync(range);

        foreach (var width in new[] { 288, 328, 343, 358, 379, 398, 420, 440, 458, 480, 497, 499, 515, 530, 545, 560, 580, 600, 700 })
        {
            await SetPagerAsync(id, width, control);

            var info = await BoxAsync(pager.Locator(".bit-dtg-pager-info"));
            var buttons = await BoxAsync(pager.Locator(".bit-dtg-pager-buttons"));
            Assert.IsTrue(buttons.Y < info.Y + info.Height && info.X + info.Width <= buttons.X, $"The pager wraps at {width}px.");
            Assert.IsTrue((await BoxAsync(pager.Locator("select.bit-dtg-page-size"))).Width >= 56, $"The page size is cut at {width}px.");
            Assert.IsTrue(await pager.EvaluateAsync<bool>(
                "el => [el, ...el.querySelectorAll('.bit-dtg-pager-info, .bit-dtg-pager-info > span, .bit-dtg-pager-buttons')].every(e => e.scrollWidth <= e.clientWidth + 1 || !e.clientWidth)"),
                $"A part of the pager runs out of its room at {width}px.");

            // The narrowest of phones gives the longest range a second line.
            if (width >= 328) Assert.AreEqual(control + 17, (await BoxAsync(pager)).Height, 0.5, $"The pager is not one row high at {width}px.");
        }
    }

    [TestMethod]
    [DataRow(32)]
    [DataRow(40)]
    public async Task Pager_AsItNarrows_GivesUpThePageAndThenTheFirstAndLastPageButtons(int control)
    {
        await OpenAsync(Url);

        const string id = "grid-phone-many";
        var pager = Pagers(id);
        await SetPagerAsync(id, 700, control);

        // What is shown at each width, as the number of its parts beside the previous and the next page.
        var shown = await pager.EvaluateAsync<int[]>(
            """
            el => {
                const page = el.querySelector('.bit-dtg-pager-current');
                const ends = [...el.querySelectorAll('.bit-dtg-pager-btn:is(:first-child, :last-child)')];
                const steps = [];
                for (let width = 700; width >= 288; width -= 4) {
                    el.closest('.bit-dtg').parentElement.style.width = `${width}px`;
                    steps.push((page.offsetWidth > 1 ? 1 : 0) + ends.filter(end => end.offsetWidth > 0).length);
                }
                return steps;
            }
            """);

        Assert.AreEqual("3,2,0", string.Join(",", shown.Distinct()), "The page does not go first, and the two buttons after it.");

        // The two buttons that are left reach every page.
        await pager.GetByRole(AriaRole.Button, new() { Name = "Next page" }).ClickAsync();
        await Expect(pager.Locator(".bit-dtg-pager-info > span")).ToHaveTextAsync("11–20 of 1234");
        await pager.GetByRole(AriaRole.Button, new() { Name = "Previous page" }).ClickAsync();
        await Expect(pager.Locator(".bit-dtg-pager-info > span")).ToHaveTextAsync("1–10 of 1234");
    }

    [TestMethod]
    public async Task Pager_AButtonWithTheFocus_StaysAsThePagerNarrows()
    {
        await OpenAsync(Url);

        const string id = "grid-phone-many";
        var last = Pagers(id).Locator("button[aria-label='Last page']");
        await SetPagerAsync(id, 700);
        await last.FocusAsync();

        await SetPagerAsync(id, 288);
        await NextFramesAsync();
        await Expect(last).ToBeFocusedAsync();
        await Expect(last).ToBeVisibleAsync();
        await Expect(Pagers(id).Locator("button[aria-label='First page']")).ToBeHiddenAsync();

        await Pagers(id).Locator("button[aria-label='Next page']").FocusAsync();
        await Expect(last).ToBeHiddenAsync();
    }

    // The columns are 200px wide together, so the pager alone gives the grid the width it shows all its parts at, whatever
    // padding it has.
    [TestMethod]
    [DataRow(null)]
    [DataRow("8px 48px")]
    public async Task Pager_InAGridAsWideAsItsContent_KeepsToOneRowWithItsPage(string? padding)
    {
        await OpenAsync(Url);

        var pager = Pagers("grid-shrink");
        if (padding is not null) await pager.EvaluateAsync("(el, padding) => el.style.padding = padding", padding);
        var info = await BoxAsync(pager.Locator(".bit-dtg-pager-info"));
        var buttons = await BoxAsync(pager.Locator(".bit-dtg-pager-buttons"));
        Assert.IsTrue(buttons.Y < info.Y + info.Height && info.X + info.Width <= buttons.X, "The pager wraps.");
        Assert.IsTrue((await BoxAsync(pager.Locator(".bit-dtg-pager-current"))).Width > 40, "The pager does not show its page.");
        await Expect(pager.GetByRole(AriaRole.Button)).ToHaveCountAsync(4);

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

    // How far each line of the value of a cell is from the left and the right edge of the room the cell gives it.
    private const string LineOffsetsScript =
        """
        el => {
            const cell = el.closest('.bit-dtg-cell');
            const style = getComputedStyle(cell);
            const box = cell.getBoundingClientRect();
            const left = box.left + parseFloat(style.borderLeftWidth) + parseFloat(style.paddingLeft);
            const right = box.right - parseFloat(style.borderRightWidth) - parseFloat(style.paddingRight);
            const range = document.createRange();
            range.selectNodeContents(el);
            // A line read in the other direction is drawn in several pieces.
            const lines = [];
            for (const rect of range.getClientRects()) {
                const line = lines.find(l => Math.abs(l.top - rect.top) < rect.height / 2);
                if (line) {
                    line.left = Math.min(line.left, rect.left);
                    line.right = Math.max(line.right, rect.right);
                } else {
                    lines.push({ top: rect.top, left: rect.left, right: rect.right });
                }
            }
            return lines.map(line => [line.left - left, right - line.right]);
        }
        """;

    // Where the first and the last character of the value of a cell are drawn.
    private const string FirstAndLastCharacterScript =
        """
        el => {
            const text = document.createTreeWalker(el, NodeFilter.SHOW_TEXT).nextNode();
            return [0, text.length - 1].map(index => {
                const range = document.createRange();
                range.setStart(text, index);
                range.setEnd(text, index + 1);
                return range.getBoundingClientRect().left;
            });
        }
        """;

    private ILocator Value(string id, int row, int ariaColIndex) => Cell(id, row, ariaColIndex).Locator(".bit-dtg-cell-text");

    // A value longer than its column is cut at its own end, whichever way the grid reads and the column is aligned (#15972).
    [TestMethod]
    [DataRow("grid-dir-rtl", DisplayName = "Right to left")]
    [DataRow("grid-dir-inherited", DisplayName = "Right to left by the page")]
    [DataRow("grid-dir-ltr", DisplayName = "Left to right")]
    public async Task Value_LongerThanItsColumn_KeepsItsBeginning(string id)
    {
        await OpenAsync(Url);

        foreach (var column in new[] { 1, 2 })
        {
            var ltr = (await Value(id, 0, column).EvaluateAsync<double[][]>(LineOffsetsScript)).Single();
            Assert.AreEqual(0, ltr[0], 1, $"The beginning of the left-to-right value of column {column} is cut.");
            Assert.IsTrue(ltr[1] < -1, $"The left-to-right value of column {column} is not longer than its column.");

            var rtl = (await Value(id, 2, column).EvaluateAsync<double[][]>(LineOffsetsScript)).Single();
            Assert.AreEqual(0, rtl[1], 1, $"The beginning of the right-to-left value of column {column} is cut.");
            Assert.IsTrue(rtl[0] < -1, $"The right-to-left value of column {column} is not longer than its column.");
        }
    }

    // A value lines up with its column, not with the direction it reads in, on one line and on several.
    [TestMethod]
    [DataRow("grid-dir-rtl", true, DisplayName = "Right to left")]
    [DataRow("grid-dir-inherited", true, DisplayName = "Right to left by the page")]
    [DataRow("grid-dir-ltr", false, DisplayName = "Left to right")]
    public async Task Value_ReadingInItsOwnDirection_LinesUpWithItsColumn(string id, bool rtl)
    {
        await OpenAsync(Url);

        foreach (var (column, wrapped, atTheRight) in new[] { (1, false, rtl), (2, false, !rtl), (3, true, rtl), (4, true, !rtl) })
        {
            // The long values (rows 0 and 2) fill a column that does not wrap them.
            foreach (var row in wrapped ? new[] { 0, 1, 2, 3 } : [1, 3])
            {
                var lines = await Value(id, row, column).EvaluateAsync<double[][]>(LineOffsetsScript);
                Assert.AreEqual(row is 0 or 2, lines.Length > 1, $"Row {row} of column {column} takes {lines.Length} line(s).");

                foreach (var line in lines)
                {
                    Assert.AreEqual(0, line[atTheRight ? 1 : 0], 1, $"Row {row} of column {column} does not line up with its column.");
                }
            }
        }
    }

    [TestMethod]
    [DataRow("grid-dir-rtl", DisplayName = "Right to left")]
    [DataRow("grid-dir-inherited", DisplayName = "Right to left by the page")]
    [DataRow("grid-dir-ltr", DisplayName = "Left to right")]
    public async Task Value_EndingWithASign_KeepsItAtItsOwnEnd(string id)
    {
        await OpenAsync(Url);

        var ltr = await Value(id, 1, 1).EvaluateAsync<double[]>(FirstAndLastCharacterScript);
        Assert.IsTrue(ltr[1] > ltr[0], "The left-to-right value reads with its sign first.");

        var rtl = await Value(id, 3, 1).EvaluateAsync<double[]>(FirstAndLastCharacterScript);
        Assert.IsTrue(rtl[1] < rtl[0], "The right-to-left value reads with its sign first.");
    }

    // The direction an app names for the cells of a column wins over the one the letters of a value agree on, and the value
    // still lines up with its column.
    [TestMethod]
    public async Task Value_OfACellNamingADirection_ReadsInIt()
    {
        await OpenAsync(Url);

        foreach (var row in new[] { 0, 1 })
        {
            var own = await Value("grid-dir-named", row, 1).EvaluateAsync<double[]>(FirstAndLastCharacterScript);
            Assert.IsTrue(own[1] < own[0], $"The value of row {row} does not read right to left in a right-to-left grid.");

            var named = await Value("grid-dir-named", row, 2).EvaluateAsync<double[]>(FirstAndLastCharacterScript);
            Assert.IsTrue(named[1] > named[0], $"The value of row {row} does not read in the direction its cell names.");

            var line = (await Value("grid-dir-named", row, 2).EvaluateAsync<double[][]>(LineOffsetsScript)).Single();
            Assert.AreEqual(0, line[1], 1, $"The value of row {row} does not line up with its column.");
        }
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

    // The message row spans every column, so a message centered in the row is off the screen of a phone (#15966).
    [TestMethod]
    [DataRow("grid-msg-loading", 1, DisplayName = "Loading")]
    [DataRow("grid-msg-empty", 1, DisplayName = "Empty")]
    [DataRow("grid-msg-rtl", -1, DisplayName = "Empty, right to left")]
    [DataRow("grid-msg-error", 1, DisplayName = "A failed read and its Retry button")]
    public async Task Message_InAGridWiderThanItsRoom_StaysInTheMiddleOfWhatIsInView(string id, int scrollSign)
    {
        await OpenAsync(Url);
        if (id == "grid-msg-error")
        {
            await Page.Locator("#btn-failed-read").ClickAsync();
            await Expect(MessageRow(id).Locator("button.bit-dtg-retry")).ToHaveTextAsync("Retry");
        }

        Assert.IsTrue(await Viewport(id).EvaluateAsync<bool>("el => el.scrollWidth > el.clientWidth * 2"), "The grid does not scroll sideways.");
        await ExpectMessageInTheMiddleAsync(id, "The message is not in the middle of the visible part of the grid.");

        await Viewport(id).EvaluateAsync("(el, sign) => el.scrollLeft = sign * 200", scrollSign);
        await ExpectMessageInTheMiddleAsync(id, "The message scrolled away with the columns.");

        await Viewport(id).EvaluateAsync("(el, sign) => el.scrollLeft = sign * el.scrollWidth", scrollSign);
        await ExpectMessageInTheMiddleAsync(id, "The message scrolled away with the last columns.");

        await Page.Locator("#messages-room").EvaluateAsync("el => el.style.width = '300px'");
        await ExpectMessageInTheMiddleAsync(id, "The message did not follow the width of the grid.");
    }

    // Blazor rewrites the style attribute the measures are published in, with nothing changing size.
    [TestMethod]
    public async Task Message_AfterTheViewportIsRestyled_StaysInTheMiddleOfWhatIsInView()
    {
        const string id = "grid-msg-restyled";
        const string headerHeight = "el => el.style.getPropertyValue('--bit-dtg-head-h')";
        await OpenAsync(Url);
        await ExpectMessageInTheMiddleAsync(id, "The message is not in the middle of the visible part of the grid.");
        var height = await Viewport(id).EvaluateAsync<string>(headerHeight);
        Assert.AreNotEqual("", height);

        await Page.Locator("#btn-restyle").ClickAsync();
        await Expect(Viewport(id)).ToHaveCSSAsync("background-color", "rgb(1, 2, 3)");

        await ExpectMessageInTheMiddleAsync(id, "The message left the middle once the viewport was restyled.");
        Assert.AreEqual(height, await Viewport(id).EvaluateAsync<string>(headerHeight), "The measured height of the header is lost.");
    }

    [TestMethod]
    public async Task Message_AnEllipsizedTemplate_ShrinksToTheRoom()
    {
        await OpenAsync(Url);

        Assert.IsTrue(await Page.Locator("#ellipsis-template").EvaluateAsync<bool>("el => el.scrollWidth > el.clientWidth"), "The text is not ellipsized.");
        Assert.IsTrue(await Viewport("grid-msg-ellipsis").EvaluateAsync<bool>("el => el.scrollWidth <= el.clientWidth"), "The template makes the grid scroll sideways.");
        Assert.IsTrue(await MessageRow("grid-msg-ellipsis").Locator("> .bit-dtg-empty").EvaluateAsync<bool>("el => el.scrollWidth <= el.clientWidth"), "The template makes the message scroll sideways.");
    }

    // What a template cannot lay out in the room is scrolled to in the message, rather than cut off.
    [TestMethod]
    public async Task Message_ATemplateWiderThanTheRoom_IsScrolledToItsEnd()
    {
        const string id = "grid-msg-template";
        await OpenAsync(Url);

        var viewport = await BoxAsync(Viewport(id));
        var template = Page.Locator("#wide-template");
        await UntilAsync(async () => (await BoxAsync(template)).X >= viewport.X, "The start of the template is out of reach.");

        await MessageRow(id).Locator("> .bit-dtg-empty").EvaluateAsync("el => el.scrollLeft = el.scrollWidth");
        await UntilAsync(async () =>
        {
            var box = await BoxAsync(template);
            return box.X + box.Width <= viewport.X + viewport.Width;
        }, "The end of the template is out of reach.");
    }
}
