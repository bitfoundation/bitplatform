namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitSortable laid out in two dimensions and its swap zones, on /e2e/sortable/grid, /e2e/sortable/thresholds and
/// /e2e/sortable/uneven: a CSS grid reorders across its rows in both directions; with a small SwapThreshold the edge of an
/// item is a dead zone while its middle swaps, and with the full threshold the same edge swaps; InvertSwap makes the
/// middle of an item dead and its far edge sort the dragged item past it; an item moved past a taller one, or through a gap
/// of a list that wraps, stays there while the pointer rests, and the pointer decides again as soon as it moves on.
/// </summary>
[TestClass]
[E2ERetry]
[DoNotParallelize]
public class BitSortableLayoutE2ETests : BitSortableE2ETestBase
{
    private static readonly string[] Simple = ["Item 1", "Item 2", "Item 3", "Item 4", "Item 5", "Item 6"];

    [TestMethod]
    public async Task Grid_ReordersAcrossRows_InBothDirections()
    {
        await OpenAsync("/e2e/sortable/grid");
        var initial = Enumerable.Range(1, 16).Select(n => n.ToString()).ToArray();
        await AssertOrderAsync("grid-list", "grid-order", initial);

        // The grid wraps: square 7 sits on the second row, down and to the right of square 1.
        var one = await BoxAsync(Item("grid-list", "1"));
        var seven = await BoxAsync(Item("grid-list", "7"));
        Assert.IsTrue(seven.Y > one.Bottom && seven.X > one.Right, $"square 7 {seven} is not below and right of square 1 {one}");

        await DragAsync(one.Centre, seven.Centre);
        await AssertOrderAsync("grid-list", "grid-order", "2", "3", "4", "5", "6", "7", "1", "8", "9", "10", "11", "12", "13", "14", "15", "16");

        // From the last row back to the first slot.
        await DragAsync(await CentreOfAsync("grid-list", "16"), await CentreOfAsync("grid-list", "2"));
        await AssertOrderAsync("grid-list", "grid-order", "16", "2", "3", "4", "5", "6", "7", "1", "8", "9", "10", "11", "12", "13", "14", "15");
    }

    [TestMethod]
    public async Task SwapThreshold_ASmallOne_MakesTheEdgeOfAnItemADeadZone()
    {
        await OpenAsync("/e2e/sortable/thresholds");
        await SetSwapThresholdAsync("#swap-threshold", "0.1", "#swap-threshold-value", "0.10");

        // Only the middle tenth of Item 2 swaps now. The pointer resting just inside its top edge does nothing.
        var item1 = await BoxAsync(Item("thresholds-list", "Item 1"));
        var item2 = await BoxAsync(Item("thresholds-list", "Item 2"));
        await PressAsync(item1.Centre);
        await MoveAsync(item2.At(0.5, 0.15));
        await AssertLabelsAsync("thresholds-list", Simple, because: "the pointer in the dead zone swapped the items");

        // Into the middle of Item 2, the swap zone: the items swap.
        await MoveAsync(item2.At(0.5, 0.5), steps: 5);
        await AssertLabelsAsync("thresholds-list", ["Item 2", "Item 1", "Item 3", "Item 4", "Item 5", "Item 6"]);
        await ReleaseAsync();
        await AssertOrderAsync("thresholds-list", "thresholds-list-order", "Item 2", "Item 1", "Item 3", "Item 4", "Item 5", "Item 6");

        // With the full threshold, the very same edge is part of the swap zone: Item 3 passes Item 4 at once.
        await SetSwapThresholdAsync("#swap-threshold", "1", "#swap-threshold-value", "1.00");
        var item3 = await BoxAsync(Item("thresholds-list", "Item 3"));
        var item4 = await BoxAsync(Item("thresholds-list", "Item 4"));
        await DragAsync(item3.Centre, item4.At(0.5, 0.15));
        await AssertOrderAsync("thresholds-list", "thresholds-list-order", "Item 2", "Item 1", "Item 4", "Item 3", "Item 5", "Item 6");
    }

