using System.Collections.Generic;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.TransferList;

/// <summary>
/// The BitParams cascade of the transfer list: its items, its value, its label, the titles and footers of its lists, what is
/// wrong with it and its callbacks stay on each transfer list, while its buttons, its search boxes and its look are shared.
/// </summary>
[TestClass]
public class BitTransferListParamsTests : BitParamsTestsBase<BitTransferList<BitListBoxItem<string>, string>, BitTransferListParams>
{
    protected override string[] NotCascaded =>
    [
        nameof(BitTransferList<BitListBoxItem<string>, string>.ErrorMessage),
        nameof(BitTransferList<BitListBoxItem<string>, string>.Invalid),
        nameof(BitTransferList<BitListBoxItem<string>, string>.Items),
        nameof(BitTransferList<BitListBoxItem<string>, string>.ItemTemplate),
        nameof(BitTransferList<BitListBoxItem<string>, string>.Label),
        nameof(BitTransferList<BitListBoxItem<string>, string>.NameSelectors),
        nameof(BitTransferList<BitListBoxItem<string>, string>.OnBeforeMove),
        nameof(BitTransferList<BitListBoxItem<string>, string>.OnMove),
        nameof(BitTransferList<BitListBoxItem<string>, string>.OnSearch),
        nameof(BitTransferList<BitListBoxItem<string>, string>.SearchFunction),
        nameof(BitTransferList<BitListBoxItem<string>, string>.SourceFooterTemplate),
        nameof(BitTransferList<BitListBoxItem<string>, string>.SourceTitle),
        nameof(BitTransferList<BitListBoxItem<string>, string>.TargetFooterTemplate),
        nameof(BitTransferList<BitListBoxItem<string>, string>.TargetTitle),
    ];

    protected override Dictionary<string, object> Own => new()
    {
        [nameof(BitTransferList<BitListBoxItem<string>, string>.Items)] = new List<BitListBoxItem<string>> { new() { Text = "Apple", Value = "apple" }, new() { Text = "Banana", Value = "banana" } },
    };

    [TestMethod]
    public void TheCascadedValuesShouldShow()
    {
        var component = RenderCascaded(new BitTransferListParams
        {
            EmptyText = "Pick something",
            Height = "12rem",
            Reorderable = true,
            ShowMoveAll = false,
            ShowSearchBox = true,
            Classes = new() { Panel = "cascaded" },
        });

        StringAssert.Contains(component.Find(".bit-tsl").GetAttribute("style"), "--bit-tsl-hgt:12rem");
        Assert.AreEqual(2, component.FindAll(".bit-tsl-pnl.cascaded").Count);
        Assert.AreEqual(2, component.FindAll(".bit-tsl-act button").Count);
        Assert.IsNotNull(component.Find(".bit-tsl-ord"));
        Assert.AreEqual(2, component.FindAll(".bit-tsl-sch").Count);
        StringAssert.Contains(component.FindAll(".bit-tsl-pnl")[1].TextContent, "Pick something");
    }

    [TestMethod]
    public void ACascadedReadOnlyShouldLeaveOutTheButtonsThatMove()
    {
        var component = RenderCascaded(new BitTransferListParams { ReadOnly = true });

        Assert.AreEqual(0, component.FindAll(".bit-tsl-act").Count);

    }
}
