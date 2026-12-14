namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitKanban's columns (BL-52 PR 3) on /e2e/kanban/columns, in every engine: a column dragged by its header with the
/// mouse, and moved from the keyboard, the bound columns following and the move announced in the list of the columns;
/// cards still moving between the columns after they were reordered; a column collapsed to its header and expanded
/// again by its button; and axe scans of the reorderable board, with a column collapsed and with a column picked up.
/// </summary>
/// <remarks>
/// The columns are the list cols-cols, whose items hold To do (the cards' list cols-c0: A, C), Doing (cols-c1: B, D)
/// and Done (cols-c2: empty). Each column's list keeps its id wherever the column goes.
/// </remarks>
[TestClass]
[E2ERetry]
[DoNotParallelize]
public class BitKanbanColumnsE2ETests : BitSortableE2ETestBase
{
    private const string Url = "/e2e/kanban/columns";

    private ILocator Header(string column) => Page.Locator($"#cols [data-bit-kbn-column='{column}'] > .bit-kbn-hdr .bit-kbn-ttl");

    private ILocator ColumnItem(string column) => Page.Locator($"#cols-cols > [data-bit-srt-item]").Filter(new() { Has = Page.Locator($"[data-bit-kbn-column='{column}']") });

    private ILocator Toggle(string column) => Page.Locator($"#cols [data-bit-kbn-column='{column}'] .bit-kbn-tgl");

    [TestMethod]
    public async Task Mouse_DragsAColumnByItsHeader()
    {
        await OpenAsync(Url);

        await DragAsync((await BoxAsync(Header("todo"))).Centre, (await BoxAsync(Header("done"))).Centre);

        await Expect(Page.Locator("#cols-order")).ToHaveTextAsync("doing,done,todo");
        await Expect(Page.Locator("#cols-moved")).ToHaveTextAsync("todo 0>2 Mouse");
        // The column took its cards along.
        await AssertLabelsAsync("cols-c0", ["A", "C"]);
    }

    [TestMethod]
    public async Task Keyboard_MovesAColumn_AndSaysWhereInTheColumns()
    {
        await OpenAsync(Url);

        await ColumnItem("todo").FocusAsync();
        await PressKeyAsync(" ");
        StringAssert.StartsWith(await AnnouncedAsync(), "Picked up To do. It is at position 1 of 3 in Columns");
        await PressKeyAsync("ArrowRight");
        await PressKeyAsync(" ");

        await Expect(Page.Locator("#cols-order")).ToHaveTextAsync("doing,todo,done");
        await Expect(Page.Locator("#cols-moved")).ToHaveTextAsync("todo 0>1 Keyboard");
        StringAssert.StartsWith(await AnnouncedAsync(), "Dropped To do at position 2 of 3 in Columns");
    }

    [TestMethod]
    public async Task AfterAReorder_CardsStillMoveBetweenTheColumns()
    {
        await OpenAsync(Url);

        await DragAsync((await BoxAsync(Header("done"))).Centre, (await BoxAsync(Header("todo"))).Centre);
        await Expect(Page.Locator("#cols-order")).ToHaveTextAsync("done,todo,doing");

        await DragAsync(await CentreOfAsync("cols-c1", "B"), (await ListBoxAsync("cols-c2")).Centre);

        await AssertLabelsAsync("cols-c2", ["B"]);
        await Expect(Page.Locator("#cols-cards")).ToContainTextAsync("B:done");
    }

    [TestMethod]
    public async Task AColumnCollapses_ToItsHeader_AndExpandsAgain()
    {
        await OpenAsync(Url);

        await Expect(Toggle("todo")).ToHaveAttributeAsync("aria-label", "Collapse To do");
        await Toggle("todo").ClickAsync();

        await Expect(Page.Locator("#cols-toggled")).ToHaveTextAsync("todo:True");
        var column = Page.Locator("#cols [data-bit-kbn-column='todo']");
        await Expect(column).ToHaveClassAsync(HasClass("bit-kbn-cps"));
        await Expect(Page.Locator("#cols-c0")).ToHaveCountAsync(0);
        await Expect(column.Locator(".bit-kbn-cnt")).ToHaveTextAsync("2");
        await Expect(Toggle("todo")).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Toggle("todo")).ToHaveAttributeAsync("aria-label", "Expand To do");

        // A collapsed column is narrow.
        var collapsed = await BoxAsync(column);
        var expanded = await BoxAsync(Page.Locator("#cols [data-bit-kbn-column='doing']"));
        Assert.IsTrue(collapsed.Width < expanded.Width / 2, $"A collapsed column is {collapsed.Width}px wide, an expanded one {expanded.Width}px.");

        await Toggle("todo").ClickAsync();
        await Expect(Page.Locator("#cols-toggled")).ToHaveTextAsync("todo:False");
        await AssertLabelsAsync("cols-c0", ["A", "C"]);
    }

    [TestMethod]
    [DataRow(" ")]
    [DataRow("Enter")]
    public async Task TheToggle_TakesItsKeys_WithoutPickingTheColumnUp(string key)
    {
        await OpenAsync(Url);

        await Toggle("todo").FocusAsync();
        await PressKeyAsync(key);

        await Expect(Page.Locator("#cols-toggled")).ToHaveTextAsync("todo:True");
        await Expect(Page.Locator("#cols [data-bit-kbn-column='todo']")).ToHaveClassAsync(HasClass("bit-kbn-cps"));
        // No drag of the columns started: nothing picked up, nothing said, and the focus stays on the button.
        await Expect(Page.Locator("#cols-cols > .bit-srt-chs")).ToHaveCountAsync(0);
        Assert.IsFalse((await AnnouncedAsync()).StartsWith("Picked up", StringComparison.Ordinal), "The column was picked up.");
        await Expect(Toggle("todo")).ToBeFocusedAsync();
        await Expect(Page.Locator("#cols-order")).ToHaveTextAsync("todo,doing,done");
    }

    [TestMethod]
    public async Task Axe_AReorderableBoard_WithAColumnCollapsedAndOnePickedUp_HasNoWcagAOrAAViolation()
    {
        await OpenAsync(Url);

        await AssertNoAxeViolationsAsync("#columns");

        await Toggle("done").ClickAsync();
        await Expect(Page.Locator("#cols-toggled")).ToHaveTextAsync("done:True");
        await AssertNoAxeViolationsAsync("#columns");

        await ColumnItem("doing").FocusAsync();
        await PressKeyAsync(" ");
        await AssertNoAxeViolationsAsync("#columns");
        await PressKeyAsync("Escape");
    }
}