    [TestMethod]
    public async Task InvertSwap_MovesTheSwapZonesToTheEdgesOfAnItem()
    {
        await OpenAsync("/e2e/sortable/thresholds");
        await Expect(Page.Locator("#invert-swap")).Not.ToBeCheckedAsync();
        await Expect(Page.Locator("#inverted-swap-threshold-value")).ToHaveTextAsync("0.65");

        // Without InvertSwap (SwapThreshold 0.65) the middle of an item swaps.
        await DragAsync(await CentreOfAsync("thresholds-list", "Item 1"), await CentreOfAsync("thresholds-list", "Item 2"));
        await AssertOrderAsync("thresholds-list", "thresholds-list-order", "Item 2", "Item 1", "Item 3", "Item 4", "Item 5", "Item 6");

        // With it, the middle of an item is dead, and the item's far edge sorts the dragged one past it.
        await Page.Locator("#invert-swap").CheckAsync();
        await Expect(Page.Locator("#thresholds-list")).ToHaveClassAsync(HasClass("zones-inverted"));
        await WaitForQuietAsync();

        var item3 = await BoxAsync(Item("thresholds-list", "Item 3"));
        var item4 = await BoxAsync(Item("thresholds-list", "Item 4"));
        await PressAsync(item3.Centre);
        await MoveAsync(item4.At(0.5, 0.5));
        await AssertLabelsAsync("thresholds-list", ["Item 2", "Item 1", "Item 3", "Item 4", "Item 5", "Item 6"], because: "with InvertSwap, the middle of an item swapped");

        await MoveAsync(item4.At(0.5, 0.88), steps: 5);
        await AssertLabelsAsync("thresholds-list", ["Item 2", "Item 1", "Item 4", "Item 3", "Item 5", "Item 6"], because: "with InvertSwap, the far edge of an item did not swap");
        await ReleaseAsync();
        await AssertOrderAsync("thresholds-list", "thresholds-list-order", "Item 2", "Item 1", "Item 4", "Item 3", "Item 5", "Item 6");
    }

    [TestMethod]
    public async Task UnevenItems_ReachedThroughTheGap_KeepTheItemPastTheTallerOne()
    {
        await OpenAsync("/e2e/sortable/uneven");
        var tall = await BoxAsync(Item("uneven-list", "Tall"));

        // Up, in the left half: just below Tall, the gap moves Last before it. Tall is the taller of the two, so it is under
        // the pointer again once it has moved down, and neither resting there nor moving on over it puts Last back. The
        // changes are counted: an order that flips on every event may well read right once the pointer has settled.
        await PressAsync((await BoxAsync(Item("uneven-list", "Last"))).At(0.25, 0.5));
        await DiagnosticsAsync(reset: true);
        await MoveAsync(new Point(tall.At(0.25, 0).X, tall.Bottom + 6));
        Assert.AreEqual(1, await ChangesAsync(), "the list kept changing while the pointer rested in the gap below Tall");
        await AssertLabelsAsync("uneven-list", ["First", "Last", "Tall"], because: "the item went back when the gap had moved it up");
        await MoveAsync(new Point(tall.At(0.25, 0).X, tall.Bottom - 40), steps: 4);
        await AssertLabelsAsync("uneven-list", ["First", "Last", "Tall"], because: "the item went back as the pointer moved on over Tall");
        await ReleaseAsync();
        await AssertOrderAsync("uneven-list", "uneven-order", "First", "Last", "Tall");

        // Down, in the right half: just above Tall, the gap moves Last after it, and Tall comes up under the pointer.
        tall = await BoxAsync(Item("uneven-list", "Tall"));
        await PressAsync((await BoxAsync(Item("uneven-list", "Last"))).At(0.75, 0.5));
        await DiagnosticsAsync(reset: true);
        await MoveAsync(new Point(tall.At(0.75, 0).X, tall.Y - 6));
        Assert.AreEqual(1, await ChangesAsync(), "the list kept changing while the pointer rested in the gap above Tall");
        await AssertLabelsAsync("uneven-list", ["First", "Tall", "Last"], because: "the item went back when the gap had moved it down");
        await MoveAsync(new Point(tall.At(0.75, 0).X, tall.Y + 20), steps: 4);
        await AssertLabelsAsync("uneven-list", ["First", "Tall", "Last"], because: "the item went back as the pointer moved on over Tall");

        // Past the middle of Tall, against the way it was passed: the item still goes back when it is asked to.
        await MoveAsync(new Point(tall.At(0.25, 0).X, tall.Y + 20), steps: 4);
        await AssertLabelsAsync("uneven-list", ["First", "Last", "Tall"], because: "the other half of Tall did not take the item back");
        await ReleaseAsync();
    }

