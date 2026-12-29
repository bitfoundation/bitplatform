using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.NavPanel;

/// <summary>
/// The nav panel given its items as <see cref="BitNavOption"/> children, which its search box filters like the Items.
/// </summary>
[TestClass]
public class BitNavPanelOptionsTests : BunitTestContext
{
    [TestMethod]
    public void BitNavPanelShouldRenderTheOptionsInPlace()
    {
        var component = RenderComponent<BitNavPanelOptionsTest>();

        CollectionAssert.AreEqual(new[] { "Home", "Management", "Settings" }, GetShownTexts(component));

        // The template of an option is written in place, and replaces its link.
        Assert.AreEqual("Upgrade now", component.Find(".upgrade-banner").TextContent);
        Assert.AreEqual(0, component.FindAll("a[href='/pricing']").Count);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BitNavPanelShouldTakeTheOptionsThroughEitherParameter(bool alias)
    {
        RenderFragment options = builder =>
        {
            builder.OpenComponent<BitNavOption>(0);
            builder.AddAttribute(1, nameof(BitNavOption.Text), "Only");
            builder.CloseComponent();
        };

        var component = RenderComponent<BitNavPanel<BitNavOption>>(parameters =>
        {
            if (alias)
            {
                parameters.Add(p => p.Options, options);
            }
            else
            {
                parameters.Add(p => p.ChildContent, options);
            }
        });

        Assert.AreEqual("Only", component.Find(".bit-nav-itx").TextContent);
    }

    [TestMethod]
    public void BitNavPanelSearchShouldFilterTheOptions()
    {
        var component = RenderComponent<BitNavPanelOptionsTest>();

        Search(component, "settings");
        AssertShown(component, "Settings");
        AssertAnnounced(component, "1 item found.");

        // The description and the data of an option are searched like those of an item.
        Search(component, "home page");
        AssertShown(component, "Home");

        Search(component, "landing");
        AssertShown(component, "Home");

        Search(component, null);
        AssertShown(component, "Home", "Management", "Settings");
    }

    [TestMethod]
    public void BitNavPanelSearchShouldHideTheTemplateOfAnOptionItDidNotFind()
    {
        var component = RenderComponent<BitNavPanelOptionsTest>();

        Assert.IsTrue(IsShown(component.Find(".upgrade-banner")));

        Search(component, "settings");
        Assert.IsFalse(IsShown(component.Find(".upgrade-banner")));

        Search(component, "upgrade");
        Assert.IsTrue(IsShown(component.Find(".upgrade-banner")));
        AssertShown(component);
    }

    [TestMethod]
    public void BitNavPanelSearchShouldListANestedOptionInPlaceOfItsParents()
    {
        var component = RenderComponent<BitNavPanelOptionsTest>();

        Search(component, "roles");
        AssertShown(component, "Roles");

        // It takes the place of the options it is nested in, at the root and whatever their expansion state is.
        var link = component.Find("a[href='/roles']");
        StringAssert.Contains(link.GetAttribute("style"), "padding-inline-start:27px");

        // Those are neither drawn nor announced, so what was found reads as an item of the list of the nav.
        for (var element = link.Closest("li")!.ParentElement!; element.ParentElement!.NodeName is not "NAV"; element = element.ParentElement!)
        {
            Assert.AreEqual("presentation", element.GetAttribute("role"), element.OuterHtml);
        }

        Assert.AreEqual(0, component.FindAll(".management").Count);

        Search(component, null);
        AssertShown(component, "Home", "Management", "Settings");
        Assert.AreEqual("listitem", component.Find(".management").GetAttribute("role"));
    }

    [TestMethod]
    public void BitNavPanelSearchShouldKeepTheBranchOfAFoundOption()
    {
        var component = RenderComponent<BitNavPanelOptionsTest>();

        Search(component, "management");
        AssertShown(component, "Management");

        component.Find(".management > button").Click();
        AssertShown(component, "Management", "Users", "Access");

        // What was opened in the search is still open once it is over.
        Search(component, null);
        AssertShown(component, "Home", "Management", "Users", "Access", "Settings");
    }

    [TestMethod]
    public void BitNavPanelSearchFindingNoOptionShouldShowTheEmptyMessageAndRecover()
    {
        var component = RenderComponent<BitNavPanelOptionsTest>();
        Assert.IsFalse(component.Markup.Contains("No results found"));

        Search(component, "zzz");
        AssertShown(component);
        AssertAnnounced(component, "No item found.");
        StringAssert.Contains(component.Markup, "No results found");

        Search(component, "users");
        AssertShown(component, "Users");
        Assert.IsFalse(component.Markup.Contains("No results found"));
    }

    [TestMethod]
    public void BitNavPanelSearchShouldFindTheSameOptionsAndItems()
    {
        // The two ways of writing one menu, searched for the same terms.
        List<BitNavItem> items =
        [
            new() { Text = "Home", Url = "/home", Description = "Home page", Data = "landing" },
            new()
            {
                Text = "Management",
                ChildItems =
                [
                    new() { Text = "Users", Url = "/users" },
                    new() { Text = "Access", ChildItems = [new() { Text = "Roles", Url = "/roles" }] },
                ]
            },
            new() { Text = "Settings", Url = "/settings" },
        ];

        var withOptions = RenderComponent<BitNavPanelOptionsTest>();
        var withItems = RenderComponent<BitNavPanel<BitNavItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.SearchDebounceTime, 0);
        });

        foreach (var term in new[] { "s", "users", "access", "e", "ro es", "home page", "zzz", null })
        {
            Search(withOptions, term);
            Search(withItems, term);

            CollectionAssert.AreEqual(GetShownTexts(withItems), GetShownTexts(withOptions), term);
        }
    }

    [TestMethod]
    public void BitNavPanelSearchFilterShouldReadTheOptions()
    {
        var component = RenderComponent<BitNavPanelOptionsTest>(parameters =>
        {
            parameters.Add(p => p.SearchFilter, (option, term) => option.Url == $"/{term}");
        });

        Search(component, "roles");
        AssertShown(component, "Roles");
    }

    [TestMethod]
    public void BitNavPanelSearchShouldFollowTheOptionsThatComeAndGo()
    {
        var component = RenderComponent<BitNavPanelOptionsTest>(parameters =>
        {
            parameters.Add(p => p.SearchText, "s");
            parameters.Add(p => p.ShowManagement, false);
        });
        AssertShown(component, "Settings");

        // A branch that arrives (an AuthorizeView that has learned who the user is) is searched as it does.
        component.Render(parameters => parameters.Add(p => p.ShowManagement, true));
        AssertShown(component, "Users", "Access", "Settings");
        AssertAnnounced(component, "3 items found.");

        component.Render(parameters => parameters.Add(p => p.SearchText, "policies"));
        AssertShown(component);
        AssertAnnounced(component, "No item found.");

        component.Render(parameters => parameters.Add(p => p.ShowPolicies, true));
        AssertShown(component, "Policies");

        component.Render(parameters => parameters.Add(p => p.ShowPolicies, false));
        AssertShown(component);

        component.Render(parameters => parameters.Add(p => p.SearchText, "settings").Add(p => p.ShowManagement, false));
        AssertShown(component, "Settings");
    }

    [TestMethod]
    public void BitNavPanelSearchShouldFollowAnOptionThatIsRenamed()
    {
        var component = RenderComponent<BitNavPanelOptionsTest>(parameters => parameters.Add(p => p.SearchText, "people"));
        AssertShown(component);

        component.Render(parameters => parameters.Add(p => p.UsersText, "People"));
        AssertShown(component, "People");
        AssertAnnounced(component, "1 item found.");

        component.Render(parameters => parameters.Add(p => p.UsersText, "Users"));
        AssertShown(component);
    }

    [TestMethod]
    public void BitNavPanelKeyboardShouldOnlyWalkTheOptionsTheSearchFound()
    {
        // Every option with a link is found, at whatever depth, and none of the ones they are nested in.
        var component = RenderComponent<BitNavPanelOptionsTest>(parameters => parameters.Add(p => p.SearchFilter, (option, _) => option.Url is not null));
        Remember(component);

        Search(component, "links");
        AssertShown(component, "Home", "Users", "Roles", "Settings");

        PressKeyOn(component, "Home", Key.Down);
        AssertFocused(component, "Users");

        PressKeyOn(component, "Users", Key.Down);
        AssertFocused(component, "Roles");

        // Stepping out of an option finds no row of the parent the search passed through to land on.
        PressKeyOn(component, "Roles", Key.Left);
        AssertFocused(component, "Roles");

        // The template that replaces the last option is no stop, in a search or out of one.
        PressKeyOn(component, "Roles", Key.End);
        AssertFocused(component, "Settings");
    }

    [TestMethod]
    public void BitNavPanelGroupedSearchShouldKeepAFoundOptionALink()
    {
        var component = RenderComponent<BitNavPanelOptionsTest>(parameters => parameters.Add(p => p.RenderType, BitNavRenderType.Grouped));

        Search(component, "users");

        AssertShown(component, "Users");
        Assert.IsTrue(IsShown(component.Find("a[href='/users']")));
        Assert.IsFalse(component.FindAll(".bit-nav-gcb").Any(IsShown));
    }

    [TestMethod]
    public void BitNavPanelClickOnAFoundOptionShouldReportItAndClearTheSearch()
    {
        var component = RenderComponent<BitNavPanelOptionsTest>(parameters => parameters.Add(p => p.NavMode, BitNavMode.Manual));

        Search(component, "users");
        component.Find("a[href='/users']").Click();

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual("Users", component.Instance.ClickedText);
            Assert.AreEqual("Users", component.Instance.Panel.SelectedItem?.Text);

            CollectionAssert.IsSubsetOf(new[] { "Home", "Management", "Settings" }, GetShownTexts(component));
        });
    }

    [TestMethod]
    public void BitNavPanelAutoReorderOptionsShouldReachTheNav()
    {
        var component = RenderComponent<BitNavPanelOptionsTest>(parameters => parameters.Add(p => p.AutoReorderOptions, true));

        Assert.AreEqual(7, component.FindAll("[data-bit-nav-opt]").Count);

        var withoutReorder = RenderComponent<BitNavPanelOptionsTest>();

        Assert.AreEqual(0, withoutReorder.FindAll("[data-bit-nav-opt]").Count);
    }

    [TestMethod]
    [DataRow(null, new[] { "Home", "Management", "Settings" })]
    [DataRow("roles", new[] { "Roles" })]
    [DataRow("s", new[] { "Users", "Access", "Settings" })]
    [DataRow("zzz", new string[0])]
    public async Task BitNavPanelShouldFilterTheOptionsBeforeInteractivity(string? searchText, string[] expected)
    {
        var html = await Prerenderer.RenderAsync<BitNavPanelOptionsTest>(new Dictionary<string, object?>
        {
            [nameof(BitNavPanelOptionsTest.SearchText)] = searchText,
        });

        var document = new HtmlParser().ParseDocument(html);

        CollectionAssert.AreEqual(expected, GetTexts(document.QuerySelectorAll(".bit-nav-itx")));
        Assert.AreEqual(expected.Length == 0, html.Contains("No results found"));
    }



    private static void Search<T>(IRenderedComponent<T> component, string? text) where T : IComponent
        => component.Find(".bit-srb-inp").Change(text ?? string.Empty);

    // The options stay rendered while they are filtered out (or nested in a collapsed one), hidden by an ancestor.
    private static bool IsShown(IElement element)
    {
        for (IElement? current = element; current is not null; current = current.ParentElement)
        {
            if (current.GetAttribute("style")?.Contains("display:none") is true) return false;
        }

        return true;
    }

    private static string[] GetTexts(IEnumerable<IElement> elements) => [.. elements.Where(IsShown).Select(e => e.TextContent)];

    private static string[] GetShownTexts<T>(IRenderedComponent<T> component) where T : IComponent => GetTexts(component.FindAll(".bit-nav-itx"));

    private static void AssertShown(IRenderedComponent<BitNavPanelOptionsTest> component, params string[] texts)
        => component.WaitForAssertion(() => CollectionAssert.AreEqual(texts, GetShownTexts(component), string.Join(",", GetShownTexts(component))));

    private static void AssertAnnounced(IRenderedComponent<BitNavPanelOptionsTest> component, string text)
        => component.WaitForAssertion(() => Assert.AreEqual(text, component.Find(".bit-npn-lvr").TextContent));

    private static void PressKeyOn(IRenderedComponent<BitNavPanelOptionsTest> component, string text, Key key)
    {
        var item = component.FindAll(".bit-nav-ict").Single(e => e.QuerySelector(".bit-nav-itx")?.TextContent == text);

        item.FocusIn();
        item.KeyDown(key);
    }

    private void AssertFocused(IRenderedComponent<BitNavPanelOptionsTest> component, string text)
    {
        Remember(component);

        var focused = (ElementReference)Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Last().Arguments[0]!;

        Assert.AreEqual(text, _elementTexts.GetValueOrDefault(focused.Id));
    }

    // The element reference each option rendered, by its text. bUnit writes the id of a captured reference into the
    // markup of the render that captured it only, so the ids are collected render by render.
    private readonly Dictionary<string, string> _elementTexts = [];

    private void Remember(IRenderedComponent<BitNavPanelOptionsTest> component)
    {
        foreach (var element in component.FindAll(".bit-nav-ict"))
        {
            var id = element.GetAttribute("blazor:elementReference");
            var text = element.QuerySelector(".bit-nav-itx")?.TextContent;
            if (string.IsNullOrEmpty(id) || text is null) continue;

            _elementTexts[id] = text;
        }
    }
}
