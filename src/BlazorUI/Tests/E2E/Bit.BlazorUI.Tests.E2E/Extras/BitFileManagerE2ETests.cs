using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitFileManager (BL-56 stages 2 to 6) on /e2e/filemanager, in every engine: the rows under their column headers, folders first
/// and with the folder glyph drawn; opening a folder by a double click and by Enter, the path, Up by Backspace, and Back and
/// Forward by Alt+Left and Alt+Right, which leave the browser's history alone; the selection by the pointer, the checkboxes
/// and the keys, which take nothing from the page (Space scrolls nothing, Ctrl+A selects no text); the toolbar and the
/// header row as one tab stop each; sorting by a header; a folder of 10,000 files drawn by the rows in view; the empty and
/// error states; the folder tree following the list and walked by its keys, and resized by its handle (dragged, and by the
/// keys); tiles flowing into rows, the arrows moving along and across them, with a thumbnail drawn; the details pane
/// previewing text, an image sent as a stream and one at an address; the app's columns; a file manager read right to left
/// and one too narrow for every column, which leaves its tree out, with its actions in a More menu; renaming in place with the
/// name selected up to its extension, the context menu opened by a right-click in place of the browser's and by Shift+F10 at
/// the focused row, deleting after a dialog whose focus starts on Cancel, and cutting and pasting, the cut item dimmed; files
/// uploaded through the browser's dialog, turned away over the limits, and dropped from the desktop onto a folder; an item
/// dragged onto a folder; files downloaded from a stream and from an address; a search through the provider, its results
/// saying where they are, with nothing found and Open file location, and the filter of a provider that cannot search; and axe
/// over each, a name being typed, the delete dialog, an upload's failures and a search's results included.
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

    private ILocator Nodes(string id) => Page.Locator($"#{id} [role=treeitem]");

    private ILocator Node(string id, string name) =>
        Nodes(id).Filter(new() { Has = Page.Locator(".bit-flm-tnn", new() { HasTextRegex = new Regex($"^{Regex.Escape(name)}$") }) });

    private ILocator Tile(string id, string name) => Page.Locator($"#{id} .bit-flm-til[aria-label=\"{name}\"]");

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
        await Expect(Page.Locator("#flm-basic .bit-flm-dpb")).ToBeFocusedAsync();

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

        // WCAG 2.5.8: every target is at least 24 by 24 (the toolbar's shown buttons; its More is for a narrow one).
        var targets = Page.Locator("#flm-basic .bit-flm-tbr button:visible, #flm-basic .bit-flm-chk, #flm-basic .bit-flm-srt, #flm-basic .bit-flm-mor");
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

        // The tree is on the right, and a collapsed folder's chevron points left.
        var tree = await BoxAsync(Page.Locator("#flm-rtl [role=tree]"));
        var list = await BoxAsync(Page.Locator("#flm-rtl .bit-flm-man"));
        Assert.IsGreaterThan(list.X, tree.X, "The tree is on the right of the list.");
        StringAssert.StartsWith(await Node("flm-rtl", "Documents").Locator(".bit-flm-txi").EvaluateAsync<string>("e => getComputedStyle(e).transform"), "matrix(-1, 0, 0, 1");
        Assert.AreEqual("none", await Node("flm-basic", "Documents").Locator(".bit-flm-txi").EvaluateAsync<string>("e => getComputedStyle(e).transform"));

        // Right goes in, read right to left, with Left.
        await Node("flm-rtl", "Documents").ClickAsync();
        await Expect(Node("flm-rtl", "Documents")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Node("flm-rtl", "Reports")).ToBeVisibleAsync();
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
        await Expect(Page.Locator("#flm-narrow [role=tree]")).ToBeHiddenAsync();
        await Expect(Page.Locator("#flm-narrow .bit-flm-spl")).ToBeHiddenAsync();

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
        await AssertNoAxeViolationsAsync("#columns");
        await AssertNoAxeViolationsAsync("#rtl");

        // The tiles with one selected, and the details pane with the text it previews.
        await Tile("flm-views", "notes.txt").ClickAsync();
        await Expect(Page.Locator("#flm-views .bit-flm-pvw .bit-cdb")).ToContainTextAsync("Hello from the file");
        await AssertNoAxeViolationsAsync("#views");
        await AssertNoAxeViolationsAsync("#narrow");

        await Page.Locator("#flm-fail").ClickAsync();
        await Page.Locator("#flm-failing .bit-flm-rfb").ClickAsync();
        await Expect(Page.Locator("#flm-failing .bit-flm-erm")).ToBeVisibleAsync();
        await AssertNoAxeViolationsAsync("#failing");

        // A name being typed, with what is wrong with it, and the dialog that asks before a delete.
        await Row("flm-ops", "notes.txt").ClickAsync();
        await Page.Keyboard.PressAsync("F2");
        await Expect(Page.Locator("#flm-ops .bit-flm-rni")).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("a/b");
        await Expect(Page.Locator("#flm-ops .bit-flm-rnw")).ToBeVisibleAsync();
        await AssertNoAxeViolationsAsync("#operations");
        await Page.Keyboard.PressAsync("Escape");
        await Expect(Row("flm-ops", "notes.txt")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Delete");
        await Expect(Page.Locator(".bit-flm-dld")).ToBeVisibleAsync();
        await AssertNoAxeViolationsAsync("#operations");
    }

    [TestMethod]
    public async Task TheTreeFollowsTheList_AndItsKeysWalkAndExpandIt_TakingNothingFromThePage()
    {
        await OpenAsync(Url);

        await Expect(Nodes("flm-basic")).ToHaveTextAsync(["Files", "Documents", "Pictures"]);
        await Expect(Node("flm-basic", "Files")).ToHaveAttributeAsync("aria-selected", "true");

        // The list goes into a folder, and the tree follows.
        await Row("flm-basic", "Documents").DblClickAsync();
        await Expect(Node("flm-basic", "Documents")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Node("flm-basic", "Documents")).ToHaveAttributeAsync("tabindex", "0");

        // A click shows a folder of the tree in the list.
        await Node("flm-basic", "Files").ClickAsync();
        await Expect(Page.Locator("#flm-folder")).ToHaveTextAsync("root");
        await Expect(Node("flm-basic", "Files")).ToBeFocusedAsync();

        var scrolled = await Page.EvaluateAsync<double>("() => document.scrollingElement.scrollTop");

        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Node("flm-basic", "Documents")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(Nodes("flm-basic")).ToHaveTextAsync(["Files", "Documents", "Reports", "Pictures"]);
        await Expect(Node("flm-basic", "Documents")).ToHaveAttributeAsync("aria-expanded", "true");
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(Node("flm-basic", "Reports")).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Enter");
        await Expect(Names("flm-basic")).ToHaveTextAsync(["annual.pdf"]);
        await Expect(Node("flm-basic", "Reports")).ToBeFocusedAsync();
        await Expect(Node("flm-basic", "Reports")).ToHaveAttributeAsync("aria-selected", "true");

        await Page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Node("flm-basic", "Documents")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Node("flm-basic", "Documents")).ToHaveAttributeAsync("aria-expanded", "false");
        await Page.Keyboard.PressAsync("End");
        await Expect(Node("flm-basic", "Pictures")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync(" ");
        await Expect(Names("flm-basic")).ToHaveTextAsync(["cat.png", "dog.jpg"]);

        Assert.AreEqual(scrolled, await Page.EvaluateAsync<double>("() => document.scrollingElement.scrollTop"), 1, "The keys scrolled nothing.");
    }

    [TestMethod]
    public async Task TheTreesHandleResizesIt_DraggedAndByTheKeys()
    {
        await OpenAsync(Url);

        var tree = Page.Locator("#flm-basic [role=tree]");
        var handle = Page.Locator("#flm-basic .bit-flm-spl[data-bit-flm-split=tree]");
        await Expect(handle).ToHaveAttributeAsync("aria-valuenow", "224");
        Assert.AreEqual(224, (await BoxAsync(tree)).Width, 1);

        var box = await BoxAsync(handle);
        await Page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync(box.X + box.Width / 2 + 60, box.Y + box.Height / 2, new() { Steps = 6 });
        await Page.Mouse.UpAsync();

        await Expect(handle).ToHaveAttributeAsync("aria-valuenow", "284");
        Assert.AreEqual(284, (await BoxAsync(tree)).Width, 1);

        await handle.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(handle).ToHaveAttributeAsync("aria-valuenow", "300");
        Assert.AreEqual(300, (await BoxAsync(tree)).Width, 1);
        await Page.Keyboard.PressAsync("Home");
        await Expect(handle).ToHaveAttributeAsync("aria-valuenow", "128");
        Assert.AreEqual(128, (await BoxAsync(tree)).Width, 1);
    }

    [TestMethod]
    public async Task InLessRoom_AHandleStopsAtTheShareItsPaneIsDrawnAt_AndSaysThatWidth()
    {
        await Page.SetViewportSizeAsync(1000, 800);
        await OpenAsync(Url);

        foreach (var (which, share) in new[] { ("tree", 0.4), ("details", 0.45) })
        {
            var id = which == "tree" ? "flm-basic" : "flm-views";
            var pane = Page.Locator(which == "tree" ? $"#{id} [role=tree]" : $"#{id} .bit-flm-pan");
            var handle = Page.Locator($"#{id} .bit-flm-spl[data-bit-flm-split={which}]");
            var body = await Page.Locator($"#{id} .bit-flm-bdy").EvaluateAsync<int>("e => e.clientWidth");
            var most = (int)Math.Floor(body * share);

            await Expect(handle).ToHaveAttributeAsync("aria-valuemax", $"{most}");
            await handle.FocusAsync();
            await Page.Keyboard.PressAsync("End");
            await Expect(handle).ToHaveAttributeAsync("aria-valuenow", $"{most}");
            Assert.AreEqual(most, (await BoxAsync(pane)).Width, 1.1, $"The {which} is drawn as wide as its handle says.");

            // The first key back narrows it.
            await Page.Keyboard.PressAsync(which == "tree" ? "ArrowLeft" : "ArrowRight");
            await Expect(handle).ToHaveAttributeAsync("aria-valuenow", $"{most - 16}");
            Assert.AreEqual(most - 16, (await BoxAsync(pane)).Width, 1);
        }

        // Less room still, and the handle says the width the tree is left with.
        await Page.SetViewportSizeAsync(860, 800);
        var tree = Page.Locator("#flm-basic [role=tree]");
        var width = await Page.Locator("#flm-basic .bit-flm-bdy").EvaluateAsync<int>("e => e.clientWidth");
        await Expect(Page.Locator("#flm-basic .bit-flm-spl")).ToHaveAttributeAsync("aria-valuemax", $"{(int)Math.Floor(width * 0.4)}");
        var now = int.Parse((await Page.Locator("#flm-basic .bit-flm-spl").GetAttributeAsync("aria-valuenow"))!);
        Assert.AreEqual((await BoxAsync(tree)).Width, now, 1.1);
    }

    [TestMethod]
    public async Task TheDetailsPanePreviewsAPdfAtAnAddress_WhichTheBrowserReads()
    {
        // In the PdfPreviewTemplate the page gives it: a BitPdfViewer, handed the bytes the browser read.
        await OpenAsync(Url);

        var response = await Page.RunAndWaitForResponseAsync(() => Tile("flm-views", "doc.pdf").ClickAsync(),
                                                             r => r.Url.EndsWith("/samples/pdf-sample.pdf", StringComparison.Ordinal));
        Assert.AreEqual(200, response.Status);

        // Drawn from the bytes: the text of its pages is there.
        await Expect(Page.Locator("#flm-views .bit-flm-ppd")).ToContainTextAsync("Page Three Heading");
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("40rem")]
    public async Task ThePdfViewerOfTheDetailsPaneStaysInItsBox_ClearOfTheNameUnderIt(string? height)
    {
        await OpenAsync(Url);
        await Tile("flm-views", "doc.pdf").ClickAsync();

        var box = Page.Locator("#flm-views .bit-flm-ppd");
        var viewer = box.Locator(".bit-pdv");
        await Expect(box).ToContainTextAsync("Page Three Heading");

        // What the viewer's Height parameter writes on it: a viewer taller than the box scrolls in it.
        if (height is not null) await viewer.EvaluateAsync("(e, h) => e.style.setProperty('--bit-PdfViewer-height', h)", height);

        var frame = await BoxAsync(box);
        Assert.AreEqual(256, frame.Height, 1);
        if (height is null)
        {
            Assert.AreEqual(frame.Height, (await BoxAsync(viewer)).Height, 1, "The viewer fills its box.");
            Assert.AreEqual(0, await box.EvaluateAsync<int>("e => e.scrollHeight - e.clientHeight"), "The box has nothing to scroll.");
        }

        // Nothing of the viewer is drawn over what is under the box: the name is what a pointer finds there.
        var name = Page.Locator("#flm-views .bit-flm-pnm");
        await name.ScrollIntoViewIfNeededAsync();
        Assert.IsTrue(await name.EvaluateAsync<bool>("e => { const r = e.getBoundingClientRect(); return e.contains(document.elementFromPoint(r.x + r.width / 2, r.y + r.height / 2)); }"),
                      "The viewer covers the name of the file.");
    }

    [TestMethod]
    public async Task TilesFlowIntoRows_TheArrowsMovingAlongAndAcrossThem_WithAThumbnailDrawn()
    {
        await OpenAsync(Url);

        var tiles = Page.Locator("#flm-views .bit-flm-til");
        await Expect(Page.Locator("#flm-views [role=listbox]")).ToBeVisibleAsync();
        await Expect(tiles.First).ToHaveAttributeAsync("aria-label", "Albums");

        // As many to a row as fit: the first row is the tiles as high as the first.
        var first = await BoxAsync(tiles.Nth(0));
        var lanes = 0;
        for (var i = 0; i < await tiles.CountAsync(); i++)
        {
            if (Math.Abs((await BoxAsync(tiles.Nth(i))).Y - first.Y) < 1) lanes++;
        }
        Assert.IsGreaterThan(1, lanes, "More than one tile to a row.");
        Assert.IsGreaterThan(first.X, (await BoxAsync(tiles.Nth(1))).X);

        var thumbnail = Tile("flm-views", "photo.png").Locator("img");
        await Expect(thumbnail).ToBeVisibleAsync();
        // It loads lazily: out of view it never does. Once in view the load starts when the browser gets to it, and until
        // then decode() has no request to wait for - Firefox rejects it at once (EncodingError) and Chromium waits - so
        // wait for the load to be over, a failed one included, and read what it drew.
        await thumbnail.ScrollIntoViewIfNeededAsync();
        await Expect(thumbnail).ToHaveJSPropertyAsync("complete", true);
        Assert.IsGreaterThan(0, await thumbnail.EvaluateAsync<int>("e => e.naturalWidth"));

        await tiles.Nth(0).ClickAsync();
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(tiles.Nth(1)).ToBeFocusedAsync();
        await Expect(tiles.Nth(1)).ToHaveAttributeAsync("aria-selected", "true");
        await Page.Keyboard.PressAsync("ArrowLeft");
        await Expect(tiles.Nth(0)).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(tiles.Nth(lanes)).ToBeFocusedAsync();

        // The toolbar switches to the rows, and back.
        await Page.Locator("#flm-views .bit-flm-vdt").ClickAsync();
        await Expect(Page.Locator("#flm-view")).ToHaveTextAsync("Details");
        await Expect(Page.Locator("#flm-views [role=grid]")).ToBeVisibleAsync();
        await Page.Locator("#flm-views .bit-flm-vtl").ClickAsync();
        await Expect(Page.Locator("#flm-views [role=listbox]")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheDetailsPanePreviewsText_AnImageSentAsAStream_AndOneAtAnAddress()
    {
        await OpenAsync(Url);

        var pane = Page.Locator("#flm-views .bit-flm-pan");
        await Expect(pane).ToBeVisibleAsync();

        await Tile("flm-views", "notes.txt").ClickAsync();
        await Expect(pane.Locator(".bit-flm-pnm")).ToHaveTextAsync("notes.txt");
        await Expect(pane.Locator(".bit-cdb")).ToContainTextAsync("Hello from the file");

        // Sent as a stream: drawn from an address the browser made of its bytes.
        await Tile("flm-views", "square.svg").ClickAsync();
        var image = pane.Locator(".bit-flm-pvw img");
        await Expect(image).ToHaveAttributeAsync("src", new Regex("^blob:"));
        Assert.IsGreaterThan(0, await image.EvaluateAsync<int>("async e => { await e.decode().catch(() => {}); return e.naturalWidth; }"));

        await Tile("flm-views", "photo.png").ClickAsync();
        await Expect(image).ToHaveAttributeAsync("src", new Regex("/samples/fileinput-photo\\.png$"));

        // The toolbar hides the pane.
        await Page.Locator("#flm-views .bit-flm-dpb").ClickAsync();
        await Expect(pane).ToHaveCountAsync(0);
        await Expect(Page.Locator("#flm-views .bit-flm-dpb")).ToHaveAttributeAsync("aria-pressed", "false");
    }

    [TestMethod]
    public async Task TheAppsColumnsLineUpUnderTheirHeaders_AndSortByTheirValues()
    {
        await OpenAsync(Url);

        await Expect(Page.Locator("#flm-columns .bit-flm-hdr [role=columnheader]")).ToHaveTextAsync(["", "Name", "Owner", "Size"]);

        var row = Row("flm-columns", "readme.md");
        await Expect(row.Locator(".bit-flm-ccu")).ToHaveTextAsync("Sam");
        var header = await BoxAsync(Page.Locator("#flm-columns .bit-flm-hdr .bit-flm-ccu"));
        var cell = await BoxAsync(row.Locator(".bit-flm-ccu"));
        Assert.AreEqual(header.X, cell.X, 1);
        Assert.AreEqual(header.Width, cell.Width, 1);

        await Page.Locator("#flm-columns .bit-flm-hdr .bit-flm-ccu button").ClickAsync();
        await Expect(Page.Locator("#flm-columns .bit-flm-hdr .bit-flm-ccu")).ToHaveAttributeAsync("aria-sort", "ascending");
    }

    [TestMethod]
    public async Task F2RenamesInPlace_WithTheNameSelectedUpToItsExtension_AndEnterKeepsIt()
    {
        await OpenAsync(Url);

        await Row("flm-ops", "notes.txt").ClickAsync();
        await Page.Keyboard.PressAsync("F2");

        var input = Page.Locator("#flm-ops .bit-flm-rni");
        await Expect(input).ToBeFocusedAsync();
        await Expect(input).ToHaveValueAsync("notes.txt");
        Assert.AreEqual("0,5", await input.EvaluateAsync<string>("e => e.selectionStart + ',' + e.selectionEnd"));

        // Typing replaces the name, the extension kept.
        await Page.Keyboard.TypeAsync("ideas");
        await Expect(input).ToHaveValueAsync("ideas.txt");
        await Page.Keyboard.PressAsync("Enter");

        var renamed = Row("flm-ops", "ideas.txt");
        await Expect(renamed).ToBeFocusedAsync();
        await Expect(Page.Locator("#flm-done")).ToHaveTextAsync("Rename 1");

        // Escape gives up a name, and the focus goes back to the row.
        await Page.Keyboard.PressAsync("F2");
        await Expect(input).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("other");
        await Page.Keyboard.PressAsync("Escape");
        await Expect(input).ToHaveCountAsync(0);
        await Expect(renamed).ToBeFocusedAsync();
        await Expect(renamed).ToHaveAttributeAsync("aria-selected", "true");
    }

    [TestMethod]
    public async Task ARightClickOpensTheFileManagersMenu_AndShiftF10OpensItAtTheFocusedRow()
    {
        await OpenAsync(Url);

        var row = Row("flm-ops", "plan.docx");
        await row.ClickAsync(new() { Button = MouseButton.Right });

        var menu = Page.Locator("[role=menu]").Filter(new() { HasText = "Move to" });
        await Expect(menu).ToBeVisibleAsync();
        await Expect(menu.Locator("[role=menuitem]")).ToHaveTextAsync(["Open", "Download", "Cut", "Copy", "Rename", "Delete", "Move to", "Copy to", "Properties"]);
        await Expect(row).ToHaveAttributeAsync("aria-selected", "true");

        await Page.Keyboard.PressAsync("Escape");
        await Expect(menu).ToBeHiddenAsync();

        await row.FocusAsync();
        await Page.Keyboard.PressAsync("Shift+F10");
        await Expect(menu).ToBeVisibleAsync();

        // At the row: the menu starts within it, across.
        var rowBox = await BoxAsync(row);
        var menuBox = await BoxAsync(menu);
        Assert.IsTrue(menuBox.X >= rowBox.X - 1 && menuBox.X <= rowBox.X + rowBox.Width, $"The menu is at {menuBox.X}, the row from {rowBox.X} to {rowBox.X + rowBox.Width}.");

        await menu.Locator("[role=menuitem]", new() { HasText = "Rename" }).ClickAsync();
        await Expect(Page.Locator("#flm-ops .bit-flm-rni")).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task DeleteAsksWithTheFocusOnCancel_AndDeletesOnlyOnceTheUserSaysSo()
    {
        await OpenAsync(Url);

        var row = Row("flm-ops", "todo.md");
        await row.ClickAsync();
        await Page.Keyboard.PressAsync("Delete");

        var dialog = Page.Locator(".bit-flm-dld");
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(dialog).ToContainTextAsync("Delete todo.md?");
        await Expect(dialog.Locator(".bit-dlg-cnb")).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToHaveCountAsync(0);
        await Expect(row).ToBeVisibleAsync();

        await row.ClickAsync();
        await Page.Keyboard.PressAsync("Delete");
        await dialog.Locator(".bit-dlg-okb").ClickAsync();

        await Expect(row).ToHaveCountAsync(0);
        await Expect(Page.Locator("#flm-ops .bit-flm-sts")).ToContainTextAsync("1 item deleted");
        await Expect(Page.Locator("#flm-done")).ToHaveTextAsync("Delete 1");
        await Expect(Row("flm-ops", "plan.docx")).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task CutAndPasteMoveAnItem_TheCutOneDimmedUntilItIsPasted()
    {
        await OpenAsync(Url);

        var row = Row("flm-ops", "notes.txt");
        await row.ClickAsync();
        await Page.Keyboard.PressAsync("Control+x");

        await Expect(row).ToHaveClassAsync(new Regex("bit-flm-cut"));
        Assert.IsLessThan(1.0, await row.Locator(".bit-flm-ico").EvaluateAsync<double>("e => Number(getComputedStyle(e).opacity)"), "Its icon is dimmed.");
        Assert.AreEqual(1.0, await row.Locator(".bit-flm-nam").EvaluateAsync<double>("e => Number(getComputedStyle(e).opacity)"), "Its name is not.");

        await Row("flm-ops", "Archive").ClickAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Page.Locator("#flm-ops .bit-flm-emp")).ToBeVisibleAsync();
        await Page.Locator("#flm-ops .bit-flm-psb").ClickAsync();

        await Expect(Names("flm-ops")).ToHaveTextAsync(["notes.txt"]);
        await Expect(Page.Locator("#flm-done")).ToHaveTextAsync("Move 1");
        await Expect(Page.Locator("#flm-ops .bit-flm-psb")).ToHaveAttributeAsync("aria-disabled", "true");
    }

    [TestMethod]
    public async Task InAFormOfTheAppsDialog_ItsMenusAndAltArrowsWork_AndEnterInTheNameSubmitsNothing()
    {
        await OpenAsync(Url);
        await Page.Locator("#flm-dialog-open").ClickAsync();

        var row = Row("flm-dialog", "letter.txt");
        await Expect(row).ToBeVisibleAsync();

        // The dialog is the app's, around the file manager: only its own dialogs keep their menus and keys from it.
        var menu = Page.Locator("[role=menu]").Filter(new() { HasText = "Move to" });
        await row.ClickAsync(new() { Button = MouseButton.Right });
        await Expect(menu.Locator("[role=menuitem]").First).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Expect(menu).ToBeHiddenAsync();

        await row.FocusAsync();
        await Page.Keyboard.PressAsync("Shift+F10");
        await Expect(menu.Locator("[role=menuitem]").First).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Expect(menu).ToBeHiddenAsync();

        await Row("flm-dialog", "Inside").ClickAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Names("flm-dialog")).ToHaveTextAsync(["deep.txt"]);
        await Page.Keyboard.PressAsync("Alt+ArrowUp");
        await Expect(Names("flm-dialog")).ToHaveTextAsync(["Inside", "letter.txt"]);

        await row.ClickAsync();
        await Page.Keyboard.PressAsync("F2");
        await Expect(Page.Locator("#flm-dialog .bit-flm-rni")).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("note");
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Row("flm-dialog", "note.txt")).ToBeFocusedAsync();
        await Expect(Page.Locator("#flm-submitted")).ToHaveTextAsync("0");
    }

    [TestMethod]
    public async Task ANarrowToolbarShowsItsActionsInAMoreMenu_UnderItsButton()
    {
        await OpenAsync(Url);

        await Expect(Page.Locator("#flm-narrow .bit-flm-nfb")).ToBeHiddenAsync();
        await Expect(Page.Locator("#flm-basic .bit-flm-nfb")).ToBeVisibleAsync();
        await Expect(Page.Locator("#flm-basic .bit-flm-ovf")).ToBeHiddenAsync();

        var more = Page.Locator("#flm-narrow .bit-flm-ovf");
        await Expect(more).ToBeVisibleAsync();
        await more.ClickAsync();

        var menu = Page.Locator("[role=menu]").Filter(new() { HasText = "New folder" });
        await Expect(menu).ToBeVisibleAsync();
        await Expect(more).ToHaveAttributeAsync("aria-expanded", "true");

        var moreBox = await BoxAsync(more);
        var menuBox = await BoxAsync(menu);
        Assert.AreEqual(moreBox.Y + moreBox.Height, menuBox.Y, 12, "It opens under the button.");

        await Page.Keyboard.PressAsync("Escape");
        await Expect(menu).ToBeHiddenAsync();
        await Expect(more).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [TestMethod]
    public async Task FilesPickedThroughUploadGoIntoTheFolderShown_AndThoseOverTheLimitsAreTurnedAway()
    {
        await OpenAsync(Url);
        await Expect(Names("flm-xfer")).ToHaveCountAsync(4);

        var upload = Page.Locator("#flm-xfer .bit-flm-ulb");
        await upload.ClickAsync();
        var menu = Page.Locator("[role=menu]").Filter(new() { HasText = "Upload files" });
        await Expect(menu).ToBeVisibleAsync();
        await Expect(upload).ToHaveAttributeAsync("aria-expanded", "true");

        var chooser = await Page.RunAndWaitForFileChooserAsync(() => menu.GetByRole(AriaRole.Menuitem, new() { Name = "Upload files" }).ClickAsync());
        Assert.IsTrue(chooser.IsMultiple);
        await chooser.SetFilesAsync([new FilePayload { Name = "new.txt", MimeType = "text/plain", Buffer = "New!"u8.ToArray() }]);

        await Expect(Page.Locator("#flm-xfer-done")).ToHaveTextAsync("Upload 1, 0 failed");
        await Expect(Row("flm-xfer", "new.txt")).ToBeVisibleAsync();
        await Expect(Page.Locator("#flm-xfer .bit-flm-liv")).ToHaveTextAsync(new Regex("^1 item uploaded to Shared"));

        // Larger than MaxUploadSize, and of a type Accept does not name: neither is sent, and each says why.
        await upload.ClickAsync();
        chooser = await Page.RunAndWaitForFileChooserAsync(() => menu.GetByRole(AriaRole.Menuitem, new() { Name = "Upload files" }).ClickAsync());
        await chooser.SetFilesAsync(
        [
            new FilePayload { Name = "big.txt", MimeType = "text/plain", Buffer = new byte[2048] },
            new FilePayload { Name = "song.mp3", MimeType = "audio/mpeg", Buffer = new byte[16] }
        ]);

        await Expect(Page.Locator("#flm-xfer-done")).ToHaveTextAsync("Upload 0, 2 failed");
        await Expect(Page.Locator("#flm-xfer .bit-flm-jfl li")).ToHaveCountAsync(2);
        await Expect(Row("flm-xfer", "big.txt")).ToHaveCountAsync(0);
        await AssertNoAxeViolationsAsync("#transfers");
    }

    [TestMethod]
    public async Task FilesDroppedFromTheDesktopOntoAFolderGoIntoIt_TheFolderRingedWhileTheyAreOverIt()
    {
        await OpenAsync(Url);
        await Expect(Names("flm-xfer")).ToHaveCountAsync(4);

        var archive = Row("flm-xfer", "Archive");
        await archive.EvaluateAsync(@"el => {
            const data = new DataTransfer();
            data.items.add(new File(['dropped'], 'dropped.txt', { type: 'text/plain' }));
            el.dispatchEvent(new DragEvent('dragenter', { dataTransfer: data, bubbles: true, cancelable: true }));
            el.dispatchEvent(new DragEvent('dragover', { dataTransfer: data, bubbles: true, cancelable: true }));
        }");
        await Expect(archive).ToHaveClassAsync(new Regex("bit-flm-dov"));

        await archive.EvaluateAsync(@"el => {
            const data = new DataTransfer();
            data.items.add(new File(['dropped'], 'dropped.txt', { type: 'text/plain' }));
            el.dispatchEvent(new DragEvent('drop', { dataTransfer: data, bubbles: true, cancelable: true }));
        }");

        await Expect(Page.Locator("#flm-xfer-done")).ToHaveTextAsync("Upload 1, 0 failed");
        await Expect(archive).Not.ToHaveClassAsync(new Regex("bit-flm-dov"));
        await Expect(Row("flm-xfer", "dropped.txt")).ToHaveCountAsync(0);

        await archive.ClickAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Names("flm-xfer")).ToHaveTextAsync(["dropped.txt"]);
    }

    [TestMethod]
    public async Task AnItemDraggedOntoAFolderMovesThere()
    {
        await OpenAsync(Url);
        await Expect(Names("flm-xfer")).ToHaveCountAsync(4);

        if (IsWebKit)
        {
            // WebKit on Windows carries out no drag of the mouse's, so the browser's events are sent as a drag sends them.
            await Row("flm-xfer", "hello.txt").EvaluateAsync(@"(source, target) => {
                const data = new DataTransfer();
                const fire = (el, type) => el.dispatchEvent(new DragEvent(type, { dataTransfer: data, bubbles: true, cancelable: true }));
                fire(source, 'dragstart');
                fire(target, 'dragenter');
                fire(target, 'dragover');
                fire(target, 'drop');
                fire(source, 'dragend');
            }", await Row("flm-xfer", "Archive").ElementHandleAsync());
        }
        else
        {
            await Row("flm-xfer", "hello.txt").DragToAsync(Row("flm-xfer", "Archive"));
        }

        await Expect(Page.Locator("#flm-xfer-done")).ToHaveTextAsync("Move 1, 0 failed");
        await Expect(Names("flm-xfer")).ToHaveTextAsync(["Archive", "Inbox", "photo.png"]);
        await Expect(Page.Locator("#flm-xfer .bit-flm-dov")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task DownloadSavesAFileFromItsStream_AndOneFromItsAddress()
    {
        await OpenAsync(Url);
        await Expect(Names("flm-xfer")).ToHaveCountAsync(4);

        await Row("flm-xfer", "hello.txt").ClickAsync();
        var download = await Page.RunAndWaitForDownloadAsync(() => Page.Locator("#flm-xfer .bit-flm-dnb").ClickAsync());
        Assert.AreEqual("hello.txt", download.SuggestedFilename);
        Assert.AreEqual("Hello", await System.IO.File.ReadAllTextAsync((await download.PathAsync())!));

        await Row("flm-xfer", "photo.png").ClickAsync();
        download = await Page.RunAndWaitForDownloadAsync(() => Page.Locator("#flm-xfer .bit-flm-dnb").ClickAsync());
        Assert.AreEqual("photo.png", download.SuggestedFilename);
        Assert.IsGreaterThan(100, new System.IO.FileInfo((await download.PathAsync())!).Length);

        await Expect(Page.Locator("#flm-xfer-done")).ToHaveTextAsync("Open 1, 0 failed");
    }

    [TestMethod]
    public async Task TypingSearchesTheFolderAndBelow_TheResultsSayWhereTheyAre_AndEscapeEndsTheSearch()
    {
        await OpenAsync(Url);
        await Expect(Names("flm-search")).ToHaveTextAsync(["Documents", "Pictures", "budget.xlsx", "readme.md"]);

        var box = Page.Locator("#flm-search .bit-flm-sch input");
        await Expect(box).ToHaveAttributeAsync("placeholder", "Search Files");
        await box.PressSequentiallyAsync("report");

        await Expect(Names("flm-search")).ToHaveTextAsync(["Reports", "report2.pdf", "report10.pdf"]);
        await Expect(Page.Locator("#flm-search-text")).ToHaveTextAsync("report");
        await Expect(Page.Locator("#flm-search .bit-flm-stt")).ToHaveTextAsync("3 items");

        // The location follows the name, each cell under its header.
        var cell = Row("flm-search", "report2.pdf").Locator(".bit-flm-clc");
        await Expect(cell).ToHaveTextAsync("Files / Documents");
        var header = await BoxAsync(Page.Locator("#flm-search .bit-flm-hdr .bit-flm-clc"));
        Assert.AreEqual(header.X, (await BoxAsync(cell)).X, 1);
        await AssertNoAxeViolationsAsync("#search");

        // Down goes to the list, on the first result.
        await box.PressAsync("ArrowDown");
        await Expect(Row("flm-search", "Reports")).ToBeFocusedAsync();

        // Escape in the box clears it: the folder's items again, without the location.
        await box.FocusAsync();
        await box.PressAsync("Escape");
        await Expect(Names("flm-search")).ToHaveTextAsync(["Documents", "Pictures", "budget.xlsx", "readme.md"]);
        await Expect(Page.Locator("#flm-search .bit-flm-clc")).ToHaveCountAsync(0);
        await Expect(box).ToHaveValueAsync("");
        await Expect(Page.Locator("#flm-search-text")).ToBeEmptyAsync();
    }

    [TestMethod]
    public async Task ASearchThatFindsNothingSaysSo_AndOpenFileLocationGoesToTheFolderOfAResult()
    {
        await OpenAsync(Url);
        await Expect(Names("flm-search")).ToHaveCountAsync(4);

        var box = Page.Locator("#flm-search .bit-flm-sch input");
        await box.FillAsync("zebra");
        await Expect(Page.Locator("#flm-search .bit-flm-nor")).ToHaveTextAsync("No results found");
        await Expect(Page.Locator("#flm-search [role=grid]")).ToHaveCountAsync(0);
        await AssertNoAxeViolationsAsync("#search");

        await box.FillAsync("annual");
        var row = Row("flm-search", "annual.pdf");
        await Expect(row.Locator(".bit-flm-clc")).ToHaveTextAsync("Files / Documents / Reports");

        await row.ClickAsync(new() { Button = MouseButton.Right });
        var menu = Page.Locator("[role=menu]").Filter(new() { HasText = "Open file location" });
        await Expect(menu).ToBeVisibleAsync();
        await menu.Locator("[role=menuitem]", new() { HasText = "Open file location" }).ClickAsync();

        // Its folder, with it current there; the search ended with the navigation.
        await Expect(Page.Locator("#flm-search .bit-flm-adr")).ToContainTextAsync("Reports");
        await Expect(Names("flm-search")).ToHaveTextAsync(["annual.pdf"]);
        await Expect(row).ToBeFocusedAsync();
        await Expect(box).ToHaveValueAsync("");
        await Expect(box).ToHaveAttributeAsync("placeholder", "Search Reports");
        await Expect(Page.Locator("#flm-search-text")).ToBeEmptyAsync();
    }

    [TestMethod]
    public async Task WithoutTheProvidersSearch_TheBoxFiltersTheFolderByName()
    {
        await OpenAsync(Url);
        await Expect(Names("flm-filter")).ToHaveTextAsync(["Documents", "Pictures", "budget.xlsx", "readme.md"]);

        var box = Page.Locator("#flm-filter .bit-flm-sch input");
        await Expect(box).ToHaveAttributeAsync("placeholder", "Filter Files");

        await box.PressSequentiallyAsync("RE");
        await Expect(Names("flm-filter")).ToHaveTextAsync(["Pictures", "readme.md"]);
        await Expect(Page.Locator("#flm-filter .bit-flm-stt")).ToHaveTextAsync("2 items");
        await Expect(Page.Locator("#flm-filter .bit-flm-clc")).ToHaveCountAsync(0);

        await box.FillAsync("zebra");
        await Expect(Page.Locator("#flm-filter .bit-flm-nor")).ToHaveTextAsync("No results found");
        await AssertNoAxeViolationsAsync("#search");
    }
}
