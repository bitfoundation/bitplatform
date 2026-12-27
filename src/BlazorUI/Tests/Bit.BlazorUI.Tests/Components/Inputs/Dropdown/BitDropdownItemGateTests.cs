using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs.Dropdown;

/// <summary>
/// A dropdown of the Items API keeps its item caches over a parameter pass that changes none of their inputs, and an
/// item renders only when what it draws changed (_BitDropdownItem.ShouldRender). These pin that nothing an item shows
/// goes stale for it: a new or longer collection, the selection, the class and style parts changed in place, a template
/// reading the page - and that an item or a value edited in place in a collection that kept its count is picked up by
/// RefreshItemsAsync, since reading every item on every pass to find such an edit is the cost the caches save.
/// </summary>
[TestClass]
public class BitDropdownItemGateTests : BunitTestContext
{
    private static List<BitDropdownItem<string>> MakeItems(int count)
        => [.. Enumerable.Range(1, count).Select(i => new BitDropdownItem<string> { Text = $"Item {i}", Value = $"v{i}" })];

    private static List<string> Texts(IRenderedComponent<BitDropdown<BitDropdownItem<string>, string>> component)
        => [.. component.FindAll(".bit-drp-itx").Select(e => e.TextContent.Trim())];

    [TestMethod]
    public void AnItemAddedToTheSameCollectionIsShownAfterTheNextPass()
    {
        var items = MakeItems(3);
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(p => p.Add(x => x.IsOpen, true).Add(x => x.Items, items));

        items.Add(new() { Text = "Item 4", Value = "v4" });
        component.Render(p => p.Add(x => x.Items, items));

        CollectionAssert.AreEqual(new[] { "Item 1", "Item 2", "Item 3", "Item 4" }, Texts(component));
    }

    [TestMethod]
    public void AnotherCollectionIsShownAfterTheNextPass()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(p => p.Add(x => x.IsOpen, true).Add(x => x.Items, MakeItems(3)));

        component.Render(p => p.Add(x => x.Items, [new BitDropdownItem<string> { Text = "Other", Value = "o" }]));

