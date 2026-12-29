using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.TransferList;

/// <summary>
/// Ordering the chosen items (BL-58 §7): where each button and key takes the marked ones, what stays at its place, when a
/// button has nothing to do, and what is said.
/// </summary>
public partial class BitTransferListTests
{
    private const string ScrollIntoView = "BitBlazorUI.Extras.scrollOptionIntoView";

    private static readonly string[] AllFruits = ["apple", "banana", "cherry", "date", "elderberry"];

    private static AngleSharp.Dom.IElement OrderButton(IRenderedComponent<IComponent> com, string name) =>
        com.FindAll(".bit-tsl-obn").Single(b => b.GetAttribute("aria-label") == name);

    // The names of the buttons that would do something.
    private static string Available(IRenderedComponent<IComponent> com) =>
        string.Join(",", com.FindAll(".bit-tsl-obn").Where(b => b.HasAttribute("aria-disabled") is false).Select(b => b.GetAttribute("aria-label")!["Move ".Length..]));

    private static void Mark(IRenderedComponent<IComponent> com, params string[] texts)
    {
        foreach (var text in texts) Option(com, 1, text).Click();
    }

    private static string Order(IRenderedComponent<IComponent> com) => string.Concat(Texts(com, 1).Select(t => t[0]));

    [TestMethod]
    public void OnlyAReorderableTransferListShouldHaveTheButtonsAndOnlyWhileItCanBeChanged()
    {
        Assert.AreEqual(0, Render(AllFruits).FindAll(".bit-tsl-ord").Count);

        var com = Render(AllFruits, p => p.Add(x => x.Reorderable, true));
        CollectionAssert.AreEqual(new[] { "Move to top", "Move up", "Move down", "Move to bottom" },
                                  com.FindAll(".bit-tsl-obn").Select(b => b.GetAttribute("aria-label")).ToArray());
        CollectionAssert.AreEqual(new[] { null, "Alt+ArrowUp", "Alt+ArrowDown", null },
                                  com.FindAll(".bit-tsl-obn").Select(b => b.GetAttribute("aria-keyshortcuts")).ToArray());
        Assert.IsTrue(com.FindAll(".bit-tsl-obn").All(b => b.GetAttribute("type") == "button"));

        com.Render(p => p.Add(x => x.Disabled, true));
        Assert.IsTrue(com.FindAll(".bit-tsl-obn").All(b => b.HasAttribute("disabled")));

        com.Render(p => p.Add(x => x.ReadOnly, true));
        Assert.AreEqual(0, com.FindAll(".bit-tsl-ord").Count);
    }

    [TestMethod,
        DataRow("Move to top", "Banana,Date", "BDACE"),
        DataRow("Move up", "Banana,Date", "BADCE"),
        DataRow("Move down", "Banana,Date", "ACBED"),
        DataRow("Move to bottom", "Banana,Date", "ACEBD"),
        // Those at the end stay, and the others close up to them.
        DataRow("Move up", "Apple,Cherry", "ACBDE"),
        DataRow("Move down", "Elderberry,Cherry", "ABDCE"),
        DataRow("Move up", "Cherry,Date", "ACDBE"),
        DataRow("Move down", "Banana,Cherry", "ADBCE")]
    public void TheMarkedItemsShouldMoveTogetherAndKeepTheirOrderAndTheirMarks(string button, string marked, string expected)
    {
        ICollection<string>? changed = null;
        var com = Render(AllFruits, p =>
        {
            p.Add(x => x.Reorderable, true);
            p.Add(x => x.OnChange, v => changed = v);
        });

        Mark(com, marked.Split(','));
        OrderButton(com, button).Click();

        Assert.AreEqual(expected, Order(com));
        Assert.AreEqual(expected, string.Concat(changed!.Select(v => char.ToUpperInvariant(v[0]))));
        Assert.AreEqual(2, Marked(com, 1).Length);
        CollectionAssert.AreEquivalent(marked.Split(','), Marked(com, 1));
        CollectionAssert.AreEqual(new[] { "apple", "banana", "cherry", "date", "elderberry" }, AllFruits);
    }

    [TestMethod]
    public void AButtonShouldBeUnavailableWhereItWouldChangeNothing()
    {
        var com = Render(AllFruits, p => p.Add(x => x.Reorderable, true));
        Assert.AreEqual("", Available(com));

        Mark(com, "Apple");
        Assert.AreEqual("down,to bottom", Available(com));

        // Both ends: each can still close up to the other.
        Mark(com, "Elderberry");
        Assert.AreEqual("to top,up,down,to bottom", Available(com));

        Mark(com, "Apple");
        Assert.AreEqual("to top,up", Available(com));

        Mark(com, "Apple", "Banana", "Cherry", "Date");
        Assert.AreEqual("", Available(com));
    }