    [TestMethod]
    public async Task UnevenItems_AnItemOfAnotherList_StaysWhereTheGapPutIt()
    {
        await OpenAsync("/e2e/sortable/uneven");
        var tall = await BoxAsync(Item("uneven-list", "Tall"));

        // Level with the gap below Tall first, then into it from the left, over no item on the way: the placeholder goes
        // before Tall, which then lies under the pointer.
        var from = (await BoxAsync(Item("uneven-source", "New"))).Centre;
        await PressAsync(from);
        await MoveAsync(new Point(from.X, tall.Bottom + 6));
        await MoveAsync(new Point(tall.At(0.25, 0).X, tall.Bottom + 6));
        await MoveAsync(new Point(tall.At(0.25, 0).X, tall.Bottom - 10), steps: 4);
        await AssertLabelsAsync("uneven-list", ["First", "[placeholder: New]", "Tall", "Last"], withPlaceholder: true);
        await ReleaseAsync();
        await AssertOrderAsync("uneven-list", "uneven-order", "First", "New", "Tall", "Last");
        await AssertOrderAsync("uneven-source", "uneven-source-order", "Other");
    }

    [TestMethod]
    [DataRow("First", 0.25)]
    [DataRow("First", 0.75)]
    [DataRow("Last", 0.25)]
    [DataRow("Last", 0.75)]
    public async Task UnevenItems_CarriedStraightPastTheTallerOne_StayPastIt(string item, double half)
    {
        await OpenAsync("/e2e/sortable/uneven");
        var tall = await BoxAsync(Item("uneven-list", "Tall"));
        var from = (await BoxAsync(Item("uneven-list", item))).At(half, 0.5);

        // To the middle of where Tall was, slowly enough for the gap beyond Tall not to be skipped.
        await PressAsync(from);
        await MoveAsync(new Point(from.X, tall.Centre.Y), steps: 60);
        await ReleaseAsync();

        string[] expected = item == "First" ? ["Tall", "First", "Last"] : ["First", "Last", "Tall"];
        await AssertOrderAsync("uneven-list", "uneven-order", expected);
    }

    [TestMethod]
    public async Task UnevenItems_PassedAlongThePadding_StayWhenThePointerComesOntoTheTallerOne()
    {
        await OpenAsync("/e2e/sortable/uneven");
        var tall = await BoxAsync(Item("uneven-list", "Tall"));
        var last = await BoxAsync(Item("uneven-list", "Last"));
        double padding = (await ListBoxAsync("uneven-list")).X + 4;

        // Up the padding beside the items, over none of them for many events, then onto Tall: level with its lower part,
        // which is still Tall's once Last has moved in above it.
        await PressAsync(last.At(0.1, 0.5));
        await MoveAsync(new Point(padding, last.Centre.Y));
        await MoveAsync(new Point(padding, tall.Bottom - 60), steps: 40);
        await AssertLabelsAsync("uneven-list", ["First", "Last", "Tall"]);
        await MoveAsync(new Point(tall.At(0.1, 0).X, tall.Bottom - 60));
        await AssertLabelsAsync("uneven-list", ["First", "Last", "Tall"], because: "the item went back as the pointer came onto Tall");
        await ReleaseAsync();
        await AssertOrderAsync("uneven-list", "uneven-order", "First", "Last", "Tall");
    }

    [TestMethod]
    public async Task UnevenItems_AnItemStillSlidingFromAGapMove_AnswersThePointer()
    {
        await OpenAsync("/e2e/sortable/uneven");
        var tall = await BoxAsync(Item("uneven-list", "Tall"));
        // Slides of 15 seconds: Tall is still on its way for the rest of the test.
        await Page.EvaluateAsync("() => document.getElementById('uneven-list').style.setProperty('--bit-mot-duration-factor', '100')");

        var from = (await BoxAsync(Item("uneven-source", "New"))).Centre;
        await PressAsync(from);
        await MoveAsync(new Point(from.X, tall.Bottom + 6));
        await MoveAsync(new Point(tall.At(0.25, 0).X, tall.Bottom + 6));
        await AssertLabelsAsync("uneven-list", ["First", "[placeholder: New]", "Tall", "Last"], withPlaceholder: true);

        await MoveAsync(new Point(tall.At(0.75, 0).X, tall.Bottom + 6), steps: 4);
        Assert.IsTrue(await Item("uneven-list", "Tall").EvaluateAsync<bool>("e => e.getAnimations().length > 0"), "Tall had stopped sliding");
        await AssertLabelsAsync("uneven-list", ["First", "Tall", "[placeholder: New]", "Last"], withPlaceholder: true, because: "Tall was ignored while it slid");
        await ReleaseAsync();
    }

