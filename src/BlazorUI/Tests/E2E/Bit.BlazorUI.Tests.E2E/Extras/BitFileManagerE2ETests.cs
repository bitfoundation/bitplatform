using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitFileManager (BL-56 stage 2) on /e2e/filemanager, in every engine: the rows under their column headers, folders first
/// and with the folder glyph drawn; opening a folder by a double click and by Enter, the path, Up by Backspace, and Back and
/// Forward by Alt+Left and Alt+Right, which leave the browser's history alone; the selection by the pointer, the checkboxes
/// and the keys, which take nothing from the page (Space scrolls nothing, Ctrl+A selects no text); the toolbar and the
/// header row as one tab stop each; sorting by a header; a folder of 10,000 files drawn by the rows in view; the empty and
/// error states; a file manager read right to left and one too narrow for every column; and axe over each.
/// </summary>
[TestClass]
[E2ERetry]
public class BitFileManagerE2ETests : E2ETestBase
{
    private const string Url = "/e2e/filemanager";

    private ILocator Rows(string id) => Page.Locator($"#{id} .bit-flm-row");

    private ILocator Row(string id, string name) =>
        Rows(id).Filter(new() { Has = Page.Locator(".bit-flm-nam", new() { HasTextRegex = new Regex($"^{Regex.Escape(name)}$") }) });

