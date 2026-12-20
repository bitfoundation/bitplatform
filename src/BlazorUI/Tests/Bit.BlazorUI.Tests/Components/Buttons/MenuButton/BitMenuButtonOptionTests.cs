using System;
using System.Collections.Generic;
using System.Linq;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Buttons.MenuButton;

/// <summary>
/// The BitMenuButtonOption on its own: what its parameters put into the item the menu button renders for it (its text,
/// secondary text, icon, tooltip, name, class and style, link, template), the rows it can be instead of an item (a header,
/// a separator), its own click and disabled state, its checked state (checkable, bound two ways, or one of a radio group),
/// and the options nested in it, which join its submenu rather than the menu as they are added and removed at run time.
/// </summary>
[TestClass]
public class BitMenuButtonOptionTests : BunitTestContext
{
    [TestMethod]
    public void BitMenuButtonOptionShouldRenderItsTextSecondaryTextTitleAndAriaLabelOnItsItem()
    {
        var component = RenderMenu(menu =>
        {
            menu.AddChildContent<BitMenuButtonOption>(o => o
                .Add(p => p.Text, "Save")
                .Add(p => p.SecondaryText, "Ctrl+S")
                .Add(p => p.Title, "Save the file")
                .Add(p => p.AriaLabel, "Save the document"));
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "Open"));
        });

        var items = component.FindAll(".bit-mnb-itm");

        Assert.AreEqual("Save", items[0].QuerySelector(".bit-mnb-btx")!.TextContent.Trim());
        Assert.AreEqual("Ctrl+S", items[0].QuerySelector(".bit-mnb-isc")!.TextContent.Trim());
        Assert.AreEqual("Save the file", items[0].GetAttribute("title"));
        Assert.AreEqual("Save the document", items[0].GetAttribute("aria-label"));
        Assert.AreEqual("menuitem", items[0].GetAttribute("role"));

        Assert.IsNull(items[1].QuerySelector(".bit-mnb-isc"));
        Assert.IsNull(items[1].GetAttribute("title"));
        Assert.IsNull(items[1].GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitMenuButtonOptionShouldPutItsClassAndStyleOnItsItem()
    {
        var component = RenderMenu(menu =>
        {
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "Save").Add(p => p.Class, "own-item").Add(p => p.Style, "color:red"));
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "Open"));
        });

        var items = component.FindAll(".bit-mnb-itm");

        Assert.IsTrue(items[0].ClassList.Contains("own-item"));
        StringAssert.StartsWith(items[0].GetAttribute("style"), "color:red");
        Assert.IsFalse(items[1].ClassList.Contains("own-item"));
        Assert.IsFalse(items[1].GetAttribute("style")!.Contains("color:red"));
    }

    [TestMethod]
    public void BitMenuButtonOptionShouldRenderItsIconPreferringTheIconInfoOverTheIconName()
    {
        var component = RenderMenu(menu =>
        {
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "A").Add(p => p.IconName, "Save"));
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "B").Add(p => p.IconName, "Save").Add(p => p.Icon, BitIconInfo.Css("my-icon")));
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "C"));
        });

        var items = component.FindAll(".bit-mnb-itm");

        Assert.IsTrue(items[0].QuerySelector(".bit-mnb-iic")!.ClassList.Contains("bit-icon--Save"));

        var info = items[1].QuerySelector(".bit-mnb-iic")!;
        Assert.IsTrue(info.ClassList.Contains("my-icon"));
        Assert.IsFalse(info.ClassList.Contains("bit-icon--Save"));

        Assert.IsNull(items[2].QuerySelector(".bit-mnb-iic"));
    }

    [TestMethod]
    public void BitMenuButtonOptionShouldRenderAsALinkThatOpensSafelyInANewTab()
    {
        var component = RenderMenu(menu =>
        {
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "Docs").Add(p => p.Href, "https://bitplatform.dev").Add(p => p.Target, "_blank"));
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "Home").Add(p => p.Href, "/"));
        });

        var links = component.FindAll("a.bit-mnb-itm");

        Assert.AreEqual(2, links.Count);
        Assert.AreEqual("https://bitplatform.dev", links[0].GetAttribute("href"));
        Assert.AreEqual("_blank", links[0].GetAttribute("target"));
        StringAssert.Contains(links[0].GetAttribute("rel"), "noopener");
        Assert.AreEqual("/", links[1].GetAttribute("href"));
        Assert.IsNull(links[1].GetAttribute("target"));
    }

    [TestMethod]
    public void BitMenuButtonOptionShouldRenderItsTemplateWithItselfAsTheContext()
    {
        var component = RenderMenu(menu =>
        {
            menu.AddChildContent<BitMenuButtonOption>(o => o
                .Add(p => p.Text, "Custom")
                .Add(p => p.Key, "custom")
                .Add(p => p.Template, option => $"<span class=\"tpl\">{option.Text}:{option.Key}</span>"));
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "Plain"));
        });

        var items = component.FindAll(".bit-mnb-itm");

        Assert.AreEqual("Custom:custom", items[0].QuerySelector(".tpl")!.TextContent);
        Assert.IsNull(items[0].QuerySelector(".bit-mnb-btx"));
        Assert.AreEqual("Plain", items[1].QuerySelector(".bit-mnb-btx")!.TextContent.Trim());
    }

    [TestMethod]
    public void BitMenuButtonOptionShouldRenderAHeaderOrASeparatorRowInsteadOfAnItem()
    {
        var component = RenderMenu(menu =>
        {
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "Files").Add(p => p.IsHeader, true).Add(p => p.Class, "own-header"));
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "Open"));
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.IsSeparator, true));
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "Exit"));
        });

        var header = component.Find(".bit-mnb-ihd");
        var separator = component.Find(".bit-mnb-isp");

        Assert.AreEqual("Files", header.TextContent.Trim());
        Assert.AreEqual("presentation", header.GetAttribute("role"));
        Assert.IsTrue(header.ClassList.Contains("own-header"));
        Assert.AreEqual("separator", separator.GetAttribute("role"));

        // Neither is an item of the menu.
        CollectionAssert.AreEqual(new[] { "Open", "Exit" },
                                  component.FindAll(".bit-mnb-itm .bit-mnb-btx").Select(t => t.TextContent.Trim()).ToArray());
    }

    [TestMethod]
    public void BitMenuButtonOptionShouldRaiseItsOwnClickWithItself()
    {
        BitMenuButtonOption? clicked = null;
        BitMenuButtonOption? menuClicked = null;

        var component = RenderMenu(menu =>
        {
            menu.Add(p => p.OnClick, (BitMenuButtonOption o) => menuClicked = o);
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "Save").Add(p => p.OnClick, (BitMenuButtonOption o) => clicked = o));
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "Open"));
        });

        component.FindAll(".bit-mnb-itm")[0].Click();

        var save = component.FindComponents<BitMenuButtonOption>()[0].Instance;

        Assert.AreSame(save, clicked);
        Assert.AreSame(save, menuClicked);

        clicked = null;
        component.FindAll(".bit-mnb-itm")[1].Click();

        Assert.IsNull(clicked);
    }

    [TestMethod]
    public void BitMenuButtonOptionDisabledShouldSaySoAndNotRaiseItsClick()
    {
        var clicks = 0;

        var component = RenderMenu(menu =>
        {
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "Save").Add(p => p.IsDisabled, true).Add(p => p.OnClick, (BitMenuButtonOption _) => clicks++));
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "Open"));
        });

        var items = component.FindAll(".bit-mnb-itm");

        Assert.IsTrue(items[0].HasAttribute("disabled"));
        Assert.AreEqual("true", items[0].GetAttribute("aria-disabled"));
        Assert.IsFalse(items[1].HasAttribute("disabled"));
        Assert.IsNull(items[1].GetAttribute("aria-disabled"));

        items[0].Click();

        Assert.AreEqual(0, clicks);
    }

    [TestMethod]
    public void BitMenuButtonOptionDisabledWithAHrefShouldNotRenderALink()
    {
        var component = RenderMenu(menu =>
        {
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "Docs").Add(p => p.Href, "/docs").Add(p => p.IsDisabled, true));
        });

        Assert.AreEqual(0, component.FindAll("a.bit-mnb-itm").Count);
        Assert.AreEqual("true", component.Find(".bit-mnb-itm").GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void BitMenuButtonOptionCheckableShouldToggleItsBoundCheckedState()
    {
        var component = RenderComponent<BitMenuButtonOptionTest>();

        var grid = component.FindAll(".bit-mnb-itm").Single(i => i.TextContent.Contains("Grid"));

        Assert.AreEqual("menuitemcheckbox", grid.GetAttribute("role"));
        Assert.AreEqual("false", grid.GetAttribute("aria-checked"));

        grid.Click();

        Assert.IsTrue(component.Instance.GridChecked);
        Assert.IsTrue(component.FindComponents<BitMenuButtonOption>().Single(o => o.Instance.Text == "Grid").Instance.IsChecked);

        grid = component.FindAll(".bit-mnb-itm").Single(i => i.TextContent.Contains("Grid"));
        Assert.AreEqual("true", grid.GetAttribute("aria-checked"));
        Assert.IsTrue(grid.ClassList.Contains("bit-mnb-chk"));

        grid.Click();

        Assert.IsFalse(component.Instance.GridChecked);
        Assert.AreEqual("false", component.FindAll(".bit-mnb-itm").Single(i => i.TextContent.Contains("Grid")).GetAttribute("aria-checked"));
    }

    [TestMethod]
    public void BitMenuButtonOptionCheckableShouldKeepItsCheckedStateWithoutABinding()
    {
        var changes = new List<bool>();

        var component = RenderMenu(menu =>
        {
            menu.AddChildContent<BitMenuButtonOption>(o => o
                .Add(p => p.Text, "Wrap")
                .Add(p => p.Checkable, true)
                .Add(p => p.IsCheckedChanged, (bool v) => changes.Add(v)));
        });

        component.Find(".bit-mnb-itm").Click();

        Assert.IsTrue(component.FindComponent<BitMenuButtonOption>().Instance.IsChecked);
        Assert.AreEqual("true", component.Find(".bit-mnb-itm").GetAttribute("aria-checked"));
        CollectionAssert.AreEqual(new[] { true }, changes);
    }

    [TestMethod]
    public void BitMenuButtonOptionOfARadioGroupShouldUncheckTheOtherOptionsOfItsGroupOnly()
    {
        var component = RenderMenu(menu =>
        {
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "Small").Add(p => p.RadioGroup, "size").Add(p => p.IsChecked, true));
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "Large").Add(p => p.RadioGroup, "size"));
            menu.AddChildContent<BitMenuButtonOption>(o => o.Add(p => p.Text, "Bold").Add(p => p.RadioGroup, "weight").Add(p => p.IsChecked, true));
        });

        var items = component.FindAll(".bit-mnb-itm");

        Assert.IsTrue(items.All(i => i.GetAttribute("role") == "menuitemradio"));

        items[1].Click();

        var options = component.FindComponents<BitMenuButtonOption>().Select(o => o.Instance).ToArray();

        Assert.IsFalse(options[0].IsChecked);
        Assert.IsTrue(options[1].IsChecked);
        Assert.IsTrue(options[2].IsChecked);

        // Picking the chosen one again leaves it chosen.
        component.FindAll(".bit-mnb-itm")[1].Click();

        Assert.IsTrue(options[1].IsChecked);
    }

    [TestMethod]
    public void BitMenuButtonOptionNestedOptionsShouldJoinTheSubmenuOfTheirOptionAsTheyAreAddedAndRemoved()
    {
        var component = RenderComponent<BitMenuButtonOptionTest>();

        CollectionAssert.AreEqual(new[] { "Chart", "Grid" }, MenuTexts(component));
        CollectionAssert.AreEqual(new[] { "Bar" }, SubmenuTexts(component));

        component.Render(p => p.Add(c => c.ShowLine, true));

        // The child registers with the option it sits in, never with the menu itself.
        CollectionAssert.AreEqual(new[] { "Chart", "Grid" }, MenuTexts(component));
        CollectionAssert.AreEqual(new[] { "Bar", "Line" }, SubmenuTexts(component));

        component.Render(p => p.Add(c => c.ShowLine, false));

        CollectionAssert.AreEqual(new[] { "Chart", "Grid" }, MenuTexts(component));
        CollectionAssert.AreEqual(new[] { "Bar" }, SubmenuTexts(component));
    }

    [TestMethod]
    public void BitMenuButtonOptionSubmenuShouldReserveItsCheckColumnOnceACheckableChildJoinsIt()
    {
        var component = RenderComponent<BitMenuButtonOptionTest>();

        Assert.IsNull(SubmenuItem(component, "Bar").QuerySelector(".bit-mnb-ick"));

        component.Render(p => p.Add(c => c.ShowLine, true));

        // The sibling that was already there lines up with the checkable one that joined it.
        Assert.IsNotNull(SubmenuItem(component, "Bar").QuerySelector(".bit-mnb-ick"));
        Assert.IsNotNull(SubmenuItem(component, "Line").QuerySelector(".bit-mnb-ick"));
    }

    [TestMethod]
    public void BitMenuButtonOptionSubmenuShouldGiveUpItsCheckColumnOnceItsLastCheckableChildLeavesIt()
    {
        var component = RenderComponent<BitMenuButtonOptionTest>(p => p.Add(c => c.ShowLine, true));

        Assert.IsNotNull(SubmenuItem(component, "Bar").QuerySelector(".bit-mnb-ick"));

        component.Render(p => p.Add(c => c.ShowLine, false));

        // The sibling that is left no longer reserves a column nothing in its submenu needs.
        Assert.IsNull(SubmenuItem(component, "Bar").QuerySelector(".bit-mnb-ick"));
    }

    [TestMethod]
    public void BitMenuButtonOptionOutsideAMenuButtonShouldRenderNothing()
    {
        var component = RenderComponent<BitMenuButtonOption>(parameters => parameters.Add(p => p.Text, "Alone"));

        Assert.AreEqual(string.Empty, component.Markup.Trim());
    }

    private static string[] MenuTexts(IRenderedComponent<BitMenuButtonOptionTest> component)
    {
        return component.FindAll(".bit-mnb-cal:not(.bit-mnb-sub) > ul > li > .bit-mnb-itm .bit-mnb-btx").Select(t => t.TextContent.Trim()).ToArray();
    }

    private static AngleSharp.Dom.IElement SubmenuItem(IRenderedComponent<BitMenuButtonOptionTest> component, string text)
    {
        return component.FindAll(".bit-mnb-sub .bit-mnb-itm").Single(i => i.TextContent.Contains(text));
    }

    private static string[] SubmenuTexts(IRenderedComponent<BitMenuButtonOptionTest> component)
    {
        return component.FindAll(".bit-mnb-sub .bit-mnb-itm .bit-mnb-btx").Select(t => t.TextContent.Trim()).ToArray();
    }

    private IRenderedComponent<BitMenuButton<BitMenuButtonOption>> RenderMenu(
        Action<ComponentParameterCollectionBuilder<BitMenuButton<BitMenuButtonOption>>> build)
    {
        return RenderComponent<BitMenuButton<BitMenuButtonOption>>(parameters =>
        {
            parameters.Add(p => p.Text, "Menu");
            build(parameters);
        });
    }
}