    [TestMethod]
    public async Task UnevenItems_BackFromAnEmptyList_TheItemIsTakenHomeAtOnce()
    {
        await OpenAsync("/e2e/sortable/uneven");
        var tall = await BoxAsync(Item("uneven-list", "Tall"));
        var from = (await BoxAsync(Item("uneven-list", "First"))).At(0.25, 0.5);

        // Just far enough to pass Tall, which is still under the pointer then: the last item passed.
        await PressAsync(from);
        await MoveAsync(new Point(from.X, tall.Y + 40));
        await AssertLabelsAsync("uneven-list", ["Tall", "First", "Last"]);

        // Into the empty list, and back in one move onto the half of Tall that kept the order before the item left.
        await MoveAsync((await ListBoxAsync("uneven-empty")).Centre, steps: 1);
        await Expect(Placeholder("uneven-empty")).ToHaveCountAsync(1);
        await MoveAsync((await BoxAsync(Item("uneven-list", "Tall"))).At(0.25, 0.5), steps: 1);
        await Expect(Placeholder("uneven-empty")).ToHaveCountAsync(0);
        await ReleaseAsync();

        await AssertOrderAsync("uneven-list", "uneven-order", "First", "Tall", "Last");
        await Expect(Page.Locator("#uneven-empty-order")).ToHaveTextAsync("");
    }

    [TestMethod]
    public async Task WrappingChips_AMoveThatTurnsTheAxis_SettlesUnderThePointer()
    {
        await OpenAsync("/e2e/sortable/uneven");
        var d = await BoxAsync(Item("uneven-chips", "D"));

        // B goes to the free space right of D: A and C are then one above the other, so the list sorts down a column.
        await PressAsync((await BoxAsync(Item("uneven-chips", "B"))).Centre);
        // One move, without the nudges of MoveAsync: B lands under the pointer there, and a second event over it would make
        // D a target of its own again.
        await Page.Mouse.MoveAsync((float)d.Right + 14, (float)d.Y + 11);
        await WaitForQuietAsync();
        await AssertLabelsAsync("uneven-chips", ["A", "C", "D", "B"]);

        // Back onto D's end, and rest there.
        await MoveAsync(new Point(d.Right - 3, d.Y + 14), steps: 1);
        await AssertAtRestAsync(new Point(d.Right - 3, d.Y + 14));
        await ReleaseAsync();
        await AssertOrderAsync("uneven-chips", "uneven-chips-order", "A", "C", "D", "B");
    }

    [TestMethod]
    public async Task WrappingTiles_APointerRestingInAnEmptyCell_KeepsTheOrder()
    {
        await OpenAsync("/e2e/sortable/uneven");
        var grid = await ListBoxAsync("uneven-tiles");
        var small = await BoxAsync(Item("uneven-tiles", "Small"));

        // Right of Small, in the empty cells of its own row: nearest to a tile of the row above, whichever way it answers.
        var rest = new Point(grid.At(0.4, 0).X, small.Y + 14);
        await PressAsync(small.Centre);
        await MoveAsync(rest);
        await AssertAtRestAsync(rest);
        var shown = await LabelsAsync("uneven-tiles");
        await ReleaseAsync();
        await AssertOrderAsync("uneven-tiles", "uneven-tiles-order", shown);
    }

    [TestMethod]
    public async Task Axe_EachPage_HasNoWcagAOrAAViolation()
    {
        await OpenAsync("/e2e/sortable/grid");
        await AssertNoAxeViolationsAsync("#grid");

        await OpenAsync("/e2e/sortable/thresholds");
        await AssertNoAxeViolationsAsync("#thresholds");

        await OpenAsync("/e2e/sortable/uneven");
        await AssertNoAxeViolationsAsync("#uneven");
    }

    // How many positions have changed a list since the diagnostics were last reset.
    private async Task<int> ChangesAsync() => (await DiagnosticsAsync()).GetProperty("changes").GetInt32();

    // Asserts that a pointer resting at a point it has settled at changes nothing more.
    private async Task AssertAtRestAsync(Point at)
    {
        await DiagnosticsAsync(reset: true);
        for (int i = 0; i < 3; i++) await SettleAsync(at);
        Assert.AreEqual(0, await ChangesAsync(), $"the list kept changing while the pointer rested at {at}");
    }

    // Sets one of the threshold sliders and waits until the page has taken the new value.
    private async Task SetSwapThresholdAsync(string slider, string value, string readout, string shown)
    {
        await Page.Locator(slider).FillAsync(value);
        await Expect(Page.Locator(readout)).ToHaveTextAsync(shown);
        await WaitForQuietAsync();
    }
}
