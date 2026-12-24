using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bit.BlazorUI.Tests.Components.Extras.Sortable;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.Kanban;

/// <summary>
/// BitKanban (BL-52): the app's flat list of cards shown in the columns their key names, each column a BitSortable of
/// one group; a drag - driven as the browser layer reports one, through the columns' sortables - moving the card in the
/// app's list among the cards of its new column, changing its column through SetColumnKey and OnMove, and raising
/// ItemsChanged after them; and the board's markup.
/// </summary>
[TestClass]
public class BitKanbanTests : BitSortableTestContext
{
    private sealed class Card(string title, string status, string team = "")
    {
        public string Title { get; } = title;
        public string Status { get; set; } = status;
        public string Team { get; set; } = team;
        public override string ToString() => Title;
        // Equal by title, as a card made again from data is: the board still tells the instances apart.
        public override bool Equals(object? obj) => obj is Card other && other.Title == Title;
        public override int GetHashCode() => Title.GetHashCode(StringComparison.Ordinal);
    }

    private static readonly BitKanbanColumn[] Columns =
    [
        new() { Key = "todo", Title = "To do" },
        new() { Key = "doing", Title = "Doing" },
        new() { Key = "done" },
    ];

    // A (todo), B (doing), C (todo), D (doing), E (an unknown column).
    private static List<Card> Cards() => [new("A", "todo"), new("B", "doing"), new("C", "todo"), new("D", "doing"), new("E", "lost")];

    private IRenderedComponent<BitKanban<Card>> RenderBoard(List<Card> cards, Action<ComponentParameterCollectionBuilder<BitKanban<Card>>>? extra = null)
        => Render<BitKanban<Card>>(p =>
        {
            p.Add(c => c.Items, cards);
            p.Add(c => c.Columns, Columns);
            p.Add(c => c.ColumnKey, c => c.Status);
            extra?.Invoke(p);
        });

    private static IRenderedComponent<BitSortable<Card>> Column(IRenderedComponent<BitKanban<Card>> board, int index)
        => board.FindComponents<BitSortable<Card>>()[index];

    [TestMethod]
    public void TheCardsAreShownInTheColumnsTheirKeysName_InTheListsOrder()
    {
        var board = RenderBoard(Cards());

        var root = board.Find(".bit-kbn");
        Assert.AreEqual("group", root.GetAttribute("role"));

        var columns = board.FindAll(".bit-kbn-col");
        Assert.AreSequenceEqual(["To do", "Doing", "done"], columns.Select(c => c.GetAttribute("aria-label")).ToList());
        Assert.AreSequenceEqual(["To do", "Doing", "done"], board.FindAll(".bit-kbn-ttl").Select(t => t.TextContent).ToList());
        Assert.AreSequenceEqual(["2", "2", "0"], board.FindAll(".bit-kbn-cnt").Select(t => t.TextContent).ToList());

        Assert.AreEqual("A,C", Labels(Column(board, 0)));
        Assert.AreEqual("B,D", Labels(Column(board, 1)));
        Assert.AreEqual("", Labels(Column(board, 2)));
        // A card whose key names no column is in none.
        Assert.IsFalse(board.Markup.Contains(">E<", StringComparison.Ordinal));

        // Every column's list is of one group, named by the column for screen readers.
        var lists = board.FindComponents<BitSortable<Card>>();
        Assert.IsNotNull(lists[0].Instance.Group);
        Assert.IsTrue(lists.All(l => l.Instance.Group == lists[0].Instance.Group), "One group for the board.");
        Assert.AreSequenceEqual(["To do", "Doing", "done"], lists.Select(l => l.Instance.AriaLabel).ToList());
    }

    [TestMethod]
    public async Task AMoveIntoAnotherColumn_PutsTheCardAmongItsCards_AndChangesItsColumn()
    {
        var cards = Cards();
        var raised = new List<string>();
        BitKanbanMoveEventArgs<Card>? moved = null;
        var board = RenderBoard(cards, p =>
        {
            p.Add(c => c.SetColumnKey, (card, key) => { raised.Add("SetColumnKey"); card.Status = key; });
            p.Add(c => c.OnMove, e => { raised.Add("OnMove"); moved = e; });
            p.Add(c => c.ItemsChanged, _ => raised.Add("ItemsChanged"));
        });

        // A, from the top of To do, to between B and D in Doing.
        await DragStartAsync(Column(board, 0), "A");
        await DragOverAsync(Column(board, 1), 1);
        await DropAsync(Column(board, 1));

        Assert.AreEqual("doing", cards.Single(c => c.Title == "A").Status);
        // Before D, the card it now precedes in its column.
        Assert.AreSequenceEqual(["B", "C", "A", "D", "E"], cards.Select(c => c.Title).ToList());
        Assert.AreSequenceEqual(["SetColumnKey", "OnMove", "ItemsChanged"], raised);

        Assert.IsNotNull(moved);
        Assert.AreEqual("A", moved.Item.Title);
        Assert.AreEqual("todo", moved.FromColumn);
        Assert.AreEqual("doing", moved.ToColumn);
        Assert.AreEqual(0, moved.OldIndex);
        Assert.AreEqual(1, moved.NewIndex);
        // A board without swimlanes names none.
        Assert.IsNull(moved.FromSwimlane);
        Assert.IsNull(moved.ToSwimlane);

        Assert.AreEqual("C", Labels(Column(board, 0)));
        Assert.AreEqual("B,A,D", Labels(Column(board, 1)));
        Assert.AreSequenceEqual(["1", "3", "0"], board.FindAll(".bit-kbn-cnt").Select(t => t.TextContent).ToList());
    }

    // A card whose template renders a component is drawn behind a gate of its own, so a render of the board - a column
    // collapsed or a drag that ends where it started - does not draw the app's template again for every card of it.
    [TestMethod]
    public async Task TheCardsAreDrawnAgain_OnlyWhenThePageOrADropMayHaveChangedThem()
    {
        var cards = Cards();
        var drawn = new List<string>();
        string[] Take() { string[] all = [.. drawn]; drawn.Clear(); return all; }
        var board = RenderBoard(cards, p =>
        {
            p.Add(c => c.Collapsible, true);
            p.Add(c => c.ShowSearchBox, true);
            p.Add(c => c.SetColumnKey, (card, key) => card.Status = key);
            p.Add(c => c.ItemTemplate, card => builder => { drawn.Add(card.Title); builder.AddContent(0, $"{card.Title}/{card.Status}"); builder.OpenComponent<BitIcon>(1); builder.CloseComponent(); });
        });
        // The first card's template is run once more, to find out whether it renders a component.
        CollectionAssert.AreEquivalent(new[] { "A", "B", "C", "D" }, Take().Distinct().ToArray());
        Assert.HasCount(4, board.FindComponents<_BitItemGate<BitItemState<Card>>>());

        // A column collapsed: the board is drawn again, the cards that stay are not.
        board.FindAll(".bit-kbn-tgl")[1].Click();
        Assert.AreEqual("false", board.FindAll(".bit-kbn-tgl")[1].GetAttribute("aria-expanded"));
        Assert.IsEmpty(Take());
        board.FindAll(".bit-kbn-tgl")[1].Click();
        CollectionAssert.AreEquivalent(new[] { "B", "D" }, Take(), "The column's cards are back.");

        // A card picked up and put back where it was.
        await DragStartAsync(Column(board, 0), "A/todo");
        await EndAsync(Column(board, 0), "cancel");
        Assert.IsEmpty(Take());

        // A drop changes the card's key, which its template shows, bound by the page or not.
        await DragStartAsync(Column(board, 0), "A/todo");
        await DragOverAsync(Column(board, 1), 1);
        await DropAsync(Column(board, 1));
        CollectionAssert.IsSubsetOf(new[] { "A" }, Take());
        StringAssert.Contains(board.Markup, "A/doing");
        Assert.IsFalse(board.Markup.Contains("A/todo", StringComparison.Ordinal));

        // A card edited in place shows with the page's next render.
        cards.Single(c => c.Title == "D").Team = "x";
        board.Render(p => p.Add(c => c.AriaLabel, "again"));
        CollectionAssert.AreEquivalent(new[] { "A", "B", "C", "D" }, Take());

        // A search draws the cards it brings back, once the typing pauses.
        board.Find(".bit-kbn-sch input").Input("B");
        board.WaitForAssertion(() => Assert.AreEqual("B/doing", Labels(Column(board, 1))));
        Assert.IsEmpty(Take());
    }

