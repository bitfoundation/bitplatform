using System.Linq;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.TransferList;

/// <summary>
/// Long lists (BL-58 §8): what the transfer list hands on to its two list boxes, and items that are not drawn moving and being
/// ordered like any other.
/// </summary>
public partial class BitTransferListTests
{
    [TestMethod]
    public void BothListsShouldBeVirtualizedAsTheTransferListIs()
    {
        var com = Render(["date"], p =>
        {
            p.Add(x => x.Virtualize, true);
            p.Add(x => x.ItemSize, 40);
            p.Add(x => x.OverscanCount, 5);
        });

        var lists = com.FindComponents<BitListBox<BitListBoxItem<string>, string>>();

        Assert.AreEqual(2, lists.Count);
        Assert.IsTrue(lists.All(l => l.Instance.Virtualize && l.Instance.ItemSize == 40 && l.Instance.OverscanCount == 5));
        AssertLists(com, ["Apple", "Banana", "Cherry", "Elderberry"], ["Date"]);

        // Without them the list boxes have the defaults they have on their own.
        var plain = Render().FindComponents<BitListBox<BitListBoxItem<string>, string>>()[0].Instance;
        var own = new BitListBox<BitListBoxItem<string>, string>();

        Assert.IsFalse(plain.Virtualize);
        Assert.AreEqual(own.ItemSize, plain.ItemSize);
        Assert.AreEqual(own.OverscanCount, plain.OverscanCount);
    }

    [TestMethod]
    public void ItemsThatAreNotDrawnShouldMoveAndBeOrderedLikeAnyOther()
    {
        var items = Enumerable.Range(1, 1000).Select(i => new BitListBoxItem<string> { Text = $"Item {i}", Value = $"{i}" }).ToList();
        var com = Render(null, p =>
        {
            p.Add(x => x.Virtualize, true);
            p.Add(x => x.Reorderable, true);
        }, items);

        Assert.IsTrue(Texts(com, 0).Length < 1000);

        List(com, 0).KeyDown(Key.End);
        List(com, 0).KeyDown(Key.Space);
        List(com, 0).KeyDown(Key.Enter);

        Assert.AreEqual("999 items", com.FindAll(".bit-tsl-cnt")[0].TextContent);
        CollectionAssert.AreEqual(new[] { "Item 1000" }, Texts(com, 1));

        Button(com, "Move all to Chosen").Click();
        Assert.AreEqual("1000 items", com.FindAll(".bit-tsl-cnt")[1].TextContent);
        Assert.AreEqual("Item 1000", Texts(com, 1)[0]);

        // To the bottom, where the list is scrolled after it.
        Option(com, 1, "Item 1000").Click();
        OrderButton(com, "Move to bottom").Click();
        Assert.AreEqual("Item 1000 moved to position 1000 of 1000.", Said(com));
        Assert.AreEqual(999, Context.JSInterop.Invocations[ShowOption][^1].Arguments[2]);
        Assert.AreEqual("Item 1", Texts(com, 1)[0]);
    }
}
