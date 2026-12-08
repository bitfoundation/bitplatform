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
    private sealed class Card(string title, string status)
    {
        public string Title { get; } = title;
        public string Status { get; set; } = status;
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

        Assert.AreEqual("C", Labels(Column(board, 0)));
        Assert.AreEqual("B,A,D", Labels(Column(board, 1)));
        Assert.AreSequenceEqual(["1", "3", "0"], board.FindAll(".bit-kbn-cnt").Select(t => t.TextContent).ToList());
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
}