    // A gate is a component per card, which costs more than it saves on a card of elements and text: such a card is drawn
    // with its list, and shows what a drop or the page changed all the same.
    [TestMethod]
    public async Task CardsOfElementsAndText_AreDrawnWithoutAComponentEach()
    {
        Assert.IsEmpty(RenderBoard(Cards()).FindComponents<_BitItemGate<BitItemState<Card>>>());

        var cards = Cards();
        var board = RenderBoard(cards, p =>
        {
            p.Add(c => c.SetColumnKey, (card, key) => card.Status = key);
            p.Add(c => c.ItemTemplate, card => builder => { builder.OpenElement(0, "b"); builder.AddContent(1, $"{card.Title}/{card.Status}{card.Team}"); builder.CloseElement(); });
        });
        Assert.IsEmpty(board.FindComponents<_BitItemGate<BitItemState<Card>>>());

        await DragStartAsync(Column(board, 0), "A/todo");
        await DragOverAsync(Column(board, 1), 1);
        await DropAsync(Column(board, 1));
        Assert.AreEqual("B/doing,A/doing,D/doing", Labels(Column(board, 1)));

        cards.Single(c => c.Title == "D").Team = "+x";
        board.Render(p => p.Add(c => c.AriaLabel, "again"));
        Assert.AreEqual("B/doing,A/doing,D/doing+x", Labels(Column(board, 1)));
    }

    [TestMethod]
    public async Task AMoveToTheEndOrIntoAnEmptyColumn_KeepsTheOtherCardsInOrder()
    {
        var cards = Cards();
        var board = RenderBoard(cards, p => p.Add(c => c.SetColumnKey, (card, key) => card.Status = key));

        // C into the empty Done column.
        await DragStartAsync(Column(board, 0), "C");
        await DragOverAsync(Column(board, 2), 0);
        await DropAsync(Column(board, 2));
        Assert.AreEqual("done", cards.Single(c => c.Title == "C").Status);
        Assert.AreSequenceEqual(["A", "B", "C", "D", "E"], cards.Select(c => c.Title).ToList());

        // A to the end of Doing: after D, the card it now follows.
        await DragStartAsync(Column(board, 0), "A");
        await DragOverAsync(Column(board, 1), 2);
        await DropAsync(Column(board, 1));
        Assert.AreSequenceEqual(["B", "C", "D", "A", "E"], cards.Select(c => c.Title).ToList());
        Assert.AreEqual("B,D,A", Labels(Column(board, 1)));
    }

    [TestMethod]
    public async Task AMoveWithinAColumn_ReordersTheList_AndTheColumnIsTheApps()
    {
        var cards = Cards();
        BitKanbanMoveEventArgs<Card>? moved = null;
        // No SetColumnKey: OnMove is where the app changes the column.
        var board = RenderBoard(cards, p => p.Add(c => c.OnMove, e => { e.Item.Status = e.ToColumn; moved = e; }));

        await DragStartAsync(Column(board, 1), "D");
        await DragOverAsync(Column(board, 1), 0);
        await DropAsync(Column(board, 1));

        Assert.AreEqual(5, cards.Count);
        Assert.AreEqual("D,B", Labels(Column(board, 1)));
        Assert.IsTrue(cards.IndexOf(cards.Single(c => c.Title == "D")) < cards.IndexOf(cards.Single(c => c.Title == "B")));
        Assert.AreEqual("doing", moved!.FromColumn);
        Assert.AreEqual("doing", moved.ToColumn);
        Assert.AreEqual(1, moved.OldIndex);
        Assert.AreEqual(0, moved.NewIndex);
    }

    [TestMethod]
    public async Task ACanceledDrag_ChangesNothing()
    {
        var cards = Cards();
        var raised = 0;
        var board = RenderBoard(cards, p => p.Add(c => c.OnMove, _ => raised++));

        await DragStartAsync(Column(board, 0), "A");
        await DragOverAsync(Column(board, 1), 0);
        await EndAsync(Column(board, 1), "cancel");

        Assert.AreEqual(0, raised);
        Assert.AreSequenceEqual(["A", "B", "C", "D", "E"], cards.Select(c => c.Title).ToList());
        Assert.AreEqual("A,C", Labels(Column(board, 0)));
    }

    [TestMethod]
    public void ABoardWhoseCardsAreNoTabStops_IsOneItself_SoTheKeyboardCanScrollIt()
    {
        // A board the user can drag on has cards to tab to, and takes no tab stop of its own.
        var enabled = RenderBoard(Cards());
        Assert.IsFalse(enabled.Find(".bit-kbn").HasAttribute("tabindex"));

        // Disabled, its cards are no tab stops: the board, which scrolls the columns sideways, takes one.
        var disabled = RenderBoard(Cards(), p => p.Add(c => c.Disabled, true));
        Assert.AreEqual("0", disabled.Find(".bit-kbn").GetAttribute("tabindex"));

        // Under a search box the body is what scrolls, so the body takes it.
        var searchable = RenderBoard(Cards(), p =>
        {
            p.Add(c => c.Disabled, true);
            p.Add(c => c.ShowSearchBox, true);
        });
        Assert.IsFalse(searchable.Find(".bit-kbn").HasAttribute("tabindex"));
        Assert.AreEqual("0", searchable.Find(".bit-kbn-bdy").GetAttribute("tabindex"));

        // An app's TabIndex wins on the board.
        var own = RenderBoard(Cards(), p =>
        {
            p.Add(c => c.Disabled, true);
            p.Add(c => c.TabIndex, "-1");
        });
        Assert.AreEqual("-1", own.Find(".bit-kbn").GetAttribute("tabindex"));
    }

    [TestMethod]
    public async Task ADisabledBoard_OrAReadOnlyList_MovesNoCard()
    {
        var cards = Cards();
        var raised = 0;
        var disabled = RenderBoard(cards, p =>
        {
            p.Add(c => c.Disabled, true);
            p.Add(c => c.SetColumnKey, (card, key) => card.Status = key);
            p.Add(c => c.OnMove, _ => raised++);
        });
        Assert.IsTrue(disabled.FindComponents<BitSortable<Card>>().All(l => l.Instance.Disabled));
        await AttemptMoveAsync(disabled);
        Assert.AreSequenceEqual(["A", "B", "C", "D", "E"], cards.Select(c => c.Title).ToList());
        Assert.AreEqual("todo", cards[0].Status);

        var readOnlyCards = Cards().ToArray();
        var readOnly = Render<BitKanban<Card>>(p =>
        {
            p.Add(c => c.Items, readOnlyCards);
            p.Add(c => c.Columns, Columns);
            p.Add(c => c.ColumnKey, c => c.Status);
            p.Add(c => c.SetColumnKey, (card, key) => card.Status = key);
            p.Add(c => c.OnMove, _ => raised++);
        });
        Assert.IsTrue(readOnly.FindComponents<BitSortable<Card>>().All(l => l.Instance.Disabled));
        await AttemptMoveAsync(readOnly);
        Assert.AreSequenceEqual(["A", "B", "C", "D", "E"], readOnlyCards.Select(c => c.Title).ToList());
        Assert.AreEqual("todo", readOnlyCards[0].Status);

        Assert.AreEqual(0, raised);

        // A, from To do into Doing: the drag is refused, and neither column changes.
        async Task AttemptMoveAsync(IRenderedComponent<BitKanban<Card>> board)
        {
            Assert.IsNull(await DragStartAsync(Column(board, 0), "A"));
            await DragOverAsync(Column(board, 1), 1);
            await DropAsync(Column(board, 1));
            Assert.AreEqual("A,C", Labels(Column(board, 0)));
            Assert.AreEqual("B,D", Labels(Column(board, 1)));
        }
    }

    [TestMethod]
    public async Task ARenderDuringADrag_KeepsTheDragsOrder_AndReplacedCardsAreShown()
    {
        var cards = Cards();
        var board = RenderBoard(cards, p => p.Add(c => c.SetColumnKey, (card, key) => card.Status = key));

        // D reordered live above B; the page renders again with the same cards meanwhile.
        await DragStartAsync(Column(board, 1), "D");
        await DragOverAsync(Column(board, 1), 0);
        board.Render(p => p.Add(c => c.Items, cards));
        Assert.AreEqual("D,B", Labels(Column(board, 1)));
        await DropAsync(Column(board, 1));
        Assert.AreEqual("D,B", Labels(Column(board, 1)));

        // The page loads its cards again: a new instance of C, of the same title, replaces the one shown.
        var reloaded = cards.Select(c => c.Title == "C" ? new Card("C", "todo") : c).ToList();
        board.Render(p => p.Add(c => c.Items, reloaded));
        Assert.AreSame(reloaded.Single(c => c.Title == "C"), Column(board, 0).Instance.Items![1]);
    }

