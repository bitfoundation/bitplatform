using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs.ListBox;

/// <summary>
/// BitListBox with Virtualize: the first items are in the prerendered page, each item says its place among all of them, the
/// focus is on the list, which says the item the keyboard is on, and the keys reach the items that are not drawn.
/// </summary>
[TestClass]
public class BitListBoxVirtualizeTests : BunitTestContext
{
    private const string FocusOption = "BitBlazorUI.Utils.focusOption";
    private const string FollowFocus = "BitBlazorUI.Utils.followFocus";
    private const string ShowOption = "BitBlazorUI.Utils.showOption";
    private const string TrackFocus = "BitBlazorUI.Utils.trackFocus";
    private const string WatchActiveOption = "BitBlazorUI.Utils.watchActiveOption";

    private static List<BitListBoxItem<string>> Numbers(int count) =>
        [.. Enumerable.Range(1, count).Select(i => new BitListBoxItem<string> { Text = $"Item-{i}", Value = $"{i}" })];

    private IRenderedComponent<BitListBox<BitListBoxItem<string>, string>> Render(
        int count = 1000,
        System.Action<ComponentParameterCollectionBuilder<BitListBox<BitListBoxItem<string>, string>>>? more = null)
        => RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Numbers(count));
            parameters.Add(p => p.Virtualize, true);
            more?.Invoke(parameters);
        });

    private static AngleSharp.Dom.IElement List(IRenderedComponent<IComponent> com) => com.Find("[role=listbox]");

    // The place, from 1, of the item the list says the keyboard is on.
    private static int? Active(IRenderedComponent<IComponent> com) =>
        List(com).GetAttribute("data-bit-lbx-active") is { } id ? int.Parse(id[(id.LastIndexOf('-') + 1)..]) + 1 : null;

    private (string Id, int Place) LastShown()
    {
        var arguments = Context.JSInterop.Invocations[ShowOption][^1].Arguments;
        return ((string)arguments[1]!, (int)arguments[2]! + 1);
    }

    private static Task<string> PrerenderAsync(int count, Dictionary<string, object?>? more = null)
    {
        var parameters = more ?? [];
        parameters[nameof(BitListBox<BitListBoxItem<string>, string>.Items)] = Numbers(count);
        parameters[nameof(BitListBox<BitListBoxItem<string>, string>.Virtualize)] = true;

        return Prerenderer.RenderAsync<BitListBox<BitListBoxItem<string>, string>>(parameters);
    }



    [TestMethod]
    public async Task TheFirstItemsShouldBePrerenderedAndTheHeightOfTheRestReserved()
    {
        var html = await PrerenderAsync(1000);

        // ceil(600 / 33) + 3 * 2 + 1 = 26 items, the rest reserved by a spacer of (1000 - 26) * 33px.
        Assert.AreEqual(26, Regex.Count(html, "role=\"option\""));
        StringAssert.Contains(html, ">Item-26<");
        StringAssert.Contains(html, "height:32142px");
        StringAssert.Contains(html, "bit-lbx-vwn");
        StringAssert.Contains(html, "aria-setsize=\"1000\"");
        StringAssert.Contains(html, "aria-posinset=\"26\"");
    }

    [TestMethod]
    public async Task TheFirstItemsShouldBeAsManyAsTheirSizeAndTheOverscanAskFor()
    {
        var html = await PrerenderAsync(100, new()
        {
            [nameof(BitListBox<BitListBoxItem<string>, string>.ItemSize)] = 100f,
            [nameof(BitListBox<BitListBoxItem<string>, string>.OverscanCount)] = 1
        });

        // ceil(600 / 100) + 1 * 2 + 1 = 9 items.
        Assert.AreEqual(9, Regex.Count(html, "role=\"option\""));
        StringAssert.Contains(html, "height:9100px");
    }

    [TestMethod]
    public async Task AShortListShouldBePrerenderedWhole()
    {
        var html = await PrerenderAsync(5);

        Assert.AreEqual(5, Regex.Count(html, "role=\"option\""));
        for (var i = 1; i <= 5; i++) Assert.AreEqual(1, Regex.Count(html, $">Item-{i}<"));
    }

    [TestMethod]
    public void EachItemShouldBeDrawnOnceAndSayItsPlaceAmongAll()
    {
        var com = Render();

        var options = com.FindAll("[role=option]");

        Assert.IsTrue(options.Count is > 5 and < 1000, $"{options.Count} are drawn.");
        Assert.AreEqual(options.Count, options.Select(o => o.Id).Distinct().Count());
        Assert.IsFalse(List(com).ClassList.Contains("bit-lbx-vwn"), "Virtualize has taken over from the first items.");
        Assert.IsTrue(com.Find(".bit-lbx").ClassList.Contains("bit-lbx-vir"));

        for (var i = 0; i < options.Count; i++)
        {
            Assert.AreEqual($"Item-{i + 1}", options[i].TextContent.Trim());
            Assert.AreEqual($"{i + 1}", options[i].GetAttribute("aria-posinset"));
            Assert.AreEqual("1000", options[i].GetAttribute("aria-setsize"));
        }

        // What else is in the list only takes up room.
        Assert.IsTrue(List(com).Children.All(c => c.TagName is "LI" && (c.GetAttribute("role") is "option" || c.HasAttribute("role") is false && c.ChildElementCount is 0)));
    }

    [TestMethod]
    public void TheListShouldBeTheTabStopAndSayTheItemTheKeyboardIsOn()
    {
        var com = Render(more: p => p.Add(x => x.DefaultValue, "900"));

        Assert.AreEqual("0", List(com).GetAttribute("tabindex"));
        Assert.AreEqual(0, com.FindAll("[role=option][tabindex]").Count);
        Assert.AreEqual(0, com.FindAll("[aria-activedescendant]").Count, "the script names the item, while it is drawn.");

        // The selected item, although it is not drawn.
        Assert.AreEqual(900, Active(com));
        Assert.AreEqual(1, Context.JSInterop.Invocations[WatchActiveOption].Count);
        Assert.AreEqual(33f, Context.JSInterop.Invocations[WatchActiveOption][0].Arguments[1]);

        com.Render(p => p.Add(x => x.Value, "2"));
        Assert.AreEqual(2, Active(com));
        Assert.AreEqual("Item-2", com.Find(".bit-lbx-cur").TextContent.Trim());

        com.Render(p => p.Add(x => x.ItemSize, 40));
        Assert.AreEqual(40f, Context.JSInterop.Invocations[WatchActiveOption][^1].Arguments[1]);

        com.Render(p => p.Add(x => x.Disabled, true));
        Assert.IsNull(Active(com));
        Assert.IsNull(List(com).GetAttribute("tabindex"));
    }

    [TestMethod]
    public void TheKeysShouldReachItemsThatAreNotDrawn()
    {
        IEnumerable<string?>? values = null;
        var com = Render(more: p =>
        {
            p.Add(x => x.MultiSelect, true);
            p.Bind(x => x.Values, values, v => values = v);
        });

        List(com).KeyDown(Key.End);
        Assert.AreEqual(1000, Active(com));
        Assert.AreEqual((List(com).GetAttribute("data-bit-lbx-active")!, 1000), LastShown());

        List(com).KeyDown(Key.Up);
        Assert.AreEqual(999, Active(com));
        List(com).KeyDown(Key.Space);
        CollectionAssert.AreEqual(new[] { "999" }, values!.ToArray());

        List(com).KeyDown(new KeyboardEventArgs { Key = "Home", CtrlKey = true, ShiftKey = true });
        Assert.AreEqual(1, Active(com));
        Assert.AreEqual(999, values!.Count());

        foreach (var c in "item-7") List(com).KeyDown(new KeyboardEventArgs { Key = c.ToString() });
        Assert.AreEqual(7, Active(com));
        Assert.AreEqual(7, LastShown().Place);

        // The focus never leaves the list, so there is none to move or to look after.
        Assert.AreEqual(0, Context.JSInterop.Invocations[FocusOption].Count);
        Assert.AreEqual(0, Context.JSInterop.Invocations[TrackFocus].Count);
    }

    [TestMethod]
    public void FocusAsyncShouldFocusTheListAndShowTheItemUnlessItMayNotScroll()
    {
        var com = Render(more: p => p.Add(x => x.DefaultValue, "900"));

        com.InvokeAsync(() => com.Instance.FocusAsync(true));
        Assert.AreEqual(0, Context.JSInterop.Invocations[ShowOption].Count);

        com.InvokeAsync(() => com.Instance.FocusAsync());
        Assert.AreEqual(900, LastShown().Place);
        Assert.AreEqual(2, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);
    }

    [TestMethod, DataRow(0f), DataRow(-5f), DataRow(float.NaN)]
    public void ASizeThatIsNoneShouldBeTakenAsTheDefault(float size)
    {
        var com = Render(more: p => p.Add(x => x.ItemSize, size));

        Assert.AreEqual("Item-1", com.Find("[role=option]").TextContent.Trim());
        Assert.AreEqual(33f, Context.JSInterop.Invocations[WatchActiveOption][0].Arguments[1]);
    }

    [TestMethod]
    public void AListThatIsEmptiedShouldSayItIsAndDrawItsNextItems()
    {
        var com = Render();

        com.Render(p => p.Add(x => x.Items, []));
        Assert.AreEqual(1, com.FindAll(".bit-lbx-emp").Count);
        Assert.AreEqual("0", List(com).GetAttribute("tabindex"));
        Assert.IsNull(Active(com));

        com.Render(p => p.Add(x => x.Items, Numbers(3)));
        CollectionAssert.AreEqual(new[] { "Item-1", "Item-2", "Item-3" }, com.FindAll("[role=option]").Select(o => o.TextContent.Trim()).ToArray());
        Assert.AreEqual("3", com.Find("[role=option]").GetAttribute("aria-setsize"));
    }

    [TestMethod]
    public void VirtualizeShouldBeTurnedOnAndOff()
    {
        var com = Render(10);

        com.Render(p => p.Add(x => x.Virtualize, false));
        Assert.IsNull(List(com).GetAttribute("tabindex"));
        Assert.IsNull(Active(com));
        Assert.AreEqual("0", com.FindAll("[role=option]")[0].GetAttribute("tabindex"));
        Assert.AreEqual(0, com.FindAll("[aria-posinset], [aria-setsize], .bit-lbx-cur, .bit-lbx-vir").Count);

        List(com).KeyDown(Key.Down);
        Assert.IsFalse(string.IsNullOrEmpty(((ElementReference)Context.JSInterop.Invocations[FocusOption][^1].Arguments[0]!).Id));

        com.Render(p => p.Add(x => x.Virtualize, true));
        Assert.AreEqual(2, Active(com));
        Assert.AreEqual(10, com.FindAll("[role=option]").Count);
        Assert.AreEqual(0, com.FindAll("[role=option][tabindex]").Count);
    }

    [TestMethod]
    public void TurningVirtualizeOnShouldHandTheFocusOfAnItemToTheListOnce()
    {
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(p => p.Add(x => x.Items, Numbers(10)));

        // The script knows whether the focus was in the list, one the user has only moved into included.
        Assert.AreEqual(1, Context.JSInterop.Invocations[TrackFocus].Count);

        com.Render(p => p.Add(x => x.Virtualize, true));
        var arguments = Context.JSInterop.Invocations[FollowFocus].Single().Arguments;
        Assert.AreEqual(((ElementReference)arguments[0]!).Id, ((ElementReference)arguments[1]!).Id);
        Assert.AreEqual(true, Context.JSInterop.Invocations[ShowOption].Single().Arguments[4]);

        com.Render(p => p.Add(x => x.MaxHeight, "10rem"));
        com.Render(p => p.Add(x => x.Virtualize, false));
        Assert.AreEqual(1, Context.JSInterop.Invocations[FollowFocus].Count);
    }

    [TestMethod]
    public void AListVirtualizedFromTheStartOrDisabledShouldTakeNoFocus()
    {
        Render();
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(p => p.Add(x => x.Items, Numbers(10)).Add(x => x.Disabled, true));

        com.Render(p => p.Add(x => x.Virtualize, true));

        Assert.AreEqual(0, Context.JSInterop.Invocations[FollowFocus].Count);
    }
}
