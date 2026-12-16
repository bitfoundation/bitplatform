using System;
using System.Linq;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Navs.NavBar;

/// <summary>
/// The BitNavBarOption on its own: what its parameters put into the item the navbar renders for it (its text, tooltip,
/// name, icons, class and style, link, template), its disabled state, the aria-current it announces once it is the selected
/// one, and the option itself (with its Key and Data) that the navbar hands back when it is clicked.
/// </summary>
[TestClass]
public class BitNavBarOptionTests : BunitTestContext
{
    [TestMethod]
    public void BitNavBarOptionShouldRenderItsTextTitleAndAriaLabelOnItsItem()
    {
        var component = RenderNavBar(navBar =>
        {
            navBar.AddChildContent<BitNavBarOption>(o => o.Add(p => p.Text, "Home").Add(p => p.Title, "Go home").Add(p => p.AriaLabel, "Home page"));
            navBar.AddChildContent<BitNavBarOption>(o => o.Add(p => p.Text, "Profile"));
        });

        var items = component.FindAll(".bit-nbr-itm");

        Assert.AreEqual("Go home", items[0].GetAttribute("title"));
        Assert.AreEqual("Home page", items[0].GetAttribute("aria-label"));
        Assert.AreEqual("Home", items[0].QuerySelector(".bit-nbr-txt")!.GetAttribute("data-content"));
        Assert.AreEqual("Home", items[0].QuerySelector(".bit-nbr-txc")!.TextContent);

        Assert.IsNull(items[1].GetAttribute("title"));
        Assert.IsNull(items[1].GetAttribute("aria-label"));
        Assert.AreEqual("Profile", items[1].QuerySelector(".bit-nbr-txc")!.TextContent);
    }

    [TestMethod]
    public void BitNavBarOptionShouldAddItsOwnClassAndStyleAfterThoseTheNavBarGivesItsItems()
    {
        var component = RenderNavBar(navBar =>
        {
            navBar.Add(p => p.Classes, new BitNavBarClassStyles { Item = "navbar-item" });
            navBar.Add(p => p.Styles, new BitNavBarClassStyles { Item = "color:blue" });
            navBar.AddChildContent<BitNavBarOption>(o => o.Add(p => p.Text, "Home").Add(p => p.Class, "own-item").Add(p => p.Style, "color:red"));
            navBar.AddChildContent<BitNavBarOption>(o => o.Add(p => p.Text, "Profile"));
        });

        var items = component.FindAll(".bit-nbr-itm");

        Assert.IsTrue(items[0].ClassList.Contains("navbar-item"));
        Assert.IsTrue(items[0].ClassList.Contains("own-item"));
        Assert.AreEqual("color:blue;color:red", items[0].GetAttribute("style"));

        Assert.IsTrue(items[1].ClassList.Contains("navbar-item"));
        Assert.IsFalse(items[1].ClassList.Contains("own-item"));
        Assert.AreEqual("color:blue", items[1].GetAttribute("style"));
    }

    [TestMethod]
    public void BitNavBarOptionShouldRenderALinkToItsUrlThatOpensSafelyInANewTab()
    {
        var component = RenderNavBar(navBar =>
        {
            navBar.AddChildContent<BitNavBarOption>(o => o.Add(p => p.Text, "Docs").Add(p => p.Url, "https://bitplatform.dev").Add(p => p.Target, "_blank"));
            navBar.AddChildContent<BitNavBarOption>(o => o.Add(p => p.Text, "Home").Add(p => p.Url, "/home"));
            navBar.AddChildContent<BitNavBarOption>(o => o.Add(p => p.Text, "Plain"));
        });

        var items = component.FindAll(".bit-nbr-itm");

        Assert.AreEqual("A", items[0].TagName);
        Assert.AreEqual("https://bitplatform.dev", items[0].GetAttribute("href"));
        Assert.AreEqual("_blank", items[0].GetAttribute("target"));
        StringAssert.Contains(items[0].GetAttribute("rel"), "noopener");

        Assert.AreEqual("A", items[1].TagName);
        Assert.AreEqual("/home", items[1].GetAttribute("href"));

        Assert.AreEqual("BUTTON", items[2].TagName);
    }