    [TestMethod]
    public async Task Selecting_InSeveralColumns_IsTheBoardsSelection_InTheListsOrder()
    {
        var cards = Cards();
        IReadOnlyCollection<Card>? selected = null;
        var board = RenderBoard(cards, p =>
        {
            p.Add(c => c.MultiDrag, true);
            p.Add(c => c.SelectedItemsChanged, s => selected = s);
        });

        await ClickAsync(Column(board, 0), "C");
        await ClickAsync(Column(board, 1), "B");
        await ClickAsync(Column(board, 0), "A");

        Assert.IsNotNull(selected);
        Assert.AreSequenceEqual(["A", "B", "C"], selected.Select(c => c.Title).ToList());
        Assert.AreEqual("A,C", LabelsWithClass(Column(board, 0), "bit-srt-sel"));
        Assert.AreEqual("B", LabelsWithClass(Column(board, 1), "bit-srt-sel"));

        // The page sets it: each column shows its part.
        board.Render(p => p.Add(c => c.SelectedItems, [cards[3]]));
        Assert.AreEqual("", LabelsWithClass(Column(board, 0), "bit-srt-sel"));
        Assert.AreEqual("D", LabelsWithClass(Column(board, 1), "bit-srt-sel"));
    }

    [TestMethod]
    public async Task ASelectionDraggedTogether_MovesAsOneBlock_AndEveryCardsColumnChanges()
    {
        var cards = Cards();
        BitKanbanMoveEventArgs<Card>? moved = null;
        var board = RenderBoard(cards, p =>
        {
            p.Add(c => c.MultiDrag, true);
            p.Add(c => c.SelectedItems, [cards[0], cards[2]]);
            p.Add(c => c.SetColumnKey, (card, key) => card.Status = key);
            p.Add(c => c.OnMove, e => moved = e);
        });

        // A and C, from To do, to the top of Doing.
        await DragStartAsync(Column(board, 0), "A");
        await DragOverAsync(Column(board, 1), 0);
        await DropAsync(Column(board, 1));

        Assert.AreSequenceEqual(["A", "C", "B", "D", "E"], cards.Select(c => c.Title).ToList());
        Assert.IsTrue(cards.Take(4).All(c => c.Status == "doing"));
        Assert.AreEqual("A,C,B,D", Labels(Column(board, 1)));
        Assert.AreEqual("", Labels(Column(board, 0)));
        Assert.IsNotNull(moved);
        Assert.AreEqual("A", moved.Item.Title);
        Assert.AreSequenceEqual(["A", "C"], moved.Items.Select(c => c.Title).ToList());
    }

    [TestMethod]
    public async Task AColumnOverItsWipLimit_IsMarkedNamedAndAnnounced_ButTakesTheCard()
    {
        var cards = Cards();
        BitKanbanColumn[] limited = [new() { Key = "todo", Title = "To do" }, new() { Key = "doing", Title = "Doing", WipLimit = 2 }];
        var board = Render<BitKanban<Card>>(p =>
        {
            p.Add(c => c.Items, cards);
            p.Add(c => c.Columns, limited);
            p.Add(c => c.ColumnKey, c => c.Status);
            p.Add(c => c.SetColumnKey, (card, key) => card.Status = key);
        });

        Assert.AreSequenceEqual(["2", "2 / 2"], board.FindAll(".bit-kbn-cnt").Select(c => c.TextContent).ToList());
        Assert.IsEmpty(board.FindAll(".bit-kbn-ovl"));
        Assert.IsNull(Column(board, 1).Instance.MaxItems);

        await DragStartAsync(Column(board, 0), "A");
        Assert.IsTrue(await DragOverAsync(Column(board, 1), 0), "A soft limit takes the card.");
        // What the drop answers the browser layer is what it reads out.
        var target = Column(board, 1);
        var announced = await Renderer.Dispatcher.InvokeAsync(() => Zone(target).EndAsync("drop"));

        Assert.AreEqual("3 / 2", board.FindAll(".bit-kbn-cnt")[1].TextContent);
        var column = board.Find(".bit-kbn-ovl");
        Assert.AreEqual("Doing. Doing is over its limit of 2 cards.", column.GetAttribute("aria-label"));
        Assert.IsNotNull(announced);
        StringAssert.StartsWith(announced, "Dropped A at position 1 of 3 in Doing.");
        StringAssert.EndsWith(announced, "Doing is over its limit of 2 cards.");
    }

    [TestMethod]
    public async Task WithStrictWipLimits_AColumnAtItsLimit_RefusesTheCard()
    {
        var cards = Cards();
        BitKanbanColumn[] limited = [new() { Key = "todo", Title = "To do" }, new() { Key = "doing", Title = "Doing", WipLimit = 2 }];
        var board = Render<BitKanban<Card>>(p =>
        {
            p.Add(c => c.Items, cards);
            p.Add(c => c.Columns, limited);
            p.Add(c => c.ColumnKey, c => c.Status);
            p.Add(c => c.StrictWipLimits, true);
            p.Add(c => c.Strings, new BitKanbanStrings { CountWithLimit = "{0} von {1}" });
        });

        Assert.AreEqual(2, Column(board, 1).Instance.MaxItems);
        Assert.AreEqual("2 von 2", board.FindAll(".bit-kbn-cnt")[1].TextContent);

        await DragStartAsync(Column(board, 0), "A");
        Assert.AreEqual(-1, await OverResultAsync(Column(board, 1), 0), "A full column refuses the card.");
        await EndAsync(Column(board, 1), "release");
        Assert.AreEqual("todo", cards[0].Status);
    }

    // The sortable of the columns themselves, and the key it renders a column with.
    private static IRenderedComponent<BitSortable<BitKanbanColumn>> ColumnsList(IRenderedComponent<BitKanban<Card>> board)
        => board.FindComponent<BitSortable<BitKanbanColumn>>();

    private static string ColumnKeyOf(IRenderedComponent<BitSortable<BitKanbanColumn>> list, string column)
        => list.FindAll("[data-bit-srt-item]").Single(e => e.QuerySelector($"[data-bit-kbn-column='{column}']") is not null).GetAttribute("data-bit-srt-key")!;

    private static List<string?> ColumnOrder(IRenderedComponent<BitKanban<Card>> board)
        => board.FindAll(".bit-kbn-col").Select(c => c.GetAttribute("data-bit-kbn-column")).ToList();

    [TestMethod]
    public void TheListsFollowTheBoardToANewId_EachKeepingItsNumber()
    {
        var board = RenderBoard(Cards(), p => p.Add(c => c.Id, "kbn"));

        Assert.AreSequenceEqual(["kbn-c0", "kbn-c1", "kbn-c2"], board.FindComponents<BitSortable<Card>>().Select(l => l.Instance.Id).ToList());

        board.Render(p => p.Add(c => c.Id, "board"));

        Assert.AreSequenceEqual(["board-c0", "board-c1", "board-c2"], board.FindComponents<BitSortable<Card>>().Select(l => l.Instance.Id).ToList());
    }