    [TestMethod]
    public void ADisabledItemShouldStayAtItsPlaceWhileTheOthersPassIt()
    {
        var items = Fruits();
        items[1].IsDisabled = true;
        var com = Render(AllFruits, p => p.Add(x => x.Reorderable, true), items);

        Mark(com, "Cherry");
        OrderButton(com, "Move up").Click();
        Assert.AreEqual("CBADE", Order(com));
        Assert.AreEqual("down,to bottom", Available(com));

        OrderButton(com, "Move to bottom").Click();
        Assert.AreEqual("ABDEC", Order(com));
    }

    [TestMethod]
    public void AValueWithNoItemShouldKeepItsPlaceAndADoubledOneBeThereOnce()
    {
        ICollection<string>? changed = null;
        var com = Render(["gone", "apple", "banana", "apple", "cherry"], p =>
        {
            p.Add(x => x.Reorderable, true);
            p.Add(x => x.OnChange, v => changed = v);
        });

        Mark(com, "Apple");
        OrderButton(com, "Move to bottom").Click();

        Assert.AreEqual("BCA", Order(com));
        CollectionAssert.AreEqual(new[] { "gone", "banana", "cherry", "apple" }, changed!.ToArray());
    }

    [TestMethod]
    public void AltWithTheArrowsShouldMoveTheItemTheKeyboardIsOnAndTheMarkedOnesWithAMarkedOne()
    {
        var com = Render(AllFruits, p => p.Add(x => x.Reorderable, true));

        List(com, 1).KeyDown(Key.End);
        Press("ArrowUp");
        Assert.AreEqual("ABCED", Order(com));
        Assert.AreEqual(0, Marked(com, 1).Length);

        // The keyboard went along with the item, so the key can be pressed again.
        Assert.AreEqual("0", Option(com, 1, "Elderberry").GetAttribute("tabindex"));
        Press("ArrowUp");
        Press("ArrowDown");
        Assert.AreEqual("ABCED", Order(com));

        Mark(com, "Apple", "Banana");
        Press("ArrowDown");
        Assert.AreEqual("CABED", Order(com));

        // Another modifier with it is another key, and the first list has no order.
        List(com, 1).KeyDown(new KeyboardEventArgs { Key = "ArrowDown", AltKey = true, ShiftKey = true });
        List(com, 1).KeyDown(new KeyboardEventArgs { Key = "Delete", AltKey = true });
        Assert.AreEqual("CABED", Order(com));

        void Press(string key) => List(com, 1).KeyDown(new KeyboardEventArgs { Key = key, AltKey = true });
    }

    [TestMethod]
    public void WithoutReorderableAltWithTheArrowsShouldDoNothing()
    {
        var com = Render(AllFruits);

        List(com, 1).KeyDown(new KeyboardEventArgs { Key = "ArrowDown", AltKey = true });

        Assert.AreEqual("ABCDE", Order(com));
        Assert.IsFalse(Context.JSInterop.Invocations[PreventKeys].Any(i => ((string[])i.Arguments[1]!).Contains("Alt+ArrowUp")));
    }

    [TestMethod]
    public void TheKeysShouldBeKeptFromTheBrowserOnlyWhileTheyOrderTheItems()
    {
        var com = Render(AllFruits, p => p.Add(x => x.Reorderable, true));
        Assert.AreEqual(1, Context.JSInterop.Invocations[PreventKeys].Count(i => ((string[])i.Arguments[1]!).Contains("Alt+ArrowUp")));

        com.Render(p => p.Add(x => x.ReadOnly, true));
        Assert.AreEqual(1, Context.JSInterop.Invocations[PreventKeys].Count(i => ((string[])i.Arguments[1]!).Length == 0));
    }

    [TestMethod]
    public void ThePlaceTheItemsWentToShouldBeSaidAndScrolledTo()
    {
        var com = Render(AllFruits, p => p.Add(x => x.Reorderable, true));

        Mark(com, "Cherry");
        OrderButton(com, "Move up").Click();
        Assert.AreEqual("Cherry moved to position 2 of 5.", Said(com));
        Assert.AreEqual(Option(com, 1, "Cherry").Id, Scrolled());

        Mark(com, "Date");
        OrderButton(com, "Move to bottom").Click();
        Assert.AreEqual("2 items moved, the first to position 4 of 5.", Said(com));
        Assert.AreEqual(Option(com, 1, "Date").Id, Scrolled());

        // With a key it is the item the key was pressed on.
        List(com, 1).KeyDown(new KeyboardEventArgs { Key = "ArrowUp", AltKey = true });
        Assert.AreEqual("2 items moved, the first to position 3 of 5.", Said(com));
        Assert.AreEqual(Option(com, 1, "Date").Id, Scrolled());

        string? Scrolled() => (string?)Context.JSInterop.Invocations[ScrollIntoView][^1].Arguments[0];
    }