    [TestMethod]
    public void BitNavBarOptionDisabledShouldSaySoAndNeitherBeSelectedNorReported()
    {
        BitNavBarOption? clicked = null;

        var component = RenderNavBar(navBar =>
        {
            navBar.Add(p => p.OnItemClick, (BitNavBarOption o) => clicked = o);
            navBar.AddChildContent<BitNavBarOption>(o => o.Add(p => p.Text, "Home"));
            navBar.AddChildContent<BitNavBarOption>(o => o.Add(p => p.Text, "Profile").Add(p => p.IsDisabled, true));
            navBar.AddChildContent<BitNavBarOption>(o => o.Add(p => p.Text, "Docs").Add(p => p.Url, "/docs").Add(p => p.IsDisabled, true));
        });

        var items = component.FindAll(".bit-nbr-itm");

        Assert.IsTrue(items[1].ClassList.Contains("bit-nbr-dis"));
        Assert.IsTrue(items[1].HasAttribute("disabled"));
        Assert.AreEqual("true", items[1].GetAttribute("aria-disabled"));

        // A disabled link keeps announcing itself as a link, with nothing to follow.
        Assert.AreEqual("link", items[2].GetAttribute("role"));
        Assert.IsNull(items[2].GetAttribute("href"));
        Assert.AreEqual("true", items[2].GetAttribute("aria-disabled"));

        items[1].Click();

        Assert.IsNull(clicked);
        Assert.IsFalse(component.FindAll(".bit-nbr-itm")[1].ClassList.Contains("bit-nbr-sel"));
    }

    [TestMethod]
    public void BitNavBarOptionShouldRenderItsIconPreferringTheIconInfoOverTheIconName()
    {
        var component = RenderNavBar(navBar =>
        {
            navBar.AddChildContent<BitNavBarOption>(o => o.Add(p => p.Text, "A").Add(p => p.IconName, "Home"));
            navBar.AddChildContent<BitNavBarOption>(o => o.Add(p => p.Text, "B").Add(p => p.IconName, "Home").Add(p => p.Icon, BitIconInfo.Css("my-icon")));
            navBar.AddChildContent<BitNavBarOption>(o => o.Add(p => p.Text, "C"));
        });

        var items = component.FindAll(".bit-nbr-itm");

        Assert.IsTrue(items[0].QuerySelector(".bit-nbr-ico")!.ClassList.Contains("bit-icon--Home"));

        var info = items[1].QuerySelector(".bit-nbr-ico")!;
        Assert.IsTrue(info.ClassList.Contains("my-icon"));
        Assert.IsFalse(info.ClassList.Contains("bit-icon--Home"));

        Assert.IsNull(items[2].QuerySelector(".bit-nbr-ico"));
    }

    [TestMethod]
    public void BitNavBarOptionShouldSwapToItsSelectedIconOnlyWhileItIsSelected()
    {
        var component = RenderNavBar(navBar =>
        {
            navBar.AddChildContent<BitNavBarOption>(o => o.Add(p => p.Text, "Home").Add(p => p.IconName, "Home"));
            navBar.AddChildContent<BitNavBarOption>(o => o
                .Add(p => p.Text, "Profile")
                .Add(p => p.IconName, "Contact")
                .Add(p => p.SelectedIconName, "ContactSolid")
                .Add(p => p.SelectedIcon, BitIconInfo.Css("selected-icon")));
        });

        Assert.IsTrue(component.FindAll(".bit-nbr-ico")[1].ClassList.Contains("bit-icon--Contact"));

        component.FindAll(".bit-nbr-itm")[1].Click();

        // The selected icon info wins over the selected icon name, as the plain ones do.
        var icon = component.FindAll(".bit-nbr-ico")[1];
        Assert.IsTrue(icon.ClassList.Contains("selected-icon"));
        Assert.IsFalse(icon.ClassList.Contains("bit-icon--ContactSolid"));
        Assert.IsFalse(icon.ClassList.Contains("bit-icon--Contact"));

        component.FindAll(".bit-nbr-itm")[0].Click();

        Assert.IsTrue(component.FindAll(".bit-nbr-ico")[1].ClassList.Contains("bit-icon--Contact"));
    }