    [TestMethod]
    public async Task ReorderColumns_MovesAColumnByTheColumnsSortable_AndTheCardsStayInTheirLists()
    {
        var cards = Cards();
        BitKanbanColumnMoveEventArgs? moved = null;
        IEnumerable<BitKanbanColumn>? reordered = null;
        var board = RenderBoard(cards, p =>
        {
            p.Add(c => c.Id, "kbn");
            p.Add(c => c.ReorderColumns, true);
            p.Add(c => c.OnColumnMove, e => moved = e);
            p.Add(c => c.ColumnsChanged, e => reordered = e);
        });

        var list = ColumnsList(board);
        Assert.AreEqual("Columns", list.Instance.AriaLabel);
        Assert.AreEqual(".bit-kbn-hdr", list.Instance.Handle, "A column is dragged by its header.");
        Assert.AreSequenceEqual(["kbn-c0", "kbn-c1", "kbn-c2"], board.FindComponents<BitSortable<Card>>().Select(l => l.Instance.Id).ToList());

        // To do, from the first place to the last: the gap after Done, as the gaps are counted with To do still there.
        await StartByKeyAsync(list, ColumnKeyOf(list, "todo"));
        await DragOverAsync(list, 3);
        await DropAsync(list);

        Assert.AreSequenceEqual(["doing", "done", "todo"], ColumnOrder(board));
        Assert.IsNotNull(moved);
        Assert.AreEqual("todo", moved.Column.Key);
        Assert.AreEqual(0, moved.OldIndex);
        Assert.AreEqual(2, moved.NewIndex);
        Assert.AreSequenceEqual(["doing", "done", "todo"], reordered!.Select(c => c.Key).ToList());

        // Each column keeps its list, its id and its cards.
        var lists = board.FindComponents<BitSortable<Card>>();
        Assert.AreSequenceEqual(["kbn-c1", "kbn-c2", "kbn-c0"], lists.Select(l => l.Instance.Id).ToList());
        Assert.AreEqual("B,D", Labels(lists[0]));
        Assert.AreEqual("A,C", Labels(lists[2]));

        // A page that does not bind the columns keeps the board's order across its renders.
        board.Render(p => p.Add(c => c.Columns, Columns));
        Assert.AreSequenceEqual(["doing", "done", "todo"], ColumnOrder(board));
    }

    [TestMethod]
    public async Task ReorderColumns_AColumnSetReplacedDuringAColumnDrag_EndsTheDrag_WithoutPuttingARemovedColumnBack()
    {
        var moves = new List<string>();
        var board = RenderBoard(Cards(), p =>
        {
            p.Add(c => c.Id, "kbn");
            p.Add(c => c.ReorderColumns, true);
            p.Add(c => c.OnColumnMove, e => moves.Add($"{e.Column.Key} {e.OldIndex}>{e.NewIndex}"));
            p.Add(c => c.ColumnsChanged, e => moves.Add(string.Join(",", e.Select(c => c.Key))));
        });

        // The same columns handed again keep the drag, which cancels as it always does.
        var list = ColumnsList(board);
        await StartByKeyAsync(list, ColumnKeyOf(list, "todo"));
        await DragOverAsync(list, 3);
        board.Render(p => p.Add(c => c.Columns, Columns.ToArray()));
        Assert.IsNotNull(Coordinator.Context, "The drag goes on.");
        Assert.AreSame(list.Instance, ColumnsList(board).Instance);
        await EndAsync(list, "cancel");
        Assert.AreSequenceEqual(["todo", "doing", "done"], ColumnOrder(board));
        Assert.IsEmpty(moves);

        // Other columns handed during the drag end it with its list, and the column it moved, gone, stays gone.
        await StartByKeyAsync(list, ColumnKeyOf(list, "todo"));
        await DragOverAsync(list, 3);
        var gone = Zone(list);
        board.Render(p => p.Add(c => c.Columns, Columns.Skip(1).ToArray()));
        Assert.IsNull(Coordinator.Context, "The drag ended with its list.");
        // The browser's cancel of that drag, arriving late, finds nothing to put back.
        await Renderer.Dispatcher.InvokeAsync(() => gone.EndAsync("cancel"));
        Assert.AreSequenceEqual(["doing", "done"], ColumnOrder(board));
        Assert.IsEmpty(moves);

        // The new list drags as the old one did.
        list = ColumnsList(board);
        await StartByKeyAsync(list, ColumnKeyOf(list, "done"));
        await DragOverAsync(list, 0);
        await DropAsync(list);
        Assert.AreSequenceEqual(["done", "doing"], ColumnOrder(board));
        Assert.AreSequenceEqual(["done 1>0", "done,doing"], moves);
    }

    [TestMethod]
    public async Task Collapsible_ColumnsCollapseToTheirHeader_AndExpandAgain()
    {
        BitKanbanColumn[] columns = [new() { Key = "todo", Title = "To do" }, new() { Key = "doing", Title = "Doing" }];
        var toggled = new List<string>();
        var board = Render<BitKanban<Card>>(p =>
        {
            p.Add(c => c.Items, Cards());
            p.Add(c => c.Columns, columns);
            p.Add(c => c.ColumnKey, c => c.Status);
            p.Add(c => c.Collapsible, true);
            p.Add(c => c.OnColumnToggle, c => toggled.Add($"{c.Key}:{c.Collapsed}"));
        });

        var toggle = board.FindAll(".bit-kbn-tgl")[0];
        Assert.AreEqual("Collapse To do", toggle.GetAttribute("aria-label"));
        Assert.AreEqual("true", toggle.GetAttribute("aria-expanded"));

        await toggle.ClickAsync(new());

        Assert.IsTrue(columns[0].Collapsed);
        Assert.AreSequenceEqual(["todo:True"], toggled);
        var collapsed = board.Find(".bit-kbn-col.bit-kbn-cps");
        Assert.AreEqual("todo", collapsed.GetAttribute("data-bit-kbn-column"));
        // Its header stays, with its count; its cards and their list go.
        Assert.AreEqual("2", collapsed.QuerySelector(".bit-kbn-cnt")!.TextContent);
        Assert.AreEqual(1, board.FindComponents<BitSortable<Card>>().Count);
        toggle = board.FindAll(".bit-kbn-tgl")[0];
        Assert.AreEqual("Expand To do", toggle.GetAttribute("aria-label"));
        Assert.AreEqual("false", toggle.GetAttribute("aria-expanded"));

        await toggle.ClickAsync(new());
        Assert.IsFalse(columns[0].Collapsed);
        Assert.AreEqual(2, board.FindComponents<BitSortable<Card>>().Count);
        Assert.AreEqual("A,C", Labels(Column(board, 0)));

        // Reorderable, a column is dragged by its header's content, never by the button beside it.
        board.Render(p => p.Add(c => c.ReorderColumns, true));
        Assert.AreEqual(".bit-kbn-hdc", board.FindComponent<BitSortable<BitKanbanColumn>>().Instance.Handle);
        Assert.IsTrue(board.FindAll(".bit-kbn-tgl").All(b => b.Closest(".bit-kbn-hdc") is null));

        // Disabled, the buttons are too.
        board.Render(p => p.Add(c => c.Disabled, true));
        Assert.IsTrue(board.FindAll(".bit-kbn-tgl").All(b => b.HasAttribute("disabled") && b.GetAttribute("aria-disabled") == "true"));
    }

    [TestMethod]
    public void TheColumnsWords_AreTheStrings()
    {
        BitKanbanColumn[] columns = [new() { Key = "todo", Title = "To do", Collapsed = true }];
        var board = Render<BitKanban<Card>>(p =>
        {
            p.Add(c => c.Items, Cards());
            p.Add(c => c.Columns, columns);
            p.Add(c => c.ColumnKey, c => c.Status);
            p.Add(c => c.Collapsible, true);
            p.Add(c => c.ReorderColumns, true);
            p.Add(c => c.Strings, new BitKanbanStrings { Columns = "Spalten", ExpandColumn = "{0} aufklappen" });
        });

        Assert.AreEqual("Spalten", ColumnsList(board).Instance.AriaLabel);
        Assert.AreEqual("To do aufklappen", board.Find(".bit-kbn-tgl").GetAttribute("aria-label"));
    }

    private static readonly BitKanbanSwimlane[] Lanes = [new() { Key = "a", Title = "Team A" }, new() { Key = "b", Title = "Team B" }];

    // A (To do, a), B (Doing, b), C (To do, b), D (Doing, a), E (an unknown column), F (an unknown lane).
    private static List<Card> LaneCards() =>
        [new("A", "todo", "a"), new("B", "doing", "b"), new("C", "todo", "b"), new("D", "doing", "a"), new("E", "lost", "a"), new("F", "todo", "x")];

    private IRenderedComponent<BitKanban<Card>> RenderLanes(List<Card> cards, Action<ComponentParameterCollectionBuilder<BitKanban<Card>>>? extra = null,
        BitKanbanColumn[]? columns = null, BitKanbanSwimlane[]? lanes = null)
        => Render<BitKanban<Card>>(p =>
        {
            p.Add(c => c.Id, "kbn");
            p.Add(c => c.Items, cards);
            p.Add(c => c.Columns, columns ?? Columns);
            p.Add(c => c.ColumnKey, c => c.Status);
            p.Add(c => c.Swimlanes, lanes ?? Lanes);
            p.Add(c => c.SwimlaneKey, c => c.Team);
            extra?.Invoke(p);
        });

