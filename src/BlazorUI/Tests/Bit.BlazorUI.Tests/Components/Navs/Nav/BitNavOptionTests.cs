using System.Threading.Tasks;
using System;
using System.Linq;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Navs.Nav;

/// <summary>
/// The BitNavOption on its own: what its parameters put into the item the nav renders for it (its text, tooltip, name,
/// description, icon, badge, class and style, link, templates), its disabled state, the options nested in it as they are
/// added and removed at run time, and its IsExpanded, which the markup hands over on every render of the nav but which
/// only moves the option when its value changes.
/// </summary>
[TestClass]
public class BitNavOptionTests : BunitTestContext
{
    [TestMethod]
    public void BitNavOptionShouldRenderItsTextTitleAndAriaLabelOnItsItem()
    {
        var component = RenderNav(nav =>
        {
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.Text, "Home").Add(p => p.Title, "Go home").Add(p => p.AriaLabel, "Home page"));
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.Text, "About"));
        });

        var home = Item(component, "Home");
        var about = Item(component, "About");

        Assert.AreEqual("Go home", home.GetAttribute("title"));
        Assert.AreEqual("Home page", home.GetAttribute("aria-label"));

        // With no title of its own an item is titled after its text, and it is named by its content.
        Assert.AreEqual("About", about.GetAttribute("title"));
        Assert.IsNull(about.GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitNavOptionShouldPutItsClassAndStyleOnItsListItem()
    {
        var component = RenderNav(nav =>
        {
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.Text, "Home").Add(p => p.Class, "own-item").Add(p => p.Style, "color:red"));
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.Text, "About"));
        });

        var listItems = component.FindAll("li[role=listitem]");

        Assert.IsTrue(listItems[0].ClassList.Contains("own-item"));
        Assert.AreEqual("color:red", listItems[0].GetAttribute("style"));
        Assert.IsFalse(listItems[1].ClassList.Contains("own-item"));
        Assert.IsTrue(string.IsNullOrEmpty(listItems[1].GetAttribute("style")));
    }

    [TestMethod]
    public void BitNavOptionShouldRenderALinkToItsUrlThatOpensSafelyInANewTab()
    {
        var component = RenderNav(nav =>
        {
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.Text, "Docs").Add(p => p.Url, "https://bitplatform.dev").Add(p => p.Target, "_blank"));
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.Text, "Home").Add(p => p.Url, "/home"));
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.Text, "Plain"));
        });

        var docs = Item(component, "Docs");
        var home = Item(component, "Home");
        var plain = Item(component, "Plain");

        Assert.AreEqual("A", docs.TagName);
        Assert.AreEqual("https://bitplatform.dev", docs.GetAttribute("href"));
        Assert.AreEqual("_blank", docs.GetAttribute("target"));
        StringAssert.Contains(docs.GetAttribute("rel"), "noopener");

        Assert.AreEqual("A", home.TagName);
        Assert.AreEqual("/home", home.GetAttribute("href"));
        Assert.IsNull(home.GetAttribute("target"));

        // An option with no URL is a button.
        Assert.AreEqual("BUTTON", plain.TagName);
    }

    [TestMethod]
    public void BitNavOptionDisabledShouldDropItsLinkAndSaySo()
    {
        BitNavOption? clicked = null;

        var component = RenderNav(nav =>
        {
            nav.Add(p => p.OnItemClick, (BitNavOption o) => clicked = o);
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.Text, "Docs").Add(p => p.Url, "/docs").Add(p => p.IsDisabled, true));
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.Text, "Plain").Add(p => p.IsDisabled, true));
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.Text, "Home").Add(p => p.Url, "/home"));
        });

        var docs = Item(component, "Docs");
        var plain = Item(component, "Plain");

        Assert.IsNull(docs.GetAttribute("href"));
        Assert.AreEqual("true", docs.GetAttribute("aria-disabled"));
        Assert.AreEqual("-1", docs.GetAttribute("tabindex"));

        Assert.IsTrue(plain.HasAttribute("disabled"));
        Assert.AreEqual("true", plain.GetAttribute("aria-disabled"));

        Assert.IsNull(Item(component, "Home").GetAttribute("aria-disabled"));

        docs.Click();

        Assert.IsNull(clicked);
    }

    [TestMethod]
    public void BitNavOptionShouldRenderItsIconPreferringTheIconInfoOverTheIconName()
    {
        var component = RenderNav(nav =>
        {
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.Text, "A").Add(p => p.IconName, "Home"));
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.Text, "B").Add(p => p.IconName, "Home").Add(p => p.Icon, BitIconInfo.Css("my-icon")));
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.Text, "C"));
        });

        Assert.IsTrue(Item(component, "A").QuerySelector(".bit-nav-iic")!.ClassList.Contains("bit-icon--Home"));

        var info = Item(component, "B").QuerySelector(".bit-nav-iic")!;
        Assert.IsTrue(info.ClassList.Contains("my-icon"));
        Assert.IsFalse(info.ClassList.Contains("bit-icon--Home"));

        Assert.IsNull(Item(component, "C").QuerySelector(".bit-nav-iic"));
    }

    [TestMethod]
    public void BitNavOptionShouldRenderItsDescriptionAndDescribeItsItemWithIt()
    {
        var component = RenderNav(nav =>
        {
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.Text, "Reports").Add(p => p.Description, "Monthly summaries"));
        });

        var item = Item(component, "Reports");
        var description = item.QuerySelector(".bit-nav-des")!;

        Assert.AreEqual("Monthly summaries", description.TextContent.Trim());
        Assert.AreEqual(description.Id, item.GetAttribute("aria-describedby"));

        // Named by its content with the description hidden from it, so the description is announced as one rather
        // than as part of the name, and no aria-label leaves the text it shows outside the name.
        Assert.IsNull(item.GetAttribute("aria-label"));
        Assert.AreEqual("true", description.GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitNavOptionShouldFoldItsBadgeIntoItsName()
    {
        var component = RenderNav(nav =>
        {
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.Text, "Inbox").Add(p => p.Badge, "3"));
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.Text, "Alerts").Add(p => p.Dot, true).Add(p => p.BadgeAriaLabel, "new"));
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.Text, "Sent").Add(p => p.Badge, "9").Add(p => p.AriaLabel, "Sent mail"));
        });

        var inbox = Item(component, "Inbox");
        Assert.AreEqual("3", inbox.QuerySelector(".bit-nav-bdg")!.TextContent);
        Assert.AreEqual("true", inbox.QuerySelector(".bit-nav-bdg")!.GetAttribute("aria-hidden"));
        Assert.AreEqual(" (3)", inbox.QuerySelector(".bit-nav-vhd")!.TextContent);

        var alerts = Item(component, "Alerts");
        Assert.IsNotNull(alerts.QuerySelector(".bit-nav-bdg.bit-nav-bdt"));
        Assert.AreEqual(" (new)", alerts.QuerySelector(".bit-nav-vhd")!.TextContent);

        // An option named through an aria-label carries its badge in that name.
        Assert.AreEqual("Sent mail, 9", Item(component, "Sent").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitNavOptionShouldRenderItsTemplatesWithItselfAsTheContext()
    {
        var component = RenderNav(nav =>
        {
            nav.AddChildContent<BitNavOption>(o => o
                .Add(p => p.Text, "Normal")
                .Add(p => p.Key, "normal")
                .Add(p => p.Template, option => $"<span class=\"tpl\">{option.Text}:{option.Key}</span>")
                .Add(p => p.SuffixTemplate, option => $"<span class=\"sfx\">{option.Key}</span>"));
            nav.AddChildContent<BitNavOption>(o => o
                .Add(p => p.Text, "Replaced")
                .Add(p => p.TemplateRenderMode, BitNavItemTemplateRenderMode.Replace)
                .Add(p => p.Template, option => $"<a class=\"replaced\">{option.Text}</a>"));
        });

        // Normal mode renders inside the item, which the nav still draws around it.
        var normal = component.Find(".tpl");
        Assert.AreEqual("Normal:normal", normal.TextContent);
        Assert.IsNotNull(normal.Closest(".bit-nav-ict"));
        Assert.AreEqual("normal", component.Find(".bit-nav-sfx .sfx").TextContent);

        // Replace mode takes the place of the item itself.
        var replaced = component.Find(".replaced");
        Assert.AreEqual("Replaced", replaced.TextContent);
        Assert.IsNull(replaced.Closest(".bit-nav-ict"));
        Assert.AreEqual(1, component.FindAll(".bit-nav-ict").Count);
    }

    [TestMethod]
    public void BitNavOptionSeparatorShouldRenderASeparatorRatherThanAnItem()
    {
        var component = RenderNav(nav =>
        {
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.Text, "Home"));
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.IsSeparator, true));
            nav.AddChildContent<BitNavOption>(o => o.Add(p => p.Text, "About"));
        });

        Assert.AreEqual(1, component.FindAll("[role=separator]").Count);
        Assert.AreEqual(2, component.FindAll(".bit-nav-ict").Count);
    }

    [TestMethod]
    public void BitNavOptionShouldNestTheOptionsInsideItAsItsChildren()
    {
        var component = RenderComponent<BitNavOptionTest>();

        var fruits = component.FindComponents<BitNavOption>().Single(o => o.Instance.Key == "fruits");

        Assert.IsTrue(fruits.Instance.IsExpanded);
        Assert.AreEqual("true", Item(component, "Fruits").GetAttribute("aria-expanded"));
        CollectionAssert.AreEqual(new[] { "Apple" }, ChildTexts(component, "Fruits"));

        // A child is indented under its parent, which only its own nesting tells it.
        var fruitsPadding = Item(component, "Fruits").GetAttribute("style")!.Split(';')[0];
        var applePadding = Item(component, "Apple").GetAttribute("style")!.Split(';')[0];
        Assert.AreNotEqual(fruitsPadding, applePadding);

        // A top-level option holds none.
        Assert.AreEqual(0, Item(component, "Other").Closest("li[role=listitem]")!.Children.Count(c => c.ClassList.Contains("bit-nav-lst")));
    }

    [TestMethod]
    public void BitNavOptionShouldBecomeExpandableWhenAChildJoinsItAndTakeItsChildrenAsTheyComeAndGo()
    {
        var component = RenderComponent<BitNavOptionTest>();

        // An option whose content holds no option yet is no branch, and announces no state.
        Assert.IsNull(Item(component, "Vegetables").GetAttribute("aria-expanded"));

        component.Render(p => p.Add(c => c.ShowCarrot, true));

        Assert.AreEqual("false", Item(component, "Vegetables").GetAttribute("aria-expanded"));
        Assert.IsNotNull(Item(component, "Carrot"));

        component.Render(p => p.Add(c => c.ShowBanana, true));

        CollectionAssert.AreEqual(new[] { "Apple", "Banana" }, ChildTexts(component, "Fruits"));

        component.Render(p => p.Add(c => c.ShowBanana, false));

        CollectionAssert.AreEqual(new[] { "Apple" }, ChildTexts(component, "Fruits"));
    }

    [TestMethod]
    public void BitNavOptionShouldKeepAToggleOfTheReaderAcrossARenderThatHandsItTheSameIsExpanded()
    {
        var component = RenderComponent<BitNavOptionTest>();

        Assert.AreEqual("true", Item(component, "Fruits").GetAttribute("aria-expanded"));

        Item(component, "Fruits").Click();

        Assert.AreEqual("false", Item(component, "Fruits").GetAttribute("aria-expanded"));

        // A render of the nav hands IsExpanded="true" over again, which must not open the branch the reader closed.
        component.Render(p => p.Add(c => c.LastText, "Renamed"));

        Assert.AreEqual("Renamed", Item(component, "Renamed").QuerySelector(".bit-nav-itx")!.TextContent);
        Assert.AreEqual("false", Item(component, "Fruits").GetAttribute("aria-expanded"));

        // A value that does change still moves it.
        component.Render(p => p.Add(c => c.FruitsExpanded, false));
        component.Render(p => p.Add(c => c.FruitsExpanded, true));

        Assert.AreEqual("true", Item(component, "Fruits").GetAttribute("aria-expanded"));
    }

    [TestMethod]
    public void BitNavOptionOfTheCurrentPageShouldBeSelectedWhenItArrivesInsideAnother()
    {
        Context.Services.GetRequiredService<NavigationManager>().NavigateTo("/users");

        // Only the parent of the late option renders for it: a component of the page inside it has learned who the user is.
        var component = RenderComponent<BitNav<BitNavOption>>(parameters => parameters.AddChildContent<BitNavOption>(management =>
        {
            management.Add(p => p.Text, "Management");
            management.AddChildContent<LateOption>();
        }));
        Assert.AreEqual(0, component.FindAll(".bit-nav-sel").Count);

        component.FindComponent<LateOption>().Render(parameters => parameters.Add(p => p.Show, true));

        Assert.AreEqual("Users", component.Find(".bit-nav-sel .bit-nav-itx").TextContent);
        Assert.AreEqual("true", component.Find("[aria-expanded]").GetAttribute("aria-expanded"));
    }

    private sealed class LateOption : ComponentBase
    {
        [Parameter] public bool Show { get; set; }

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            if (Show is false) return;

            builder.OpenComponent<BitNavOption>(0);
            builder.AddAttribute(1, nameof(BitNavOption.Text), "Users");
            builder.AddAttribute(2, nameof(BitNavOption.Url), "/users");
            builder.CloseComponent();
        }
    }

    [TestMethod]
    public void BitNavOptionOutsideANavShouldRenderNothing()
    {
        var component = RenderComponent<BitNavOption>(parameters => parameters.Add(p => p.Text, "Alone"));

        Assert.AreEqual(string.Empty, component.Markup.Trim());
    }

    private static IElement Item<T>(IRenderedComponent<T> component, string text) where T : IComponent
    {
        return component.FindAll(".bit-nav-ict").Single(i => i.QuerySelector(".bit-nav-itx")?.TextContent == text);
    }

    // The texts of the options nested right under the option of the given text, in their rendered order.
    private static string[] ChildTexts<T>(IRenderedComponent<T> component, string parentText) where T : IComponent
    {
        var list = Item(component, parentText).Closest("li[role=listitem]")!.Children.Single(c => c.ClassList.Contains("bit-nav-lst"));

        return list.Children
                   .Select(li => li.QuerySelector(".bit-nav-ict .bit-nav-itx")!.TextContent)
                   .ToArray();
    }

    private IRenderedComponent<BitNav<BitNavOption>> RenderNav(Action<ComponentParameterCollectionBuilder<BitNav<BitNavOption>>> build)
    {
        return RenderComponent<BitNav<BitNavOption>>(parameters =>
        {
            parameters.Add(p => p.Mode, BitNavMode.Manual);
            build(parameters);
        });
    }

    [TestMethod]
    public async Task ASelectionThePageAppliesLaterIsHighlightedThen()
    {
        var component = RenderComponent<BitNavHeldSelectionTest>();

        component.FindAll(".bit-nav-ict")[1].Click();
        await component.InvokeAsync(component.Instance.Apply);

        var selected = component.FindAll(".bit-nav-sel");
        Assert.AreEqual(1, selected.Count);
        StringAssert.Contains(selected[0].TextContent, "About");
    }

    [TestMethod]
    public void AnItemTemplateTakenAwayIsNoLongerDrawnByTheOptions()
    {
        var component = RenderComponent<BitNavHeldSelectionTest>(p => p.Add(x => x.Fancy, true));
        Assert.AreEqual(2, component.FindAll(".fancy").Count);

        component.Render(p => p.Add(x => x.Fancy, false));

        Assert.AreEqual(0, component.FindAll(".fancy").Count);
        StringAssert.Contains(component.Markup, "Home");
    }
}