    [TestMethod]
    public void BitNavBarOptionShouldAnnounceItsOwnKindOfAriaCurrentOnceItIsSelected()
    {
        var component = RenderNavBar(navBar =>
        {
            navBar.AddChildContent<BitNavBarOption>(o => o.Add(p => p.Text, "Step 1").Add(p => p.AriaCurrent, BitNavAriaCurrent.Step));
            navBar.AddChildContent<BitNavBarOption>(o => o.Add(p => p.Text, "Step 2"));
        });

        Assert.IsNull(component.FindAll(".bit-nbr-itm")[0].GetAttribute("aria-current"));

        component.FindAll(".bit-nbr-itm")[0].Click();

        Assert.AreEqual("step", component.FindAll(".bit-nbr-itm")[0].GetAttribute("aria-current"));

        component.FindAll(".bit-nbr-itm")[1].Click();

        Assert.IsNull(component.FindAll(".bit-nbr-itm")[0].GetAttribute("aria-current"));
        Assert.AreEqual("page", component.FindAll(".bit-nbr-itm")[1].GetAttribute("aria-current"));
    }

    [TestMethod]
    public void BitNavBarOptionShouldRenderItsTemplateInsideItsItemWithItselfAsTheContext()
    {
        var component = RenderNavBar(navBar =>
        {
            navBar.AddChildContent<BitNavBarOption>(o => o
                .Add(p => p.Text, "Custom")
                .Add(p => p.Key, "custom")
                .Add(p => p.Template, option => $"<span class=\"tpl\">{option.Text}:{option.Key}</span>"));
            navBar.AddChildContent<BitNavBarOption>(o => o.Add(p => p.Text, "Plain"));
        });

        var items = component.FindAll(".bit-nbr-itm");

        Assert.AreEqual("Custom:custom", items[0].QuerySelector(".tpl")!.TextContent);
        Assert.IsNull(items[0].QuerySelector(".bit-nbr-txt"));
        Assert.IsNotNull(items[1].QuerySelector(".bit-nbr-txt"));
    }

    [TestMethod]
    public void BitNavBarOptionShouldBeHandedBackWithItsKeyAndDataWhenItIsClicked()
    {
        BitNavBarOption? clicked = null;
        BitNavBarOption? selected = null;
        var data = new { Id = 42 };

        var component = RenderNavBar(navBar =>
        {
            navBar.Add(p => p.OnItemClick, (BitNavBarOption o) => clicked = o);
            navBar.Add(p => p.OnSelectItem, (BitNavBarOption o) => selected = o);
            navBar.AddChildContent<BitNavBarOption>(o => o.Add(p => p.Text, "Home").Add(p => p.Key, "home"));
            navBar.AddChildContent<BitNavBarOption>(o => o.Add(p => p.Text, "Profile").Add(p => p.Key, "profile").Add(p => p.Data, data));
        });

        component.FindAll(".bit-nbr-itm")[1].Click();

        var profile = component.FindComponents<BitNavBarOption>()[1].Instance;

        Assert.AreSame(profile, clicked);
        Assert.AreSame(profile, selected);
        Assert.AreEqual("profile", clicked!.Key);
        Assert.AreSame(data, clicked.Data);
    }

    [TestMethod]
    public void BitNavBarOptionOutsideANavBarShouldRenderNothing()
    {
        var component = RenderComponent<BitNavBarOption>(parameters => parameters.Add(p => p.Text, "Alone"));

        Assert.AreEqual(string.Empty, component.Markup.Trim());
    }

    private IRenderedComponent<BitNavBar<BitNavBarOption>> RenderNavBar(Action<ComponentParameterCollectionBuilder<BitNavBar<BitNavBarOption>>> build)
    {
        return RenderComponent<BitNavBar<BitNavBarOption>>(parameters =>
        {
            parameters.Add(p => p.Mode, BitNavMode.Manual);
            build(parameters);
        });
    }
}