    [TestMethod]
    public void Swimlanes_CutTheBoardIntoRows_OfACellPerColumn()
    {
        var board = RenderLanes(LaneCards());

        Assert.IsTrue(board.Find(".bit-kbn").ClassList.Contains("bit-kbn-swl"));
        // The columns' headers, once, over the lanes, counting the column's cards in every lane.
        Assert.AreSequenceEqual(["todo", "doing", "done"], board.FindAll(".bit-kbn-hrw > .bit-kbn-chd").Select(c => c.GetAttribute("data-bit-kbn-column")).ToList());
        Assert.AreSequenceEqual(["2", "2", "0"], board.FindAll(".bit-kbn-chd .bit-kbn-cnt").Select(c => c.TextContent).ToList());

        // A lane each, named, with its count, and a cell per column named by both.
        var lanes = board.FindAll(".bit-kbn-lan");
        Assert.AreSequenceEqual(["Team A", "Team B"], lanes.Select(l => l.GetAttribute("aria-label")).ToList());
        Assert.AreSequenceEqual(["a", "b"], lanes.Select(l => l.GetAttribute("data-bit-kbn-swimlane")).ToList());
        Assert.AreSequenceEqual(["Team A", "Team B"], board.FindAll(".bit-kbn-ltl").Select(t => t.TextContent).ToList());
        Assert.AreSequenceEqual(["2", "2"], board.FindAll(".bit-kbn-lhd .bit-kbn-cnt").Select(c => c.TextContent).ToList());
        Assert.AreEqual(3, lanes[0].QuerySelectorAll(".bit-kbn-cel").Length);
        Assert.AreEqual("To do, Team A", lanes[0].QuerySelector(".bit-kbn-cel")!.GetAttribute("aria-label"));

        // Every cell is a list of the board's one group, named by its column and lane, with an id of its own.
        var lists = board.FindComponents<BitSortable<Card>>();
        Assert.AreSequenceEqual(["kbn-c0", "kbn-c1", "kbn-c2", "kbn-c3", "kbn-c4", "kbn-c5"], lists.Select(l => l.Instance.Id).ToList());
        Assert.IsTrue(lists.All(l => l.Instance.Group == lists[0].Instance.Group), "One group for the board.");
        Assert.AreSequenceEqual(["To do, Team A", "Doing, Team A", "done, Team A", "To do, Team B", "Doing, Team B", "done, Team B"],
            lists.Select(l => l.Instance.AriaLabel).ToList());
        Assert.AreSequenceEqual(["A", "D", "", "C", "B", ""], lists.Select(Labels).ToList());
        // A card whose lane is none of the board's is in none, as one whose column is none.
        Assert.IsFalse(board.Markup.Contains(">F<", StringComparison.Ordinal));
        Assert.IsFalse(board.Markup.Contains(">E<", StringComparison.Ordinal));

        // Without its key, the board has no lanes.
        board.Render(p => p.Add(c => c.SwimlaneKey, (Func<Card, string>?)null));
        Assert.IsEmpty(board.FindAll(".bit-kbn-lan"));
        Assert.AreEqual("A,C,F", Labels(Column(board, 0)));
    }

    [TestMethod]
    public async Task AMoveIntoAnotherSwimlane_ChangesTheCardsLane_AndItsColumn()
    {
        var cards = LaneCards();
        var raised = new List<string>();
        BitKanbanMoveEventArgs<Card>? moved = null;
        var board = RenderLanes(cards, p =>
        {
            p.Add(c => c.SetColumnKey, (card, key) => { raised.Add("SetColumnKey"); card.Status = key; });
            p.Add(c => c.SetSwimlaneKey, (card, key) => { raised.Add("SetSwimlaneKey"); card.Team = key; });
            p.Add(c => c.OnMove, e => { raised.Add("OnMove"); moved = e; });
            p.Add(c => c.ItemsChanged, _ => raised.Add("ItemsChanged"));
        });

        // A, from To do in Team A, to the top of Doing in Team B: before B.
        await DragStartAsync(Column(board, 0), "A");
        await DragOverAsync(Column(board, 4), 0);
        await DropAsync(Column(board, 4));

        Assert.AreEqual("doing", cards[0].Status);
        Assert.AreEqual("b", cards[0].Team);
        Assert.AreSequenceEqual(["SetColumnKey", "SetSwimlaneKey", "OnMove", "ItemsChanged"], raised);
        Assert.IsNotNull(moved);
        Assert.AreEqual("todo", moved.FromColumn);
        Assert.AreEqual("doing", moved.ToColumn);
        Assert.AreEqual("a", moved.FromSwimlane);
        Assert.AreEqual("b", moved.ToSwimlane);
        Assert.AreEqual(0, moved.NewIndex);
        Assert.AreEqual("", Labels(Column(board, 0)));
        Assert.AreEqual("A,B", Labels(Column(board, 4)));
        Assert.AreSequenceEqual(["1", "3", "0"], board.FindAll(".bit-kbn-chd .bit-kbn-cnt").Select(c => c.TextContent).ToList());
        Assert.AreSequenceEqual(["1", "3"], board.FindAll(".bit-kbn-lhd .bit-kbn-cnt").Select(c => c.TextContent).ToList());

        // Down its column into the other lane, the column stays: only its lane is changed.
        raised.Clear();
        await DragStartAsync(Column(board, 1), "D");
        await DragOverAsync(Column(board, 4), 2);
        await DropAsync(Column(board, 4));
        Assert.AreEqual("b", cards.Single(c => c.Title == "D").Team);
        Assert.AreSequenceEqual(["SetSwimlaneKey", "OnMove", "ItemsChanged"], raised);
        Assert.AreEqual("A,B,D", Labels(Column(board, 4)));
    }

    [TestMethod]
    public async Task WithSwimlanes_AStrictWipLimit_CountsTheColumnInEveryLane()
    {
        var cards = LaneCards();
        BitKanbanColumn[] limited = [new() { Key = "todo", Title = "To do" }, new() { Key = "doing", Title = "Doing", WipLimit = 2 }];
        var board = RenderLanes(cards, p =>
        {
            p.Add(c => c.StrictWipLimits, true);
            p.Add(c => c.SetColumnKey, (card, key) => card.Status = key);
            p.Add(c => c.SetSwimlaneKey, (card, key) => card.Team = key);
        }, columns: limited);

        // Doing holds two cards, one in each lane: neither cell is full on its own, the column is.
        Assert.IsTrue(board.FindComponents<BitSortable<Card>>().All(l => l.Instance.MaxItems is null));
        await DragStartAsync(Column(board, 0), "A");
        Assert.AreEqual(-1, await OverResultAsync(Column(board, 3), 0), "The full column refuses a card from another column.");
        await EndAsync(Column(board, 3), "release");
        Assert.AreEqual("todo", cards[0].Status);

        // A card of the column moves between its lanes: the column's count stays.
        await DragStartAsync(Column(board, 1), "D");
        Assert.IsTrue(await DragOverAsync(Column(board, 3), 0));
        await DropAsync(Column(board, 3));
        Assert.AreEqual("b", cards.Single(c => c.Title == "D").Team);
        Assert.AreEqual("D,B", Labels(Column(board, 3)));
    }

