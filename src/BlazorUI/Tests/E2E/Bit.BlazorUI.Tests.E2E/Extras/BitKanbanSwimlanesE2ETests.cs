namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitKanban's swimlanes (BL-52 PR 4) on /e2e/kanban/swimlanes, in every engine: a card dragged by the mouse into a cell
/// of another column and lane, and moved from the keyboard down into the lane below, its column and lane changed and the
/// move announced in the cell's name; a swimlane collapsed to its header and expanded again; the columns reordered by
/// their headers, every lane's cells following; and axe scans of the board, with a lane collapsed and a card picked up.
/// </summary>
/// <remarks>
/// The cells are the lists sl-c0 (To do, Team A: A), sl-c1 (Doing, Team A: B), sl-c2 (Done, Team A), sl-c3 (To do,
/// Team B: C), sl-c4 (Doing, Team B) and sl-c5 (Done, Team B: D); the columns' headers are the list sl-cols.
/// </remarks>
[TestClass]
[E2ERetry]
[DoNotParallelize]
public class BitKanbanSwimlanesE2ETests : BitSortableE2ETestBase
{
    private const string Url = "/e2e/kanban/swimlanes";

    private ILocator Lane(string lane) => Page.Locator($"#sl [data-bit-kbn-swimlane='{lane}']");

    private ILocator LaneToggle(string lane) => Lane(lane).Locator(".bit-kbn-lhd .bit-kbn-tgl");

    private ILocator ColumnItem(string column) => Page.Locator("#sl-cols > [data-bit-srt-item]").Filter(new() { Has = Page.Locator($"[data-bit-kbn-column='{column}']") });

    private Task<string[]> CellOrderAsync(string lane) => Lane(lane).Locator(".bit-kbn-cel")
        .EvaluateAllAsync<string[]>("cells => cells.map(c => c.getAttribute('data-bit-kbn-column'))");

    [TestMethod]
    public async Task Mouse_DragsACard_IntoAnotherColumnAndLane()
    {
        await OpenAsync(Url);

        await DragAsync(await CentreOfAsync("sl-c0", "A"), (await ListBoxAsync("sl-c4")).Centre);

        await AssertLabelsAsync("sl-c4", ["A"]);
        await AssertLabelsAsync("sl-c0", []);
        await Expect(Page.Locator("#sl-cards")).ToContainTextAsync("A:doing:b");
        await Expect(Page.Locator("#sl-moved")).ToHaveTextAsync("A todo/a>doing/b Mouse");
    }

    [TestMethod]
    public async Task Keyboard_MovesACard_DownIntoTheLaneBelow_AndSaysWhere()
    {
        await OpenAsync(Url);

        await Item("sl-c0", "A").FocusAsync();
        await PressKeyAsync(" ");
        StringAssert.StartsWith(await AnnouncedAsync(), "Picked up A. It is at position 1 of 1 in To do, Team A");
        // Past the end of its cell, down into the same column of the lane below.
        await PressKeyAsync("ArrowDown");
        await PressKeyAsync(" ");

        await AssertLabelsAsync("sl-c3", ["A", "C"]);
        await Expect(Page.Locator("#sl-cards")).ToContainTextAsync("A:todo:b");
        await Expect(Page.Locator("#sl-moved")).ToHaveTextAsync("A todo/a>todo/b Keyboard");
        StringAssert.StartsWith(await AnnouncedAsync(), "Dropped A at position 1 of 2 in To do, Team B");
    }

    [TestMethod]
    public async Task ASwimlaneCollapses_ToItsHeader_AndExpandsAgain()
    {
        await OpenAsync(Url);

        await Expect(LaneToggle("a")).ToHaveAttributeAsync("aria-label", "Collapse Team A");
        await LaneToggle("a").ClickAsync();

        await Expect(Page.Locator("#sl-toggled")).ToHaveTextAsync("a:True");
        await Expect(Lane("a")).ToHaveClassAsync(HasClass("bit-kbn-lcp"));
        await Expect(Page.Locator("#sl-c0")).ToHaveCountAsync(0);
        await Expect(Lane("a").Locator(".bit-kbn-lhd .bit-kbn-cnt")).ToHaveTextAsync("2");
        await Expect(LaneToggle("a")).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(LaneToggle("a")).ToHaveAttributeAsync("aria-label", "Expand Team A");

        await LaneToggle("a").ClickAsync();
        await Expect(Page.Locator("#sl-toggled")).ToHaveTextAsync("a:False");
        await AssertLabelsAsync("sl-c0", ["A"]);
        await AssertLabelsAsync("sl-c1", ["B"]);
    }

    [TestMethod]
    public async Task AColumnMovedByItsHeader_TakesItsCellsInEveryLane_AndCardsStillMove()
    {
        await OpenAsync(Url);

        await ColumnItem("todo").FocusAsync();
        await PressKeyAsync(" ");
        await PressKeyAsync("ArrowRight");
        await PressKeyAsync(" ");

        await Expect(Page.Locator("#sl-order")).ToHaveTextAsync("doing,todo,done");
        CollectionAssert.AreEqual(new[] { "doing", "todo", "done" }, await CellOrderAsync("a"));
        CollectionAssert.AreEqual(new[] { "doing", "todo", "done" }, await CellOrderAsync("b"));
        // The cells line up under their headers.
        var header = await BoxAsync(Page.Locator("#sl-cols [data-bit-kbn-column='todo']"));
        var cell = await BoxAsync(Lane("b").Locator("[data-bit-kbn-column='todo']"));
        Assert.IsTrue(Math.Abs(header.X - cell.X) < 1, $"The header is at {header.X}px, the cell under it at {cell.X}px.");

        await DragAsync(await CentreOfAsync("sl-c3", "C"), (await ListBoxAsync("sl-c2")).Centre);
        await AssertLabelsAsync("sl-c2", ["C"]);
        await Expect(Page.Locator("#sl-cards")).ToContainTextAsync("C:done:a");
    }

    [TestMethod]
    public async Task Axe_ABoardOfSwimlanes_WithALaneCollapsedAndACardPickedUp_HasNoWcagAOrAAViolation()
    {
        await OpenAsync(Url);

        await AssertNoAxeViolationsAsync("#swimlanes");

        await LaneToggle("b").ClickAsync();
        await Expect(Page.Locator("#sl-toggled")).ToHaveTextAsync("b:True");
        await AssertNoAxeViolationsAsync("#swimlanes");

        await Item("sl-c0", "A").FocusAsync();
        await PressKeyAsync(" ");
        await AssertNoAxeViolationsAsync("#swimlanes");
        await PressKeyAsync("Escape");
    }
}
