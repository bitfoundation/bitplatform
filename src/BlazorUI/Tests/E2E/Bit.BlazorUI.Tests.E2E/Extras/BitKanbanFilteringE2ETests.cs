namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitKanban's filtering and state (BL-52 PR 5) on /e2e/kanban/filtering, in every engine: the search box showing the
/// cards whose label holds what is typed, the columns counting what they show of what they hold, and Escape clearing it; a
/// card moved among the cards a filter shows, the hidden ones keeping their place; the state saved and restored; and an
/// axe scan of the board searched.
/// </summary>
/// <remarks>
/// The columns' lists are flt-c0 (To do: Apple, Cherry), flt-c1 (Doing: Banana, Date) and flt-c2 (Done, empty); the
/// filter, switched on, shows Apple and Date alone.
/// </remarks>
[TestClass]
[E2ERetry]
[DoNotParallelize]
public class BitKanbanFilteringE2ETests : BitSortableE2ETestBase
{
    private const string Url = "/e2e/kanban/filtering";

    private ILocator SearchBox => Page.Locator("#flt .bit-kbn-sch input");

    private ILocator Count(string column) => Page.Locator($"#flt [data-bit-kbn-column='{column}'] .bit-kbn-cnt");

    private ILocator Column(string column) => Page.Locator($"#flt [data-bit-kbn-column='{column}']");

    private ILocator ColumnItem(string column) => Page.Locator("#flt-cols > [data-bit-srt-item]").Filter(new() { Has = Page.Locator($"[data-bit-kbn-column='{column}']") });

    [TestMethod]
    public async Task TheSearchBox_ShowsTheMatchingCards_AndEscapeClearsIt()
    {
        await OpenAsync(Url);

        await SearchBox.PressSequentiallyAsync("an");

        await Expect(Page.Locator("#flt-search")).ToHaveTextAsync("an");
        await AssertLabelsAsync("flt-c1", ["Banana"]);
        await AssertLabelsAsync("flt-c0", []);
        await Expect(Count("todo")).ToHaveTextAsync("0 of 2");
        await Expect(Count("doing")).ToHaveTextAsync("1 of 2");
        // A column whose cards are all hidden has no results; the empty one stays empty.
        await Expect(Column("todo").Locator(".bit-kbn-nor")).ToHaveCountAsync(1);
        await Expect(Column("done").Locator(".bit-kbn-emp")).ToHaveCountAsync(1);

        await SearchBox.PressAsync("Escape");
        await Expect(Page.Locator("#flt-search")).ToHaveTextAsync("");
        await AssertLabelsAsync("flt-c0", ["Apple", "Cherry"]);
        await Expect(Count("todo")).ToHaveTextAsync("2");
    }

    [TestMethod]
    public async Task AMoveAmongTheCardsAFilterShows_KeepsTheHiddenOnesWhereTheyAre()
    {
        await OpenAsync(Url);

        await Page.Locator("#flt-filter").ClickAsync();
        await AssertLabelsAsync("flt-c0", ["Apple"]);
        await AssertLabelsAsync("flt-c1", ["Date"]);

        // Apple into Doing, and to its top: before Date, the card shown after it.
        await Item("flt-c0", "Apple").FocusAsync();
        await PressKeyAsync(" ");
        await PressKeyAsync("ArrowRight");
        await PressKeyAsync("Home");
        await PressKeyAsync(" ");

        await AssertLabelsAsync("flt-c1", ["Apple", "Date"]);
        // Banana, hidden, keeps its place before them.
        await Expect(Page.Locator("#flt-cards")).ToHaveTextAsync("Banana:doing,Cherry:todo,Apple:doing,Date:doing");
        await Expect(Count("doing")).ToHaveTextAsync("2 of 3");
    }

    [TestMethod]
    public async Task TheState_IsSavedAndRestored()
    {
        await OpenAsync(Url);

        // Done collapsed, moved to the front, and "e" searched for.
        await Column("done").Locator(".bit-kbn-tgl").ClickAsync();
        await ColumnItem("done").FocusAsync();
        await PressKeyAsync(" ");
        await PressKeyAsync("Home");
        await PressKeyAsync(" ");
        await SearchBox.PressSequentiallyAsync("e");
        await Expect(Page.Locator("#flt-search")).ToHaveTextAsync("e");

        await Page.Locator("#flt-save").ClickAsync();
        await Expect(Page.Locator("#flt-state")).ToHaveTextAsync("done,todo,doing|done|e");

        // Changed again, then restored.
        await Column("done").Locator(".bit-kbn-tgl").ClickAsync();
        await SearchBox.PressAsync("Escape");
        await Expect(Column("done")).Not.ToHaveClassAsync(HasClass("bit-kbn-cps"));
        await Page.Locator("#flt-restore").ClickAsync();

        await Expect(Column("done")).ToHaveClassAsync(HasClass("bit-kbn-cps"));
        await Expect(SearchBox).ToHaveValueAsync("e");
        await AssertLabelsAsync("flt-c0", ["Apple", "Cherry"]);
        await AssertLabelsAsync("flt-c1", ["Date"]);
        var order = await Page.Locator("#flt-cols > [data-bit-srt-item] [data-bit-kbn-column]")
            .EvaluateAllAsync<string[]>("columns => columns.map(c => c.getAttribute('data-bit-kbn-column'))");
        CollectionAssert.AreEqual(new[] { "done", "todo", "doing" }, order);
    }

    [TestMethod]
    public async Task Axe_ASearchedAndFilteredBoard_HasNoWcagAOrAAViolation()
    {
        await OpenAsync(Url);

        await AssertNoAxeViolationsAsync("#filtering");

        await SearchBox.PressSequentiallyAsync("an");
        await Expect(Page.Locator("#flt-search")).ToHaveTextAsync("an");
        await AssertNoAxeViolationsAsync("#filtering");
    }
}