    [TestMethod]
    public async Task Collapsible_SwimlanesCollapseToTheirHeader_AndTheirWordsAreTheStrings()
    {
        var toggled = new List<string>();
        BitKanbanSwimlane[] lanes = [new() { Key = "a", Title = "Team A" }, new() { Key = "b", Title = "Team B" }];
        var board = RenderLanes(LaneCards(), p =>
        {
            p.Add(c => c.Collapsible, true);
            p.Add(c => c.OnSwimlaneToggle, l => toggled.Add($"{l.Key}:{l.Collapsed}"));
            p.Add(c => c.Strings, new BitKanbanStrings { Cell = "{0} ({1})", ExpandSwimlane = "{0} aufklappen" });
        }, columns: [.. Columns.Select(c => new BitKanbanColumn { Key = c.Key, Title = c.Title })], lanes: lanes);

        Assert.AreEqual("To do (Team A)", Column(board, 0).Instance.AriaLabel);
        var toggle = board.Find(".bit-kbn-lhd .bit-kbn-tgl");
        Assert.AreEqual("Collapse Team A", toggle.GetAttribute("aria-label"));
        Assert.AreEqual("true", toggle.GetAttribute("aria-expanded"));

        await toggle.ClickAsync(new());

        Assert.IsTrue(lanes[0].Collapsed);
        Assert.AreSequenceEqual(["a:True"], toggled);
        var lane = board.Find(".bit-kbn-lan.bit-kbn-lcp");
        Assert.AreEqual("a", lane.GetAttribute("data-bit-kbn-swimlane"));
        // Its header stays, with its count; its cells and their lists go.
        Assert.AreEqual("2", lane.QuerySelector(".bit-kbn-cnt")!.TextContent);
        Assert.IsEmpty(lane.QuerySelectorAll(".bit-kbn-cel"));
        Assert.AreEqual(3, board.FindComponents<BitSortable<Card>>().Count);
        toggle = board.Find(".bit-kbn-lhd .bit-kbn-tgl");
        Assert.AreEqual("Team A aufklappen", toggle.GetAttribute("aria-label"));
        Assert.AreEqual("false", toggle.GetAttribute("aria-expanded"));

        // A collapsed column is a narrow strip in every lane, its header above them; its cards are in none.
        await board.Find(".bit-kbn-chd .bit-kbn-tgl").ClickAsync(new());
        Assert.AreEqual(1, board.FindAll(".bit-kbn-chd.bit-kbn-cps").Count);
        Assert.AreEqual(1, board.FindAll(".bit-kbn-cel.bit-kbn-cps").Count);
        Assert.AreEqual(2, board.FindComponents<BitSortable<Card>>().Count);

        // Disabled, every button is too.
        board.Render(p => p.Add(c => c.Disabled, true));
        Assert.IsTrue(board.FindAll(".bit-kbn-tgl").All(b => b.HasAttribute("disabled") && b.GetAttribute("aria-disabled") == "true"));
    }

    [TestMethod]
    public async Task WithSwimlanes_ReorderColumns_MovesTheHeaders_AndEveryLanesCellsFollow()
    {
        var board = RenderLanes(LaneCards(), p =>
        {
            p.Add(c => c.ReorderColumns, true);
            p.Add(c => c.ColumnFooterTemplate, column => $"<u class=\"foot\">{column.Key}</u>");
            p.Add(c => c.SwimlaneHeaderTemplate, lane => $"<i class=\"lane\">{lane.Key}!</i>");
        });

        var list = ColumnsList(board);
        // The columns' sortable holds their headers alone.
        Assert.AreEqual(3, list.FindAll(".bit-kbn-chd").Count);
        Assert.IsEmpty(list.FindAll(".bit-kbn-cel"));
        Assert.AreSequenceEqual(["a!", "b!"], board.FindAll(".bit-kbn-lhd .lane").Select(l => l.TextContent).ToList());
        Assert.IsEmpty(board.FindAll(".bit-kbn-ltl"));

        await StartByKeyAsync(list, ColumnKeyOf(list, "todo"));
        await DragOverAsync(list, 3);
        await DropAsync(list);

        Assert.AreSequenceEqual(["doing", "done", "todo"], board.FindAll(".bit-kbn-chd").Select(c => c.GetAttribute("data-bit-kbn-column")).ToList());
        foreach (var lane in board.FindAll(".bit-kbn-lan"))
        {
            Assert.AreSequenceEqual(["doing", "done", "todo"], lane.QuerySelectorAll(".bit-kbn-cel").Select(c => c.GetAttribute("data-bit-kbn-column")).ToList());
        }
        Assert.AreSequenceEqual(["doing", "done", "todo"], board.FindAll(".bit-kbn-frw .foot").Select(c => c.TextContent).ToList());
        // Each cell keeps its list and its cards.
        Assert.AreEqual("A", Labels(board.FindComponents<BitSortable<Card>>().Single(l => l.Instance.Id == "kbn-c0")));
    }

    [TestMethod]
    public async Task AFilter_HidesCards_AndAMoveAmongTheCardsShown_KeepsTheHiddenOnesWhereTheyAre()
    {
        var cards = Cards();
        var board = RenderBoard(cards, p =>
        {
            p.Add(c => c.SetColumnKey, (card, key) => card.Status = key);
            p.Add(c => c.Filter, c => c.Title != "B");
        });

        Assert.AreEqual("A,C", Labels(Column(board, 0)));
        Assert.AreEqual("D", Labels(Column(board, 1)));
        // A column some of whose cards are hidden counts the ones shown of the ones it holds.
        Assert.AreSequenceEqual(["2", "1 of 2", "0"], board.FindAll(".bit-kbn-cnt").Select(c => c.TextContent).ToList());

        // A, to the top of Doing: before D, the card shown after it; B, hidden, keeps its place before them.
        await DragStartAsync(Column(board, 0), "A");
        await DragOverAsync(Column(board, 1), 0);
        await DropAsync(Column(board, 1));
        Assert.AreEqual("doing", cards[0].Status);
        Assert.AreSequenceEqual(["B", "C", "A", "D", "E"], cards.Select(c => c.Title).ToList());
        Assert.AreEqual("A,D", Labels(Column(board, 1)));
        Assert.AreSequenceEqual(["1", "2 of 3", "0"], board.FindAll(".bit-kbn-cnt").Select(c => c.TextContent).ToList());

        // A column whose every card is hidden has no results; one with no cards stays empty.
        board.Render(p => p.Add(c => c.Filter, c => c.Status != "doing"));
        var doing = board.FindAll(".bit-kbn-col")[1];
        Assert.AreEqual(BitStrings.Current.NoResultsFound, doing.QuerySelector(".bit-kbn-nor")!.TextContent.Trim());
        Assert.IsNull(doing.QuerySelector(".bit-kbn-emp"));
        Assert.IsNotNull(board.FindAll(".bit-kbn-col")[2].QuerySelector(".bit-kbn-emp"));
        board.Render(p =>
        {
            p.Add(c => c.NoResultsText, "No match");
            p.Add(c => c.Classes, new BitKanbanClassStyles { NoResults = "nr" });
        });
        Assert.AreEqual("No match", board.Find(".bit-kbn-nor.nr").TextContent.Trim());
    }

    [TestMethod]
    public void TheSearchBox_ShowsTheCardsWhoseLabelHoldsItsText_AndIsBoundToSearchText()
    {
        var searched = new List<string?>();
        var board = RenderBoard(Cards(), p =>
        {
            p.Add(c => c.ShowSearchBox, true);
            p.Add(c => c.SearchTextChanged, s => searched.Add(s));
        });

        Assert.IsTrue(board.Find(".bit-kbn").ClassList.Contains("bit-kbn-sbx"));
        var input = board.Find(".bit-kbn-tbr .bit-kbn-sch input");
        Assert.AreEqual("Search cards", input.GetAttribute("aria-label"));
        Assert.AreEqual(3, board.FindAll(".bit-kbn-bdy > .bit-kbn-col").Count);

        // Case ignored; searched for once the typing pauses.
        input.Input("b");
        board.WaitForAssertion(() => Assert.AreSequenceEqual(["b"], searched));
        Assert.AreEqual("", Labels(Column(board, 0)));
        Assert.AreEqual("B", Labels(Column(board, 1)));
        Assert.IsNotNull(board.FindAll(".bit-kbn-col")[0].QuerySelector(".bit-kbn-nor"));

        // A page's own search field sets it.
        board.Render(p => p.Add(c => c.SearchText, "d"));
        Assert.AreEqual("D", Labels(Column(board, 1)));
        // Cleared, every card is shown again.
        board.Find(".bit-kbn-sch input").Input("");
        board.WaitForAssertion(() => Assert.IsNull(searched[^1]));
        Assert.AreEqual("A,C", Labels(Column(board, 0)));
    }

    [TestMethod]
    public async Task AStrictWipLimit_CountsTheCardsTheFilterHides()
    {
        var cards = Cards();
        BitKanbanColumn[] limited = [new() { Key = "todo", Title = "To do" }, new() { Key = "doing", Title = "Doing", WipLimit = 2 }];
        var board = Render<BitKanban<Card>>(p =>
        {
            p.Add(c => c.Items, cards);
            p.Add(c => c.Columns, limited);
            p.Add(c => c.ColumnKey, c => c.Status);
            p.Add(c => c.StrictWipLimits, true);
            p.Add(c => c.Filter, c => c.Title != "B");
        });

        // Doing shows D alone, and holds two cards: it is full.
        Assert.AreEqual("1 of 2", board.FindAll(".bit-kbn-cnt")[1].TextContent);
        Assert.AreEqual(1, Column(board, 1).Instance.MaxItems);
        await DragStartAsync(Column(board, 0), "A");
        Assert.AreEqual(-1, await OverResultAsync(Column(board, 1), 0), "A full column refuses the card, its hidden ones counted.");
        await EndAsync(Column(board, 1), "release");
    }