    [TestMethod, DataRow(false), DataRow(true)]
    public void ThePlaceShouldBeThatOfTheValueWhereItemsAreEqual(bool newObjects)
    {
        // Every one is equal to every other, and a query hands out other objects for them each time it is read.
        var items = Enumerable.Range(1, 4).Select(i => new Alike { Id = i });
        var com = RenderComponent<BitTransferList<Alike, int>>(parameters =>
        {
            parameters.Add(p => p.Items, newObjects ? items : items.ToArray());
            parameters.Add(p => p.NameSelectors, new BitListBoxNameSelectors<Alike, int>
            {
                Text = { Selector = i => $"Item {i.Id}" },
                Value = { Selector = i => i.Id }
            });
            parameters.Add(p => p.DefaultValue, [1, 2, 3, 4]);
            parameters.Add(p => p.Reorderable, true);
        });

        Mark(com, "Item 4");
        OrderButton(com, "Move up").Click();

        CollectionAssert.AreEqual(new[] { "Item 1", "Item 2", "Item 4", "Item 3" }, Texts(com, 1));
        Assert.AreEqual("Item 4 moved to position 3 of 4.", Said(com));
        Assert.AreEqual(Option(com, 1, "Item 4").Id, (string?)Context.JSInterop.Invocations[ScrollIntoView][^1].Arguments[0]);
    }

    public class Alike
    {
        public int Id { get; set; }

        public override bool Equals(object? obj) => obj is Alike;

        public override int GetHashCode() => 0;
    }

    [TestMethod]
    public void OrderingShouldNotBeReportedAsAMove()
    {
        var moves = 0;
        var com = Render(AllFruits, p =>
        {
            p.Add(x => x.Reorderable, true);
            p.Add(x => x.OnBeforeMove, _ => moves++);
            p.Add(x => x.OnMove, _ => moves++);
        });

        Mark(com, "Cherry");
        OrderButton(com, "Move to top").Click();

        Assert.AreEqual("CABDE", Order(com));
        Assert.AreEqual(0, moves);
    }

    [TestMethod]
    public async Task OrderingShouldWaitForAMoveThePageIsAskedAbout()
    {
        var answer = new TaskCompletionSource();
        var com = Render(["cherry", "date"], p =>
        {
            p.Add(x => x.Reorderable, true);
            p.Add(x => x.OnBeforeMove, async _ => await answer.Task);
        });

        Mark(com, "Date");
        var move = Option(com, 0, "Apple").DoubleClickAsync(new());
        OrderButton(com, "Move up").Click();
        Assert.AreEqual("CD", Order(com));

        answer.SetResult();
        await move;
        Assert.AreEqual("CDA", Order(com));
    }

    [TestMethod]
    public void AnOrderThePageDoesNotTakeShouldBeUndoneAndNotSaid()
    {
        ICollection<string> value = ["date", "apple"];
        var com = RenderComponent<BitTransferList<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.ValueChanged, _ => { });
            parameters.Add(p => p.Reorderable, true);
        });

        Mark(com, "Apple");
        OrderButton(com, "Move up").Click();
        com.Render(p => p.Add(x => x.Value, value));

        Assert.AreEqual("DA", Order(com));
        Assert.AreEqual("", Said(com));
    }

    [TestMethod]
    public void AStepInASearchedListShouldPassTheNearestItemInView()
    {
        var com = Render(AllFruits, p =>
        {
            p.Add(x => x.Reorderable, true);
            p.Add(x => x.ShowSearchBox, true);
        });

        // Date stands between the two in view.
        Search(com, 1, "err");
        Assert.AreEqual("CE", Order(com));

        Mark(com, "Elderberry");
        OrderButton(com, "Move up").Click();
        Assert.AreEqual("EC", Order(com));

        // First of the ones in view, but not of all: there is no step left, and the top is still ahead.
        Assert.AreEqual("to top,down,to bottom", Available(com));
        OrderButton(com, "Move to top").Click();
        Assert.AreEqual("down,to bottom", Available(com));

        // The ones nobody marked have the order they had.
        Search(com, 1, "");
        Assert.AreEqual("EABCD", Order(com));
    }
}