        CollectionAssert.AreEqual(new[] { "Other" }, Texts(component));
    }

    [TestMethod]
    public async Task AnItemEditedInPlaceInACollectionThatKeptItsCountIsShownAfterRefreshItemsAsync()
    {
        var items = MakeItems(3);
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(p => p.Add(x => x.IsOpen, true).Add(x => x.Items, items));

        items[1].Text = "Edited";
        component.Render(p => p.Add(x => x.Items, items));

        // By design, the same collection with the same count is taken as unchanged by a pass...
        CollectionAssert.AreEqual(new[] { "Item 1", "Item 2", "Item 3" }, Texts(component));

        // ...and RefreshItemsAsync is what re-reads it.
        await component.InvokeAsync(component.Instance.RefreshItemsAsync);

        CollectionAssert.AreEqual(new[] { "Item 1", "Edited", "Item 3" }, Texts(component));
    }

    [TestMethod]
    public async Task AValueSwappedInPlaceInValuesThatKeptTheirCountIsSelectedAfterRefreshItemsAsync()
    {
        var items = MakeItems(3);
        var values = new List<string?> { "v1" };
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(p =>
        {
            p.Add(p => p.IsOpen, true);
            p.Add(x => x.Items, items);
            p.Add(x => x.MultiSelect, true);
            p.Add(x => x.Values, values);
        });

        Assert.AreEqual(1, component.FindAll(".bit-drp-chd").Count);

        values.Add("v2");
        component.Render(p => p.Add(x => x.Values, values));

        // A value added in place changes the count, which a pass notices.
        Assert.AreEqual(2, component.FindAll(".bit-drp-chd").Count);

        values[1] = "v3";
        await component.InvokeAsync(component.Instance.RefreshItemsAsync);

        var selected = component.FindAll(".bit-drp-chd").Select(e => e.QuerySelector(".bit-drp-itx")!.TextContent.Trim()).ToList();
        CollectionAssert.AreEqual(new[] { "Item 1", "Item 3" }, selected);
    }

    [TestMethod]
    public void TheSelectionIsDrawnOnTheItemsItReaches()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(p =>
        {
            p.Add(p => p.IsOpen, true);
            p.Add(x => x.Items, MakeItems(3));
            p.Add(x => x.Value, "v1");
        });

        CollectionAssert.AreEqual(new[] { "Item 1" }, SelectedTexts(component));

        component.Render(p => p.Add(x => x.Value, "v2"));

        CollectionAssert.AreEqual(new[] { "Item 2" }, SelectedTexts(component));

        // A single selection is drawn on the item's own button.
        static List<string> SelectedTexts(IRenderedComponent<BitDropdown<BitDropdownItem<string>, string>> component)
            => [.. component.FindAll("[role=option][aria-selected=true]").Select(e => e.QuerySelector(".bit-drp-itx")!.TextContent.Trim())];
    }

    [TestMethod]
    public void ClassesChangedInPlaceReachTheItemsAfterTheNextPass()
    {
        var classes = new BitDropdownClassStyles { ItemText = "first" };
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(p =>
        {
            p.Add(x => x.Items, MakeItems(2));
            p.Add(x => x.Classes, classes);
        });

        classes.ItemText = "second";
        component.Render(p => p.Add(x => x.Classes, classes));

        Assert.IsTrue(component.FindAll(".bit-drp-itx").All(e => e.ClassList.Contains("second")));
    }

    [TestMethod]
    public void AnItemTemplateReadingThePageIsDrawnAgainOnEveryPass()
    {
        // A template written on a page is a delegate equal to the one before (the same method of the same page), whatever
        // it reads: the items must not take an equal template for an unchanged one.
        var page = new TemplatePage();
        var items = MakeItems(2);
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(p =>
        {
            p.Add(x => x.Items, items);
            p.Add(x => x.ItemTemplate, page.Template);
        });

        page.Suffix = "after";
        component.Render(p => p.Add(x => x.ItemTemplate, page.Template));

        Assert.IsTrue(component.FindAll(".page-template").All(e => e.TextContent.EndsWith("after")));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ATemplateTakenAwayLeavesNothingOfItselfOnTheItems(bool header)
    {
        List<BitDropdownItem<string>> items = [new() { Text = "Group", ItemType = BitDropdownItemType.Header }, .. MakeItems(2)];
        var page = new TemplatePage();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(p =>
        {
            p.Add(x => x.IsOpen, true);
            p.Add(x => x.Items, items);
            if (header) p.Add(x => x.HeaderTemplate, page.Template);
            else p.Add(x => x.ItemTemplate, page.Template);
        });
        Assert.AreNotEqual(0, component.FindAll(".page-template").Count);

        component.Render(p =>
        {
            if (header) p.Add(x => x.HeaderTemplate, (RenderFragment<BitDropdownItem<string>>?)null);
            else p.Add(x => x.ItemTemplate, (RenderFragment<BitDropdownItem<string>>?)null);
        });

        Assert.AreEqual(0, component.FindAll(".page-template").Count);
        CollectionAssert.AreEqual(new[] { "Item 1", "Item 2" }, Texts(component));
    }

    [TestMethod]
    public void AParentPassThatChangesNothingRendersNoItem()
    {
        var items = MakeItems(5);
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(p => p.Add(x => x.IsOpen, true).Add(x => x.Items, items));
        var before = component.FindComponents<_BitDropdownItem<BitDropdownItem<string>, string>>().Select(c => c.RenderCount).ToList();

        component.Render(p => p.Add(x => x.Items, items));

        CollectionAssert.AreEqual(before, component.FindComponents<_BitDropdownItem<BitDropdownItem<string>, string>>().Select(c => c.RenderCount).ToList());
    }

    private sealed class TemplatePage
    {
        public string Suffix { get; set; } = "before";

        public RenderFragment Template(BitDropdownItem<string> item) => builder =>
        {
            builder.OpenElement(0, "span");
            builder.AddAttribute(1, "class", "page-template");
            builder.AddContent(2, $"{item.Text} {Suffix}");
            builder.CloseElement();
        };
    }

    [TestMethod]
    public void EverySearchOfADropdownOfOptionsShowsItsOwnMatches()
    {
        var component = RenderComponent<BitDropdown<BitDropdownOption<string>, string>>(p =>
        {
            p.Add(x => x.IsOpen, true);
            p.Add(x => x.Immediate, true);
            p.Add(x => x.ShowSearchBox, true);
            foreach (var text in new[] { "Banana", "Blueberry", "Cherry" })
            {
                p.AddChildContent<BitDropdownOption<string>>(o => o.Add(x => x.Text, text).Add(x => x.Value, text));
            }
        });

        string[] Search(string term)
        {
            component.Find(".bit-drp-sin").Input(term);
            return [.. component.FindAll(".bit-drp-itx").Select(e => e.TextContent.Trim())];
        }

        CollectionAssert.AreEqual(new[] { "Banana", "Blueberry" }, Search("b"));
        CollectionAssert.AreEqual(new[] { "Banana" }, Search("ba"));
        CollectionAssert.AreEqual(new[] { "Banana" }, Search("ban"));
        CollectionAssert.AreEqual(new[] { "Blueberry" }, Search("bl"));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AValueAddedInPlaceReachesTheSelectionTheSelectAllAndTheHiddenItems(bool lazy)
    {
        var values = new List<string?> { "v1", "v2" };
        IEnumerable<string?> bound = lazy ? values.Where(v => v is not null) : values;
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(p =>
        {
            p.Add(x => x.IsOpen, true);
            p.Add(x => x.Items, MakeItems(3));
            p.Add(x => x.MultiSelect, true);
            p.Add(x => x.ShowSelectAll, true);
            p.Add(x => x.Values, bound);
        });
        // Without the text of the select all, which is an item of the list as well.
        string[] Shown() => [.. Texts(component).Where(t => t.StartsWith("Item"))];
        string? SelectAll() => component.FindAll("[aria-checked]").First().GetAttribute("aria-checked");
        Assert.AreEqual("mixed", SelectAll());

        values.Add("v3");
        component.Render(p => p.Add(x => x.Values, bound));

        Assert.AreEqual("true", SelectAll());
        Assert.AreEqual(3, component.Instance.SelectedItems.Count);
        Assert.AreEqual(4, component.FindAll(".bit-drp-chd").Count, "the three items and the select all");

        values.Remove("v3");
        component.Render(p => p.Add(x => x.Values, bound).Add(x => x.HideSelectedItems, true));
        CollectionAssert.AreEqual(new[] { "Item 3" }, Shown());

        values.Add("v3");
        component.Render(p => p.Add(x => x.Values, bound));
        Assert.IsEmpty(Shown());
    }

    [TestMethod]
    public void TheItemACommitWouldTakeFollowsTheParametersItHangsOn()
    {
        var items = MakeItems(2);
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(p =>
        {
            p.Add(x => x.Combo, true);
            p.Add(x => x.Immediate, true);
            p.Add(x => x.Items, items);
            p.Add(x => x.AutoSelectFirstMatch, true);
        });
        component.Find(".bit-drp-inp").Input("ite");
        string? Active() => component.Find(".bit-drp-inp").GetAttribute("aria-activedescendant");
        Assert.IsNotNull(Active());

        component.Render(p => p.Add(x => x.AutoSelectFirstMatch, false));
        Assert.IsNull(Active());

        component.Render(p => p.Add(x => x.FindItemFunction, (all, _) => all.Last()));
        Assert.IsNotNull(Active());
    }

    [TestMethod]
    public void TheSameTermSearchedForAgainRunsTheSearchFunctionAgain()
    {
        var prefix = "Item 1";
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(p =>
        {
            p.Add(x => x.IsOpen, true);
            p.Add(x => x.Immediate, true);
            p.Add(x => x.ShowSearchBox, true);
            p.Add(x => x.Items, MakeItems(3));
            p.Add(x => x.SearchFunction, (items, _) => [.. items.Where(i => i.Text!.StartsWith(prefix))]);
        });

        component.Find(".bit-drp-sin").Input("it");
        CollectionAssert.AreEqual(new[] { "Item 1" }, Texts(component));

        component.Find(".bit-drp-sin").Input(string.Empty);
        prefix = "Item 2";
        component.Find(".bit-drp-sin").Input("it");

        CollectionAssert.AreEqual(new[] { "Item 2" }, Texts(component));
    }

    [TestMethod]
    public void AnotherValueComparerSelectsTheItemsItNames()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(p =>
        {
            p.Add(x => x.IsOpen, true);
            p.Add(x => x.MultiSelect, true);
            p.Add(x => x.Items, [new BitDropdownItem<string> { Text = "Apple", Value = "a" }]);
            p.Add(x => x.Values, new List<string?> { "A" });
        });
        Assert.AreEqual(0, component.Instance.SelectedItems.Count);

        component.Render(p => p.Add(x => x.ValueComparer, System.StringComparer.OrdinalIgnoreCase));

        Assert.AreEqual(1, component.Instance.SelectedItems.Count);
        Assert.AreEqual(1, component.FindAll(".bit-drp-chd").Count);
    }
}