    [TestMethod]
    public async Task GetStateAndApplyState_RestoreTheColumnOrder_TheCollapsedColumnsAndLanes_AndTheSearch()
    {
        var raised = new List<string>();
        var board = RenderLanes(LaneCards(), p =>
        {
            p.Add(c => c.ReorderColumns, true);
            p.Add(c => c.Collapsible, true);
            p.Add(c => c.ShowSearchBox, true);
            p.Add(c => c.ColumnsChanged, _ => raised.Add("ColumnsChanged"));
            p.Add(c => c.OnColumnToggle, _ => raised.Add("OnColumnToggle"));
            p.Add(c => c.OnSwimlaneToggle, _ => raised.Add("OnSwimlaneToggle"));
            p.Add(c => c.SearchTextChanged, _ => raised.Add("SearchTextChanged"));
        }, columns: [.. Columns.Select(c => new BitKanbanColumn { Key = c.Key, Title = c.Title })],
           lanes: [.. Lanes.Select(l => new BitKanbanSwimlane { Key = l.Key, Title = l.Title })]);

        var state = board.Instance.GetState();
        Assert.AreSequenceEqual(["todo", "doing", "done"], state.ColumnOrder);
        Assert.IsEmpty(state.CollapsedColumns);
        Assert.IsEmpty(state.CollapsedSwimlanes);
        Assert.IsNull(state.SearchText);

        // A key the board does not have is skipped; a column the order does not name keeps its place after the others.
        await board.InvokeAsync(() => board.Instance.ApplyStateAsync(new()
        {
            ColumnOrder = ["done", "gone", "todo"],
            CollapsedColumns = ["doing"],
            CollapsedSwimlanes = ["b"],
            SearchText = "a",
        }));

        Assert.AreSequenceEqual(["done", "todo", "doing"], board.FindAll(".bit-kbn-chd").Select(c => c.GetAttribute("data-bit-kbn-column")).ToList());
        Assert.AreSequenceEqual(["doing"], board.FindAll(".bit-kbn-chd.bit-kbn-cps").Select(c => c.GetAttribute("data-bit-kbn-column")).ToList());
        Assert.AreEqual("b", board.Find(".bit-kbn-lan.bit-kbn-lcp").GetAttribute("data-bit-kbn-swimlane"));
        Assert.AreEqual("a", board.Find(".bit-kbn-sch input").GetAttribute("value"));
        // Team A's To do shows A alone.
        Assert.AreEqual("A", Labels(board.FindComponents<BitSortable<Card>>().Single(l => l.Instance.Id == "kbn-c0")));
        // Restoring is silent.
        Assert.IsEmpty(raised);

        var again = board.Instance.GetState();
        Assert.AreSequenceEqual(["done", "todo", "doing"], again.ColumnOrder);
        Assert.AreSequenceEqual(["doing"], again.CollapsedColumns);
        Assert.AreSequenceEqual(["b"], again.CollapsedSwimlanes);
        Assert.AreEqual("a", again.SearchText);

        // No state at all leaves the board as it is, rather than throwing.
        await board.InvokeAsync(() => board.Instance.ApplyStateAsync(null!));
        Assert.AreSequenceEqual(["done", "todo", "doing"], board.Instance.GetState().ColumnOrder);

        // A page that hands the same columns again keeps the restored order.
        board.Render(p => p.Add(c => c.Strings, new BitKanbanStrings()));
        Assert.AreSequenceEqual(["done", "todo", "doing"], board.Instance.GetState().ColumnOrder);
    }

    [TestMethod]
    public async Task ApplyState_CalledOffTheDispatcher_ChangesTheBoardOnTheDispatcherOnly()
    {
        var board = RenderLanes(LaneCards(), p => p.Add(c => c.Collapsible, true),
                                columns: [.. Columns.Select(c => new BitKanbanColumn { Key = c.Key, Title = c.Title })],
                                lanes: [.. Lanes.Select(l => new BitKanbanSwimlane { Key = l.Key, Title = l.Title })]);

        // The dispatcher is busy with work of its own, so a restore from the thread pool waits for it, rather than
        // change the columns under a render.
        using var busy = new System.Threading.ManualResetEventSlim();
        using var entered = new System.Threading.ManualResetEventSlim();
        var holding = Task.Run(() => board.InvokeAsync(() => { entered.Set(); busy.Wait(); }));
        entered.Wait();

        var restore = Task.Run(() => board.Instance.ApplyStateAsync(new() { CollapsedColumns = ["doing"] }));
        await Task.Delay(100);

        Assert.IsEmpty(board.Instance.GetState().CollapsedColumns, "nothing changes while the dispatcher is busy");

        busy.Set();
        await holding;
        await restore;

        Assert.AreSequenceEqual(["doing"], board.Instance.GetState().CollapsedColumns);
        board.WaitForAssertion(() => Assert.AreEqual("doing", board.Find(".bit-kbn-chd.bit-kbn-cps").GetAttribute("data-bit-kbn-column")));
    }

