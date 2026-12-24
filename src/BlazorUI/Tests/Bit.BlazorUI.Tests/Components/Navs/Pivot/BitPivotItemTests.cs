using System.Globalization;
using System.Linq;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Navs.Pivot;

/// <summary>
/// The BitPivotItem on its own: what it renders of itself into the tablist (its header template, its own class, style and
/// id, its count), how it joins and leaves the pivot as it is added and removed at run time, and how it keeps the page's
/// activation handlers and its own click away while it is disabled.
/// </summary>
[TestClass]
public class BitPivotItemTests : BunitTestContext
{
    [TestMethod]
    public void BitPivotItemShouldRenderItsHeaderTemplateInPlaceOfItsHeaderText()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>(p => p
                .Add(i => i.HeaderText, "Plain")
                .Add(i => i.Header, (RenderFragment)(builder => builder.AddMarkupContent(0, "<b class=\"custom-header\">Rich</b>"))));
        });

        var tab = component.Find("[role=tab]");

        Assert.AreEqual(1, tab.QuerySelectorAll(".bit-pvti-hdr .custom-header").Length);
        Assert.AreEqual(0, tab.QuerySelectorAll(".bit-pvti-txt").Length);

        // The header text still names the tab for the stylesheet's invisible bold copy.
        Assert.AreEqual("Plain", tab.GetAttribute("data-content"));
    }

    [TestMethod]
    public void BitPivotItemShouldAddItsOwnClassAndStyleToThoseThePivotGivesItsItems()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Classes, new BitPivotClassStyles { HeaderItem = "pivot-item" });
            parameters.Add(p => p.Styles, new BitPivotClassStyles { HeaderItem = "margin:1px" });
            parameters.AddChildContent<BitPivotItem>(p => p
                .Add(i => i.HeaderText, "A")
                .Add(i => i.Class, "own-item")
                .Add(i => i.Style, "color:red"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        var tabs = component.FindAll("[role=tab]");

        Assert.IsTrue(tabs[0].ClassList.Contains("bit-pvti"));
        Assert.IsTrue(tabs[0].ClassList.Contains("pivot-item"));
        Assert.IsTrue(tabs[0].ClassList.Contains("own-item"));
        StringAssert.Contains(tabs[0].GetAttribute("style"), "margin:1px");
        StringAssert.Contains(tabs[0].GetAttribute("style"), "color:red");

        // What one item asks for stays on that item.
        Assert.IsTrue(tabs[1].ClassList.Contains("pivot-item"));
        Assert.IsFalse(tabs[1].ClassList.Contains("own-item"));
        Assert.IsFalse((tabs[1].GetAttribute("style") ?? string.Empty).Contains("color:red"));
    }

    [TestMethod]
    public void BitPivotItemShouldLabelThePanelItSelectsWithItsOwnId()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A").Add(i => i.Id, "first-tab").AddChildContent("First"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B").Add(i => i.Id, "second-tab").AddChildContent("Second"));
        });

        var tabs = component.FindAll("[role=tab]");

        Assert.AreEqual("first-tab", tabs[0].Id);
        Assert.AreEqual("second-tab", tabs[1].Id);
        Assert.AreEqual("first-tab", component.Find("[role=tabpanel]").GetAttribute("aria-labelledby"));

        tabs[1].Click();

        Assert.AreEqual("second-tab", component.Find("[role=tabpanel]").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitPivotItemShouldAlwaysRenderAnIdWhenItIsGivenNone()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        var ids = component.FindAll("[role=tab]").Select(t => t.Id).ToArray();

        // The panel is labelled by the tab, and the pivot reads the order of its tabs off their ids.
        Assert.IsTrue(ids.All(id => string.IsNullOrEmpty(id) is false));
        Assert.AreNotEqual(ids[0], ids[1]);
        Assert.AreEqual(ids[0], component.Find("[role=tabpanel]").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitPivotItemShouldRenderAZeroItemCount()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "Inbox").Add(i => i.ItemCount, 0));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "Sent"));
        });

        var counts = component.FindAll(".bit-pvti-cnr");

        Assert.AreEqual(1, counts.Count);
        Assert.AreEqual("(0)", counts[0].TextContent);
    }

    [TestMethod,
        DataRow("en-US", "12", "345"),
        DataRow("de-DE", "12", "345"),
        DataRow("fr-FR", "12", "345"),
        DataRow("fa-IR", "\u06F1\u06F2", "\u06F3\u06F4\u06F5")]
    public void BitPivotItemShouldWriteItsCountInTheCultureOfTheReader(string name, string thousands, string rest)
    {
        var culture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(name);

            var component = RenderComponent<BitPivot>(parameters =>
            {
                parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Menu);
                parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "Home"));
                parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "Inbox").Add(i => i.ItemCount, 12345));
            });

            component.InvokeAsync(() => component.Instance.OnSetOverflowItems(JsJson.Json<int[]>([1])));

            var expected = $"({thousands}{CultureInfo.CurrentCulture.NumberFormat.NumberGroupSeparator}{rest})";

            Assert.AreEqual(expected, component.Find(".bit-pvti-cnr").TextContent);
            Assert.AreEqual(expected, component.Find(".bit-pvt-mni > span:last-child").TextContent);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [TestMethod]
    public void BitPivotItemShouldRenderItsNewHeaderTextWhenItChanges()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "Draft"));
        });

        var item = component.FindComponent<BitPivotItem>();

        item.Render(p => p.Add(i => i.HeaderText, "Published"));

        var tab = component.Find("[role=tab]");

        Assert.AreEqual("Published", component.Find(".bit-pvti-txt").TextContent);
        Assert.AreEqual("Published", tab.GetAttribute("data-content"));
    }

    [TestMethod]
    public void BitPivotItemShouldJoinThePivotWhenItIsAddedAndLeaveItWhenItIsRemoved()
    {
        var component = RenderComponent<BitPivotItemTest>();

        CollectionAssert.AreEqual(new[] { "a", "b" }, component.Instance.Pivot.Items.Select(i => i.Key).ToArray());

        component.Render(p => p.Add(c => c.Keys, new[] { "a", "b", "c" }));

        CollectionAssert.AreEqual(new[] { "a", "b", "c" }, component.Instance.Pivot.Items.Select(i => i.Key).ToArray());
        CollectionAssert.AreEqual(new[] { "a", "b", "c" }, component.FindAll(".bit-pvti-txt").Select(t => t.TextContent).ToArray());

        component.Render(p => p.Add(c => c.Keys, new[] { "a", "c" }));

        CollectionAssert.AreEqual(new[] { "a", "c" }, component.Instance.Pivot.Items.Select(i => i.Key).ToArray());
        CollectionAssert.AreEqual(new[] { "a", "c" }, component.FindAll(".bit-pvti-txt").Select(t => t.TextContent).ToArray());

        // The tabs left behind count themselves again in the set they now make up.
        var tabs = component.FindAll("[role=tab]");
        Assert.AreEqual("2", tabs[0].GetAttribute("aria-setsize"));
        Assert.AreEqual("2", tabs[1].GetAttribute("aria-posinset"));
    }

    [TestMethod]
    public void BitPivotItemShouldMarkItselfSelectedOnlyWhileItIsTheSelectedOne()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        var items = component.FindComponents<BitPivotItem>();

        Assert.IsTrue(items[0].Instance.IsSelected);
        Assert.IsFalse(items[1].Instance.IsSelected);

        component.FindAll("[role=tab]")[1].Click();

        Assert.IsFalse(items[0].Instance.IsSelected);
        Assert.IsTrue(items[1].Instance.IsSelected);
        Assert.IsFalse(component.FindAll("[role=tab]")[0].ClassList.Contains("bit-pvti-sel"));
        Assert.IsTrue(component.FindAll("[role=tab]")[1].ClassList.Contains("bit-pvti-sel"));
    }

    [TestMethod]
    public void BitPivotItemDisabledShouldRaiseNeitherItsOwnClickNorThePagesActivationHandlers()
    {
        var clicks = 0;
        var pageMouseDowns = 0;
        var pageMouseOvers = 0;

        // The page's handlers are written through the render tree, as the markup would write them.
        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitPivot>(0);
            builder.AddAttribute(1, nameof(BitPivot.ChildContent), (RenderFragment)(items =>
            {
                items.OpenComponent<BitPivotItem>(0);
                items.AddAttribute(1, nameof(BitPivotItem.HeaderText), "A");
                items.CloseComponent();

                items.OpenComponent<BitPivotItem>(2);
                items.AddAttribute(3, nameof(BitPivotItem.HeaderText), "B");
                items.AddAttribute(4, nameof(BitPivotItem.Disabled), true);
                items.AddAttribute(5, nameof(BitPivotItem.OnClick), EventCallback.Factory.Create(this, () => clicks++));
                items.AddAttribute(6, "onmousedown", EventCallback.Factory.Create(this, () => pageMouseDowns++));
                items.AddAttribute(7, "onmouseover", EventCallback.Factory.Create(this, () => pageMouseOvers++));
                items.CloseComponent();
            }));
            builder.CloseComponent();
        });

        var tab = component.FindAll("[role=tab]")[1];

        Assert.IsTrue(tab.ClassList.Contains("bit-dis"));
        Assert.AreEqual("true", tab.GetAttribute("aria-disabled"));

        tab.Click();

        Assert.AreEqual(0, clicks);

        // A pointer that only passes over the tab still reaches the page; one that would activate it does not.
        Assert.ThrowsExactly<MissingEventHandlerException>(() => component.FindAll("[role=tab]")[1].MouseDown());
        component.FindAll("[role=tab]")[1].MouseOver();

        Assert.AreEqual(0, pageMouseDowns);
        Assert.AreEqual(1, pageMouseOvers);
    }

    [TestMethod]
    public void BitPivotItemOutsideAPivotShouldRenderItsTabWithoutThePivotsState()
    {
        var clicks = 0;

        var component = RenderComponent<BitPivotItem>(parameters =>
        {
            parameters.Add(p => p.HeaderText, "Alone");
            parameters.Add(p => p.OnClick, () => clicks++);
        });

        var tab = component.Find("[role=tab]");

        Assert.AreEqual("Alone", component.Find(".bit-pvti-txt").TextContent);
        Assert.AreEqual("false", tab.GetAttribute("aria-selected"));

        // Everything the pivot owns - the tab stop, the panel it controls, its place in the set - is left off.
        Assert.IsNull(tab.GetAttribute("tabindex"));
        Assert.IsNull(tab.GetAttribute("aria-controls"));
        Assert.IsNull(tab.GetAttribute("aria-posinset"));
        Assert.IsNull(tab.GetAttribute("aria-setsize"));
        Assert.AreEqual(0, component.FindAll(".bit-pvti-dbt").Count);

        // With no pivot to hand the click to, the click goes nowhere.
        tab.Click();

        Assert.AreEqual(0, clicks);
    }
}