    private ILocator Names(string id) => Page.Locator($"#{id} .bit-flm-row .bit-flm-nam");

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) =>
        await locator.BoundingBoxAsync() ?? throw new AssertFailedException("The element has no box.");

    [TestMethod]
    public async Task TheRowsLineUpUnderTheirHeaders_FoldersFirst_WithTheFolderGlyphDrawn()
    {
        await OpenAsync(Url);

        await Expect(Names("flm-basic")).ToHaveTextAsync(["Documents", "Pictures", "budget.xlsx", "readme.md"]);
        await Expect(Page.Locator("#flm-basic [role=grid]")).ToHaveAttributeAsync("aria-rowcount", "5");
        await Expect(Page.Locator("#flm-basic .bit-flm-sts")).ToHaveTextAsync("4 items");

        // Each cell starts under its header, and the sizes end under theirs.
        var row = Row("flm-basic", "readme.md");
        foreach (var column in new[] { "cnm", "cmd", "cty" })
        {
            var header = await BoxAsync(Page.Locator($"#flm-basic .bit-flm-hdr .bit-flm-{column}"));
            var cell = await BoxAsync(row.Locator($".bit-flm-{column}"));
            Assert.AreEqual(header.X, cell.X, 1, $"The {column} column.");
        }

        var sizeHeader = await BoxAsync(Page.Locator("#flm-basic .bit-flm-hdr .bit-flm-csz"));
        var sizeCell = await BoxAsync(row.Locator(".bit-flm-csz"));
        Assert.AreEqual(sizeHeader.X + sizeHeader.Width, sizeCell.X + sizeCell.Width, 1);
        await Expect(row.Locator(".bit-flm-csz")).ToHaveTextAsync("100 bytes");
        await Expect(row.Locator(".bit-flm-cty")).ToHaveTextAsync("Text document");

        // The folder's glyph is the Extras' own, drawn from its font.
        var folder = Row("flm-basic", "Documents").Locator(".bit-flm-ico");
        StringAssert.Contains(await folder.EvaluateAsync<string>("e => getComputedStyle(e).fontFamily"), "Fabric MDL2 bit BlazorUI Extras");
        Assert.AreEqual("\"\uF0A9\"", await folder.EvaluateAsync<string>("e => getComputedStyle(e, '::before').content"));
        Assert.IsGreaterThan(8, (await BoxAsync(folder)).Width);

        // So are a file's, which then need no Bit.BlazorUI.Icons: its font holds each of them.
        var file = row.Locator(".bit-flm-ico");
        StringAssert.Contains(await file.EvaluateAsync<string>("e => getComputedStyle(e).fontFamily"), "Fabric MDL2 bit BlazorUI Extras");
        Assert.AreEqual("\"\uF029\"", await file.EvaluateAsync<string>("e => getComputedStyle(e, '::before').content"));
        Assert.IsGreaterThan(8, (await BoxAsync(file)).Width);
    }

    [TestMethod]
    public async Task ForcedColors_TheFocusedRowIsOutlinedOnItsHighlight()
    {
        if (IsWebKit) Assert.Inconclusive("WebKit has no forced colors.");

        await OpenAsync(Url);
        await Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });

        // The list is come to with the keyboard: Firefox carries :focus-visible from the focus before, which a click has none of.
        await Page.Locator("#flm-basic .bit-flm-hdr .bit-flm-chk").FocusAsync();
        await Page.Keyboard.PressAsync("Tab");
        await Expect(Row("flm-basic", "Documents")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowDown");
        var row = Row("flm-basic", "Pictures");
        await Expect(row).ToBeFocusedAsync();
        await Expect(row).ToHaveAttributeAsync("aria-selected", "true");

        // HighlightText, as its text is, and not the fill it is drawn on.
        var colors = await row.EvaluateAsync<string[]>("e => { const s = getComputedStyle(e); return [s.outlineStyle, s.outlineColor, s.color, s.backgroundColor]; }");
        Assert.AreEqual("solid", colors[0]);
        Assert.AreEqual(colors[2], colors[1]);
        Assert.AreNotEqual(colors[3], colors[1]);
    }

    [TestMethod]
    public async Task ADoubleClickOpensAFolder_AndAStepOfThePathGoesBackToItsFolder()
    {
        await OpenAsync(Url);

        await Row("flm-basic", "Documents").DblClickAsync();

        await Expect(Names("flm-basic")).ToHaveTextAsync(["Reports", "notes.txt", "report2.pdf", "report10.pdf"]);
        await Expect(Page.Locator("#flm-folder")).Not.ToHaveTextAsync("root");
        await Expect(Row("flm-basic", "Reports")).ToBeFocusedAsync();
        await Expect(Page.Locator("#flm-basic .bit-flm-liv")).ToHaveTextAsync(new Regex("^Documents, 4 items"));
        await Expect(Page.Locator("#flm-basic .bit-flm-adr")).ToContainTextAsync("Documents");

        await Page.Locator("#flm-basic .bit-flm-adr").GetByRole(AriaRole.Button, new() { Name = "Files" }).ClickAsync();

        await Expect(Page.Locator("#flm-folder")).ToHaveTextAsync("root");
        await Expect(Row("flm-basic", "Documents")).ToHaveAttributeAsync("tabindex", "0");
    }

    [TestMethod]
    public async Task TheKeysMoveTheSelection_AndTakeNothingFromThePage()
    {
        await OpenAsync(Url);

        await Row("flm-basic", "Documents").ClickAsync();
        await Expect(Page.Locator("#flm-selected")).ToHaveTextAsync("1");

        var scrolled = await Page.EvaluateAsync<double>("() => document.scrollingElement.scrollTop");

        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Row("flm-basic", "Pictures")).ToBeFocusedAsync();
        await Expect(Row("flm-basic", "Pictures")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Row("flm-basic", "Documents")).ToHaveAttributeAsync("aria-selected", "false");

        await Page.Keyboard.PressAsync("Shift+ArrowDown");
        await Page.Keyboard.PressAsync("Shift+ArrowDown");
        await Expect(Page.Locator("#flm-selected")).ToHaveTextAsync("3");
        await Expect(Row("flm-basic", "readme.md")).ToBeFocusedAsync();

        // Ctrl+A selects every item, and none of the page's text.
        await Page.Keyboard.PressAsync("Control+a");
        await Expect(Page.Locator("#flm-selected")).ToHaveTextAsync("4");
        Assert.AreEqual("", await Page.EvaluateAsync<string>("() => String(window.getSelection())"));

        await Page.Keyboard.PressAsync("Escape");
        await Expect(Page.Locator("#flm-selected")).ToHaveTextAsync("0");

        // Ctrl moves the focus alone, and Space selects where it went - scrolling nothing.
        await Page.Keyboard.PressAsync("Control+ArrowUp");
        await Expect(Row("flm-basic", "budget.xlsx")).ToBeFocusedAsync();
        await Expect(Page.Locator("#flm-selected")).ToHaveTextAsync("0");
        await Page.Keyboard.PressAsync(" ");
        await Expect(Row("flm-basic", "budget.xlsx")).ToHaveAttributeAsync("aria-selected", "true");
        Assert.AreEqual(scrolled, await Page.EvaluateAsync<double>("() => document.scrollingElement.scrollTop"), 1);

        // Typing jumps to a name, and Enter opens the file.
        await Page.Keyboard.PressAsync("r");
        await Expect(Row("flm-basic", "readme.md")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Page.Locator("#flm-opened")).ToHaveTextAsync("readme.md");
    }

    [TestMethod]
    public async Task EnterBackspaceAndTheAltArrowsGoAlongTheFolders_LeavingTheBrowsersHistoryAlone()
    {
        await OpenAsync(Url);
        var url = Page.Url;

        await Row("flm-basic", "Documents").ClickAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Row("flm-basic", "Reports")).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Backspace");
        await Expect(Row("flm-basic", "Documents")).ToBeFocusedAsync();
        await Expect(Page.Locator("#flm-folder")).ToHaveTextAsync("root");

        await Page.Keyboard.PressAsync("Alt+ArrowLeft");
        await Expect(Names("flm-basic").First).ToHaveTextAsync("Reports");
        await Expect(Row("flm-basic", "Reports")).ToBeFocusedAsync();

        // Forward to the root, with the folder come from current; the focus never leaves the list on the way.
        await Page.Keyboard.PressAsync("Alt+ArrowRight");
        await Expect(Page.Locator("#flm-folder")).ToHaveTextAsync("root");
        await Expect(Row("flm-basic", "Documents")).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Alt+ArrowLeft");
        await Expect(Page.Locator("#flm-folder")).Not.ToHaveTextAsync("root");
        await Expect(Row("flm-basic", "Reports")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Alt+ArrowUp");
        await Expect(Page.Locator("#flm-folder")).ToHaveTextAsync("root");

        Assert.AreEqual(url, Page.Url, "The browser went nowhere.");
        await Expect(Page.Locator("#flm-basic .bit-flm-bck")).Not.ToHaveAttributeAsync("aria-disabled", "true");
    }

    [TestMethod]
    public async Task TheToolbarAndTheHeaderAreOneTabStopEach_TheArrowsMovingBetweenTheirButtons()
    {
        await OpenAsync(Url);
        await Expect(Names("flm-basic")).ToHaveCountAsync(4);

        var back = Page.Locator("#flm-basic .bit-flm-bck");
        await back.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(Page.Locator("#flm-basic .bit-flm-fwd")).ToBeFocusedAsync();
        await Expect(Page.Locator("#flm-basic .bit-flm-fwd")).ToHaveAttributeAsync("tabindex", "0");
        await Expect(back).ToHaveAttributeAsync("tabindex", "-1");
        await Page.Keyboard.PressAsync("End");
        await Expect(Page.Locator("#flm-basic .bit-flm-rfb")).ToBeFocusedAsync();

        // Tab leaves the toolbar for the path, not for its next button.
        await Page.Keyboard.PressAsync("Tab");
        await Expect(Page.Locator("#flm-basic .bit-flm-tbr button:focus")).ToHaveCountAsync(0);

        var name = Page.Locator("#flm-basic .bit-flm-hdr .bit-flm-cnm button");
        await name.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(Page.Locator("#flm-basic .bit-flm-hdr .bit-flm-cmd button")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Page.Locator("#flm-basic .bit-flm-hdr .bit-flm-cmd")).ToHaveAttributeAsync("aria-sort", "ascending");
    }

    [TestMethod]
    public async Task AHeaderSortsByItsColumn_AndTurnsAroundOnASecondClick()
    {
        await OpenAsync(Url);

        var size = Page.Locator("#flm-basic .bit-flm-hdr .bit-flm-csz button");
        await size.ClickAsync();
        await Expect(Names("flm-basic")).ToHaveTextAsync(["Documents", "Pictures", "readme.md", "budget.xlsx"]);
        await Expect(Page.Locator("#flm-basic .bit-flm-hdr .bit-flm-csz")).ToHaveAttributeAsync("aria-sort", "ascending");

        await size.ClickAsync();
        await Expect(Names("flm-basic")).ToHaveTextAsync(["Documents", "Pictures", "budget.xlsx", "readme.md"]);
        await Expect(Page.Locator("#flm-basic .bit-flm-hdr .bit-flm-csz")).ToHaveAttributeAsync("aria-sort", "descending");
        await Expect(Page.Locator("#flm-basic .bit-flm-hdr .bit-flm-cnm")).Not.ToHaveAttributeAsync("aria-sort", new Regex("."));
    }

    [TestMethod]
    public async Task ACheckboxAddsItsRowToTheSelection_AndEveryTargetIsLargeEnough()
    {
        await OpenAsync(Url);

        await Row("flm-basic", "readme.md").HoverAsync();
        await Row("flm-basic", "readme.md").Locator(".bit-flm-chk").ClickAsync();
        await Row("flm-basic", "budget.xlsx").HoverAsync();
        await Row("flm-basic", "budget.xlsx").Locator(".bit-flm-chk").ClickAsync();

        await Expect(Page.Locator("#flm-selected")).ToHaveTextAsync("2");
        await Expect(Page.Locator("#flm-basic .bit-flm-hdr .bit-flm-chk")).ToHaveAttributeAsync("aria-checked", "mixed");
        await Expect(Page.Locator("#flm-basic .bit-flm-sts")).ToHaveTextAsync("4 items, 2 selected (20 KB)");

        // WCAG 2.5.8: every target is at least 24 by 24.
        var targets = Page.Locator("#flm-basic .bit-flm-tbr button, #flm-basic .bit-flm-chk, #flm-basic .bit-flm-srt");
        for (var i = 0; i < await targets.CountAsync(); i++)
        {
            var box = await BoxAsync(targets.Nth(i));
            Assert.IsTrue(box.Width >= 24 && box.Height >= 24, $"Target {i} is {box.Width} by {box.Height}.");
        }
    }

    [TestMethod]
    public async Task AFolderOfTenThousandFilesDrawsTheRowsInView_AndEndGoesToTheLast()
    {
        await OpenAsync(Url);

        var grid = Page.Locator("#flm-large [role=grid]");
        await Expect(grid).ToHaveAttributeAsync("aria-rowcount", "10001");
        await Expect(Page.Locator("#flm-large .bit-flm-sts")).ToHaveTextAsync("10000 items");
        Assert.IsLessThan(150, await Rows("flm-large").CountAsync());

        await Row("flm-large", "log-00001.txt").ClickAsync();
        await Page.Keyboard.PressAsync("End");

        var last = Row("flm-large", "log-10000.txt");
        await Expect(last).ToBeFocusedAsync();
        await Expect(last).ToHaveAttributeAsync("aria-rowindex", "10001");
        await Expect(last).ToHaveAttributeAsync("aria-selected", "true");

        var list = await BoxAsync(grid);
        var row = await BoxAsync(last);
        Assert.IsTrue(row.Y >= list.Y - 1 && row.Y + row.Height <= list.Y + list.Height + 1, "The last row is in view.");
    }

    [TestMethod]
    public async Task AnEmptyFolderSaysSo_AndAFailedListingShowsWhyWithRetry()
    {
        await OpenAsync(Url);

        await Expect(Page.Locator("#flm-empty .bit-flm-emp")).ToBeVisibleAsync();
        await Expect(Page.Locator("#flm-empty .bit-flm-emp")).Not.ToBeEmptyAsync();
        await Expect(Page.Locator("#flm-empty [role=grid]")).ToHaveCountAsync(0);

        await Expect(Names("flm-failing")).ToHaveTextAsync(["remote.txt"]);
        await Page.Locator("#flm-fail").ClickAsync();
        await Page.Locator("#flm-failing .bit-flm-rfb").ClickAsync();

        await Expect(Page.Locator("#flm-failing .bit-flm-erm")).ToHaveTextAsync("The storage can't be reached right now.");
        await Expect(Page.Locator("#flm-failing [role=grid]")).ToHaveCountAsync(0);

        await Page.Locator("#flm-fail").ClickAsync();
        await Page.Locator("#flm-failing .bit-flm-rty").ClickAsync();
        await Expect(Names("flm-failing")).ToHaveTextAsync(["remote.txt"]);
    }

    [TestMethod]
    public async Task ReadRightToLeft_TheColumnsRunFromTheRight_AndBackPointsRight()
    {
        await OpenAsync(Url);

        var row = Row("flm-rtl", "readme.md");
        var name = await BoxAsync(row.Locator(".bit-flm-cnm"));
        var size = await BoxAsync(row.Locator(".bit-flm-csz"));
        Assert.IsGreaterThan(size.X, name.X, "The name is on the right of the size.");

        var transform = await Page.Locator("#flm-rtl .bit-flm-bck .bit-flm-fli").EvaluateAsync<string>("e => getComputedStyle(e).transform");
        StringAssert.StartsWith(transform, "matrix(-1, 0, 0, 1");
        Assert.AreEqual("none", await Page.Locator("#flm-basic .bit-flm-bck .bit-flm-fli").EvaluateAsync<string>("e => getComputedStyle(e).transform"));
    }

    [TestMethod]
    public async Task TooNarrowForEveryColumn_TheDateAndTheTypeGo()
    {
        await OpenAsync(Url);

        var row = Row("flm-narrow", "readme.md");
        await Expect(row.Locator(".bit-flm-cnm")).ToBeVisibleAsync();
        await Expect(row.Locator(".bit-flm-csz")).ToBeVisibleAsync();
        await Expect(row.Locator(".bit-flm-cmd")).ToBeHiddenAsync();
        await Expect(row.Locator(".bit-flm-cty")).ToBeHiddenAsync();
        await Expect(Page.Locator("#flm-narrow .bit-flm-hdr .bit-flm-cmd")).ToBeHiddenAsync();

        var name = await BoxAsync(row.Locator(".bit-flm-cnm"));
        Assert.IsGreaterThan(100, name.Width, "The name takes the room the date and the type left.");
    }

    [TestMethod]
    public async Task NoSectionHasAnAxeViolation()
    {
        await OpenAsync(Url);
        await Expect(Names("flm-basic")).ToHaveCountAsync(4);
        await Expect(Names("flm-large").First).ToBeVisibleAsync();

        // A selection, so the selected rows and the checkboxes are drawn as well.
        await Row("flm-basic", "readme.md").ClickAsync();

        await AssertNoAxeViolationsAsync("#basic");
        await AssertNoAxeViolationsAsync("#large");
        await AssertNoAxeViolationsAsync("#empty");
        await AssertNoAxeViolationsAsync("#rtl");
        await AssertNoAxeViolationsAsync("#narrow");

        await Page.Locator("#flm-fail").ClickAsync();
        await Page.Locator("#flm-failing .bit-flm-rfb").ClickAsync();
        await Expect(Page.Locator("#flm-failing .bit-flm-erm")).ToBeVisibleAsync();
        await AssertNoAxeViolationsAsync("#failing");
    }
}