    [TestMethod]
    public async Task ItemsPerColumn_DrawsAPage_ShowMoreDrawsTheNext_AndADropPastThemLandsAfterTheLastOneShown()
    {
        // To do: T1 to T5. Doing: D1.
        List<Card> cards = [new("T1", "todo"), new("T2", "todo"), new("T3", "todo"), new("T4", "todo"), new("T5", "todo"), new("D1", "doing")];
        var board = RenderBoard(cards, p =>
        {
            p.Add(c => c.Id, "kbn");
            p.Add(c => c.ItemsPerColumn, 2);
            p.Add(c => c.SetColumnKey, (card, key) => card.Status = key);
        });

        Assert.AreEqual("T1,T2", Labels(Column(board, 0)));
        // The count is of every card the column holds.
        Assert.AreEqual("5", board.FindAll(".bit-kbn-cnt")[0].TextContent);
        var more = board.Find(".bit-kbn-mor");
        Assert.AreEqual("Show 2 more", more.TextContent);
        Assert.AreEqual("Show 2 more in To do", more.GetAttribute("aria-label"));
        // Doing has one card, and nothing more to show.
        Assert.AreEqual(1, board.FindAll(".bit-kbn-mor").Count);

        await more.ClickAsync(new());
        Assert.AreEqual("T1,T2,T3,T4", Labels(Column(board, 0)));
        Assert.AreEqual("Show 1 more", board.Find(".bit-kbn-mor").TextContent);
        // The first of the cards drawn takes the focus.
        var focus = JSInterop.Invocations["BitBlazorUI.Utils.focusFirstElement"].Last();
        Assert.AreEqual("kbn-c0", focus.Arguments[0]);
        Assert.AreEqual(":scope > [data-bit-srt-item]:nth-child(3)", focus.Arguments[1]);

        // D1, dropped after the last card shown: before T5, which is not, and drawn where it landed.
        await DragStartAsync(Column(board, 1), "D1");
        await DragOverAsync(Column(board, 0), 4);
        await DropAsync(Column(board, 0));
        Assert.AreSequenceEqual(["T1", "T2", "T3", "T4", "D1", "T5"], cards.Select(c => c.Title).ToList());
        Assert.AreEqual("T1,T2,T3,T4,D1", Labels(Column(board, 0)));
        Assert.AreEqual("6", board.FindAll(".bit-kbn-cnt")[0].TextContent);

        await board.Find(".bit-kbn-mor").ClickAsync(new());
        Assert.AreEqual("T1,T2,T3,T4,D1,T5", Labels(Column(board, 0)));
        Assert.IsEmpty(board.FindAll(".bit-kbn-mor"));

        // Disabled, the button is too.
        board.Render(p => p.Add(c => c.ItemsPerColumn, 3));
        board.Render(p => p.Add(c => c.Disabled, true));
        var disabled = board.Find(".bit-kbn-mor");
        Assert.IsTrue(disabled.HasAttribute("disabled"));
        Assert.AreEqual("true", disabled.GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public async Task ItemsPerColumn_OnAReadOnlyBoard_ShowMoreFocusesAFocusTargetOfTheFirstCardDrawn()
    {
        Card[] cards = [new("T1", "todo"), new("T2", "todo"), new("T3", "todo")];
        var board = Render<BitKanban<Card>>(p =>
        {
            p.Add(c => c.Id, "kbn");
            p.Add(c => c.Items, cards);
            p.Add(c => c.Columns, Columns);
            p.Add(c => c.ColumnKey, c => c.Status);
            p.Add(c => c.ItemsPerColumn, 2);
        });

        // The sortable is disabled, so its cards are no tab stops: each holds a focus target out of the tab order.
        var items = board.FindAll(".bit-kbn-lst")[0].QuerySelectorAll("[data-bit-srt-item]");
        Assert.IsTrue(items.All(i => i.HasAttribute("tabindex") is false));
        var targets = board.FindAll(".bit-kbn-fcs");
        Assert.AreSequenceEqual(["T1", "T2"], targets.Select(t => t.TextContent).ToList());
        Assert.IsTrue(targets.All(t => t.GetAttribute("tabindex") == "-1"));

        // The last Show more takes its button away, and the focus goes to the card it drew.
        await board.Find(".bit-kbn-mor").ClickAsync(new());
        Assert.IsEmpty(board.FindAll(".bit-kbn-mor"));
        var focus = JSInterop.Invocations["BitBlazorUI.Utils.focusFirstElement"].Last();
        Assert.AreEqual("kbn-c0", focus.Arguments[0]);
        Assert.AreEqual(":scope > [data-bit-srt-item]:nth-child(3) > .bit-kbn-fcs", focus.Arguments[1]);

        // A board whose cards can be moved needs none: its cards are tab stops of their own.
        var editable = RenderBoard([new("T1", "todo")], p => p.Add(c => c.ItemsPerColumn, 2));
        Assert.IsEmpty(editable.FindAll(".bit-kbn-fcs"));
    }

    [TestMethod]
    public async Task ItemsPerColumn_ADropGrowsThePage_EvenWhenThePageRendersDuringOnMove()
    {
        List<Card> cards = [new("T1", "todo"), new("T2", "todo"), new("T3", "todo"), new("D1", "doing")];
        IRenderedComponent<BitKanban<Card>>? board = null;
        board = RenderBoard(cards, p =>
        {
            p.Add(c => c.ItemsPerColumn, 2);
            p.Add(c => c.SetColumnKey, (card, key) => card.Status = key);
            // The page renders again before the board is done with the drop.
            p.Add(c => c.OnMove, _ => board!.Render(q => q.Add(c => c.EmptyText, "None")));
        });

        // D1 dropped first: the render refills the column with its first two cards, but the drop drew three, and no card
        // drawn before it falls out of view.
        await DragStartAsync(Column(board, 1), "D1");
        await DragOverAsync(Column(board, 0), 0);
        await DropAsync(Column(board, 0));

        Assert.AreSequenceEqual(["D1", "T1", "T2", "T3"], cards.Select(c => c.Title).ToList());
        Assert.AreEqual("D1,T1,T2", Labels(Column(board, 0)));
    }

    [TestMethod]
    public async Task ItemsPerColumn_ASelectedCardNotDrawnYet_StaysSelected()
    {
        List<Card> cards = [new("T1", "todo"), new("T2", "todo"), new("T3", "todo")];
        IReadOnlyCollection<Card>? selected = null;
        var board = RenderBoard(cards, p =>
        {
            p.Add(c => c.ItemsPerColumn, 2);
            p.Add(c => c.MultiDrag, true);
            p.Add(c => c.SelectedItems, [cards[2]]);
            p.Add(c => c.SelectedItemsChanged, s => selected = s);
        });

        // T3 is past the page, and shown by the filter and the search: a click on T1 adds to the selection.
        await ClickAsync(Column(board, 0), "T1");

        Assert.IsNotNull(selected);
        Assert.AreSequenceEqual(["T1", "T3"], selected.Select(c => c.Title).ToList());

        // A drawn card is still its column's to deselect.
        board.Render(p => p.Add(c => c.SelectedItems, selected));
        await ClickAsync(Column(board, 0), "T1");
        Assert.AreSequenceEqual(["T3"], selected.Select(c => c.Title).ToList());
    }

    [TestMethod]
    public void ItemsPerColumn_AStrictWipLimit_CountsTheCardsNotShownYet()
    {
        List<Card> cards = [new("T1", "todo"), new("T2", "todo"), new("T3", "todo"), new("T4", "todo"), new("T5", "todo")];
        BitKanbanColumn[] limited = [new() { Key = "todo", Title = "To do", WipLimit = 6 }];
        var board = Render<BitKanban<Card>>(p =>
        {
            p.Add(c => c.Items, cards);
            p.Add(c => c.Columns, limited);
            p.Add(c => c.ColumnKey, c => c.Status);
            p.Add(c => c.StrictWipLimits, true);
            p.Add(c => c.ItemsPerColumn, 2);
        });

        // Two cards drawn, three more held: one more card fits.
        Assert.AreEqual(3, Column(board, 0).Instance.MaxItems);
        Assert.AreEqual("5 / 6", board.Find(".bit-kbn-cnt").TextContent);
    }

    [TestMethod]
    public void TheTemplates_DrawTheCardsHeadersFootersAndEmptyColumns()
    {
        var board = RenderBoard(Cards(), p =>
        {
            p.Add(c => c.ItemTemplate, card => $"<b class=\"card\">{card.Title}!</b>");
            p.Add(c => c.ColumnHeaderTemplate, column => $"<i class=\"head\">{column.Key}</i>");
            p.Add(c => c.ColumnFooterTemplate, column => $"<u class=\"foot\">add to {column.Key}</u>");
            p.Add(c => c.EmptyText, "Nothing here");
        });

        Assert.AreSequenceEqual(["A!", "C!", "B!", "D!"], board.FindAll(".card").Select(c => c.TextContent).ToList());
        Assert.AreSequenceEqual(["todo", "doing", "done"], board.FindAll(".head").Select(c => c.TextContent).ToList());
        Assert.IsEmpty(board.FindAll(".bit-kbn-ttl"));
        Assert.AreSequenceEqual(["add to todo", "add to doing", "add to done"], board.FindAll(".bit-kbn-ftr .foot").Select(c => c.TextContent).ToList());
        Assert.AreEqual("Nothing here", board.Find(".bit-kbn-col:last-child .bit-kbn-emp").TextContent.Trim());
    }

    [TestMethod]
    public void TheClassesAndStyles_ReachTheirParts()
    {
        var board = RenderBoard(Cards(), p =>
        {
            p.Add(c => c.Classes, new BitKanbanClassStyles { Root = "r", Column = "c", Header = "h", Title = "t", Count = "n", List = "l", Item = "i" });
            p.Add(c => c.Styles, new BitKanbanClassStyles { Item = "color: red;" });
        });

        Assert.IsTrue(board.Find(".bit-kbn").ClassList.Contains("r"));
        Assert.AreEqual(3, board.FindAll(".bit-kbn-col.c").Count);
        Assert.AreEqual(3, board.FindAll(".bit-kbn-hdr.h").Count);
        Assert.AreEqual(3, board.FindAll(".bit-kbn-ttl.t").Count);
        Assert.AreEqual(3, board.FindAll(".bit-kbn-cnt.n").Count);
        Assert.AreEqual(3, board.FindAll(".bit-kbn-lst.l").Count);
        var cards = board.FindAll(".bit-kbn-itm");
        Assert.AreEqual(4, cards.Count);
        Assert.IsTrue(cards.All(c => c.ClassList.Contains("i") && (c.GetAttribute("style") ?? "").Contains("color: red;")));
    }

    [TestMethod]
    public void TheCellsOfSwimlanes_TakeTheColumnsClassesAndStyles_AndTheirOwn()
    {
        var board = RenderLanes(LaneCards(), p =>
        {
            p.Add(c => c.Classes, new BitKanbanClassStyles { Column = "c", Cell = "e" });
            p.Add(c => c.Styles, new BitKanbanClassStyles { Column = "color: red", Cell = "margin: 1px" });
        });

        var cells = board.FindAll(".bit-kbn-cel");
        Assert.AreEqual(6, cells.Count);
        // The column's class and the cell's are two classes, and its style and the cell's two declarations.
        Assert.IsTrue(cells.All(c => c.ClassList.Contains("c") && c.ClassList.Contains("e")));
        Assert.IsTrue(cells.All(c => c.GetAttribute("style") == "color: red;margin: 1px"));
    }
}
