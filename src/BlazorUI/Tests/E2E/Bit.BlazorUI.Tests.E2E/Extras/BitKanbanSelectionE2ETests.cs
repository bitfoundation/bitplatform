namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitKanban's selection and WIP limits (BL-52 PR 2) on /e2e/kanban/selection, in every engine: cards selected by
/// clicks in two columns making up the board's selection; a selection dragged by the mouse and moved from the keyboard,
/// landing together; a column over its soft limit marked, counted and announced while it takes the card; a strict
/// limit refusing it; and axe scans of a selection and of a column over its limit.
/// </summary>
/// <remarks>
/// Each board's columns are the lists &lt;id&gt;-c0 (To do: A, C) and &lt;id&gt;-c1 (Doing, or In progress with a limit
/// of two: B, D); the MultiDrag board has a third, sel-c2 (Done: empty).
/// </remarks>
[TestClass]
[E2ERetry]
[DoNotParallelize]
public class BitKanbanSelectionE2ETests : BitSortableE2ETestBase
{
    private const string Url = "/e2e/kanban/selection";

    [TestMethod]
    public async Task Clicks_InTwoColumns_AreTheBoardsSelection()
    {
        await OpenAsync(Url);

        await Item("sel-c1", "D").ClickAsync();
        await Item("sel-c0", "A").ClickAsync();
        await WaitForQuietAsync();

        await Expect(Page.Locator("#sel-selected")).ToHaveTextAsync("A,D");
        await Expect(Item("sel-c0", "A")).ToHaveClassAsync(HasClass("bit-srt-sel"));
        await Expect(Item("sel-c1", "D")).ToHaveClassAsync(HasClass("bit-srt-sel"));
    }

    [TestMethod]
    public async Task Mouse_ASelectionDraggedTogether_LandsTogether()
    {
        await OpenAsync(Url);

        await Item("sel-c0", "A").ClickAsync();
        await Item("sel-c0", "C").ClickAsync();
        await WaitForQuietAsync();
        await DragAsync(await CentreOfAsync("sel-c0", "A"), (await ListBoxAsync("sel-c2")).Centre);

        // Together, where the first of them was: an empty column has no card to put them before.
        await AssertLabelsAsync("sel-c2", ["A", "C"]);
        await Expect(Page.Locator("#sel-order")).ToHaveTextAsync("A:done,C:done,B:doing,D:doing");
        await Expect(Page.Locator("#sel-moved")).ToHaveTextAsync("A,C");
    }

    [TestMethod]
    public async Task Keyboard_ASelectionMovedTogether_LandsTogether()
    {
        await OpenAsync(Url);

        await Item("sel-c0", "A").FocusAsync();
        await PressKeyAsync("Shift+Space");
        await PressKeyAsync("ArrowDown");
        await PressKeyAsync("Shift+Space");
        await Expect(Page.Locator("#sel-selected")).ToHaveTextAsync("A,C");

        await PressKeyAsync(" ");
        await PressKeyAsync("ArrowRight");
        await PressKeyAsync(" ");

        await Expect(Page.Locator("#sel-moved")).ToHaveTextAsync("A,C");
        await Expect(Page.Locator("#sel-order")).ToContainTextAsync("A:doing");
        await Expect(Page.Locator("#sel-order")).ToContainTextAsync("C:doing");
    }

    [TestMethod]
    public async Task ASoftLimit_TakesTheCard_AndSaysTheColumnIsOverIt()
    {
        await OpenAsync(Url);

        var counts = Page.Locator("#soft .bit-kbn-cnt");
        await Expect(counts.Nth(1)).ToHaveTextAsync("2 / 2");
        await Expect(Page.Locator("#soft .bit-kbn-ovl")).ToHaveCountAsync(0);

        await DragAsync(await CentreOfAsync("soft-c0", "A"), await CentreOfAsync("soft-c1", "D"));

        await Expect(Page.Locator("#soft-order")).ToHaveTextAsync("B:doing,C:todo,A:doing,D:doing");
        await Expect(counts.Nth(1)).ToHaveTextAsync("3 / 2");
        var over = Page.Locator("#soft .bit-kbn-ovl");
        await Expect(over).ToHaveCountAsync(1);
        await Expect(over).ToHaveAttributeAsync("aria-label", "In progress. In progress is over its limit of 2 cards.");
        StringAssert.EndsWith(await AnnouncedAsync(), "In progress is over its limit of 2 cards.");
    }

    [TestMethod]
    public async Task AStrictLimit_RefusesTheCard()
    {
        await OpenAsync(Url);

        await DragAsync(await CentreOfAsync("strict-c0", "A"), await CentreOfAsync("strict-c1", "D"));

        await Expect(Page.Locator("#strict-order")).ToHaveTextAsync("A:todo,B:doing,C:todo,D:doing");
        await AssertLabelsAsync("strict-c1", ["B", "D"]);
        await Expect(Page.Locator("#strict .bit-kbn-ovl")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task Axe_ASelectionAndAColumnOverItsLimit_HaveNoWcagAOrAAViolation()
    {
        await OpenAsync(Url);

        await Item("sel-c0", "A").ClickAsync();
        await Item("sel-c1", "B").ClickAsync();
        await WaitForQuietAsync();
        await AssertNoAxeViolationsAsync("#selection");

        await DragAsync(await CentreOfAsync("soft-c0", "A"), await CentreOfAsync("soft-c1", "D"));
        await Expect(Page.Locator("#soft .bit-kbn-ovl")).ToHaveCountAsync(1);
        await AssertNoAxeViolationsAsync("#soft-limit");
    }
}
