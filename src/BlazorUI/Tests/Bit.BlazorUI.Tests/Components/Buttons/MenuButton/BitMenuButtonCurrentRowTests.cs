using System.Collections.Generic;
using System.Linq;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Buttons.MenuButton;

/// <summary>
/// The rows drawn as current (C2 of docs/plans/Performance/04-core-components.md): one walk of the menu finds the current
/// items and the way to them for all the rows, where each submenu row walked everything below it on every render. The
/// walk is made again whenever the answer may have moved - a navigation, the menu's render (an item edited in place),
/// an option coming or going, or one given new parameters.
/// </summary>
[TestClass]
public class BitMenuButtonCurrentRowTests : BunitTestContext
{
    [TestInitialize]
    public void SetupJsInteropMode()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [TestMethod]
    public void EveryRowOnTheWayDownToTheCurrentItemShouldBeMarked()
    {
        NavigateTo("/p/1/2/3");

        var com = RenderMenu(Tree());

        CollectionAssert.AreEquivalent(new[] { "T1", "M12", "L123" }, MarkedRows(com));
        Assert.AreEqual("page", Row(com, "L123").GetAttribute("aria-current"));
        Assert.IsNull(Row(com, "M12").GetAttribute("aria-current"), "The way to the page is drawn, not announced.");

        NavigateTo("/p/0/0/0");

        com.WaitForAssertion(() => CollectionAssert.AreEquivalent(new[] { "T0", "M00", "L000" }, MarkedRows(com)));
    }

    [TestMethod]
    public void TheItemsShouldBeAskedHowTheyMatchOnlyAFewTimesEachPerRender()
    {
        NavigateTo("/p/1/2/3");

        var asked = 0;
        // A type of the app's own, whose Match is read through the name selectors.
        var items = Tree(topCount: 3).Select(BitMenuButtonCurrentRowItem.From).ToList();
        var com = RenderComponent<BitMenuButton<BitMenuButtonCurrentRowItem>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.NameSelectors, new BitMenuButtonNameSelectors<BitMenuButtonCurrentRowItem>
            {
                Match = { Selector = i => { asked++; return i.Match; } }
            });
        });
        Assert.AreEqual(3, MarkedRows(com).Count);

        asked = 0;
        com.Render(parameters => parameters.Add(p => p.Items, items));

        // 3 + 9 + 36 items, the leaves asked twice each (once more by the matcher, as they have a Match). Every submenu
        // row walking all the items below it, and every leaf asking again for its own row, was 225 (84 now).
        Assert.IsTrue(asked <= 48 * 2, $"{asked} reads for 48 items");
        Assert.AreEqual(3, MarkedRows(com).Count);
    }

    [TestMethod]
    public void AnItemEditedInPlaceShouldBeMarkedOnTheMenusNextRender()
    {
        NavigateTo("/p/1/2/3");

        var items = Tree();
        var com = RenderMenu(items, open: false);

        com.Find(".bit-mnb-opb").Click();
        com.WaitForAssertion(() => CollectionAssert.AreEquivalent(new[] { "T1", "M12", "L123" }, MarkedRows(com)));

        // The app points another item at the current page, and the menu closes and opens again on its own: no
        // parameter of it is set, and nothing navigates.
        items[0].ChildItems[0].ChildItems[0].Href = "/p/1/2/3";
        com.Find(".bit-mnb-opb").Click();
        com.Find(".bit-mnb-opb").Click();

        com.WaitForAssertion(() => CollectionAssert.AreEquivalent(new[] { "T0", "M00", "L000", "T1", "M12", "L123" }, MarkedRows(com)));
    }

    [TestMethod]
    public void ASubmenuShouldBeMarkedWhileTheCurrentOptionIsInIt()
    {
        NavigateTo("/saw");

        var com = RenderComponent<BitMenuButtonCurrentRowTest>();
        Assert.IsFalse(Row(com, "Tools").ClassList.Contains("bit-mnb-cur"));

        com.InvokeAsync(() => com.Instance.Slot.Toggle(true));
        Assert.IsTrue(Row(com, "Tools").ClassList.Contains("bit-mnb-cur"));

        com.InvokeAsync(() => com.Instance.Slot.Toggle(false));
        Assert.IsFalse(Row(com, "Tools").ClassList.Contains("bit-mnb-cur"));
    }

    [TestMethod]
    public void ASubmenuRowRenderingOnItsOwnShouldFollowAnOptionPointedAtTheCurrentPage()
    {
        NavigateTo("/butil");

        var com = RenderComponent<BitMenuButtonCurrentRowTest>();
        Assert.IsFalse(Row(com, "Products").ClassList.Contains("bit-mnb-cur"));

        com.Render(p => p.Add(c => c.ButilHref, "/butil"));
        Assert.AreEqual("page", Row(com, "Butil").GetAttribute("aria-current"));

        // Opening its submenu renders the row of Products alone, which reads the option's new address.
        Row(com, "Products").Click();
        Assert.IsTrue(Row(com, "Products").ClassList.Contains("bit-mnb-cur"));
    }

    private static List<BitMenuButtonItem> Tree(int topCount = 2)
    {
        var top = new List<BitMenuButtonItem>();
        for (var a = 0; a < topCount; a++)
        {
            var mid = new List<BitMenuButtonItem>();
            for (var b = 0; b < 3; b++)
            {
                var leaves = new List<BitMenuButtonItem>();
                for (var c = 0; c < 4; c++)
                {
                    leaves.Add(new() { Text = $"L{a}{b}{c}", Key = $"L{a}{b}{c}", Href = $"/p/{a}/{b}/{c}", Match = BitNavMatch.Exact });
                }
                mid.Add(new() { Text = $"M{a}{b}", Key = $"M{a}{b}", ChildItems = leaves });
            }
            top.Add(new() { Text = $"T{a}", Key = $"T{a}", ChildItems = mid });
        }
        return top;
    }

    private IRenderedComponent<BitMenuButton<BitMenuButtonItem>> RenderMenu(List<BitMenuButtonItem> items, bool open = true)
    {
        return RenderComponent<BitMenuButton<BitMenuButtonItem>>(parameters =>
        {
            // Left unset when closed, so a click opens it.
            if (open) parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Text, "Menu");
            parameters.Add(p => p.Items, items);
        });
    }

    private void NavigateTo(string url) => Services.GetRequiredService<NavigationManager>().NavigateTo(url);

    private static List<string> MarkedRows<T>(IRenderedComponent<T> com) where T : IComponent
    {
        return com.FindAll(".bit-mnb-itm.bit-mnb-cur").Select(RowText).ToList();
    }

    private static AngleSharp.Dom.IElement Row<T>(IRenderedComponent<T> com, string text) where T : IComponent
    {
        return com.FindAll(".bit-mnb-itm").First(r => RowText(r) == text);
    }

    // The text of the row itself, without the rows of the submenu it opens.
    private static string RowText(AngleSharp.Dom.IElement row)
    {
        return row.QuerySelector(".bit-mnb-btx")!.TextContent.Trim();
    }
}

// An option shown and hidden by a component of the app's own, which renders nothing else.
public class BitMenuButtonCurrentRowItem
{
    public string? Text { get; set; }

    public string? Href { get; set; }

    public BitNavMatch? Match { get; set; }

    public List<BitMenuButtonCurrentRowItem> ChildItems { get; set; } = [];

    public static BitMenuButtonCurrentRowItem From(BitMenuButtonItem item) => new()
    {
        Text = item.Text,
        Href = item.Href,
        Match = item.Match,
        ChildItems = item.ChildItems.Select(From).ToList()
    };
}

public class BitMenuButtonCurrentRowSlot : ComponentBase
{
    private bool _shown;

    public void Toggle(bool shown)
    {
        _shown = shown;
        StateHasChanged();
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (_shown is false) return;

        builder.OpenComponent<BitMenuButtonOption>(0);
        builder.AddComponentParameter(1, nameof(BitMenuButtonOption.Text), "Saw");
        builder.AddComponentParameter(2, nameof(BitMenuButtonOption.Href), "/saw");
        builder.AddComponentParameter(3, nameof(BitMenuButtonOption.Match), (BitNavMatch?)BitNavMatch.Exact);
        builder.CloseComponent();
    }
}
