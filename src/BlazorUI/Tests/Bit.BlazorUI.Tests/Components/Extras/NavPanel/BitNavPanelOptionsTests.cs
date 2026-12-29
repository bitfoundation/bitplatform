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

        // Nor does the nav believe it has moved there: the next key goes on from the option.
        FindRow(component, "Roles").KeyDown(Key.Down);
        AssertFocused(component, "Settings");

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

        // The group it is in keeps its header, as a label, and the others go.
        var header = component.FindAll(".bit-nav-gcb").Single(IsShown);
        Assert.AreEqual("DIV", header.TagName);
        Assert.AreEqual("Management", header.QuerySelector(".bit-nav-ghd")!.TextContent);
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



    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BitNavPanelGroupedSearchShouldListWhatItFoundUnderItsOwnGroup(bool withOptions)
    {
        // The header of a group found by its own text comes before a group that was not, but holds a found item.
        (string Group, string[] Children)[] groups = [("Sales", ["Orders"]), ("Management", ["Safety", "Samples"]), ("Support", ["Tickets"])];

        IRenderedComponent<IComponent> component = withOptions
            ? RenderComponent<BitNavPanel<BitNavOption>>(parameters =>
            {
                parameters.Add(p => p.RenderType, BitNavRenderType.Grouped);
                parameters.Add(p => p.SearchDebounceTime, 0);
                parameters.Add(p => p.Options, builder =>
                {
                    foreach (var (group, children) in groups)
                    {
                        builder.OpenComponent<BitNavOption>(0);
                        builder.AddAttribute(1, nameof(BitNavOption.Text), group);
                        builder.AddAttribute(2, nameof(BitNavOption.ChildContent), (RenderFragment)(inner =>
                        {
                            foreach (var child in children)
                            {
                                inner.OpenComponent<BitNavOption>(0);
                                inner.AddAttribute(1, nameof(BitNavOption.Text), child);
                                inner.AddAttribute(2, nameof(BitNavOption.Url), $"/{child}");
                                inner.CloseComponent();
                            }
                        }));
                        builder.CloseComponent();
                    }
                });
            })
            : RenderComponent<BitNavPanel<BitNavItem>>(parameters =>
            {
                parameters.Add(p => p.RenderType, BitNavRenderType.Grouped);
                parameters.Add(p => p.SearchDebounceTime, 0);
                parameters.Add(p => p.Items, groups.Select(g => new BitNavItem
                {
                    Text = g.Group,
                    ChildItems = [.. g.Children.Select(c => new BitNavItem { Text = c, Url = $"/{c}" })]
                }).ToList());
            });

        Search(component, "sa");

        CollectionAssert.AreEqual(new[] { "Sales", "Management", "Safety", "Samples" }, GetTexts(component.FindAll(".bit-nav-ghd, .bit-nav-itx")));
        Assert.IsTrue(IsShown(component.Find("a[href='/Safety']")));

        // A group whose children alone were found has nothing to toggle, one that was found itself still has.
        CollectionAssert.AreEqual(new[] { "BUTTON", "DIV" }, component.FindAll(".bit-nav-gcb").Where(IsShown).Select(e => e.TagName).ToArray());

        Search(component, "sam");
        CollectionAssert.AreEqual(new[] { "Management", "Samples" }, GetTexts(component.FindAll(".bit-nav-ghd, .bit-nav-itx")));

        Search(component, null);
        CollectionAssert.AreEqual(new[] { "Sales", "Management", "Support" }, GetTexts(component.FindAll(".bit-nav-ghd, .bit-nav-itx")));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task BitNavPanelExpandAllShouldBringTheOptionsThatArriveWithIt(bool autoReorderOptions)
    {
        // The state of the page has moved on, and the render ExpandAll asks for is what brings its options.
        var isAdmin = false;
        RenderFragment options = builder =>
        {
            AddOption(builder, "Data", inner =>
            {
                if (isAdmin) AddOption(inner, "Dates", null);
            });
            if (isAdmin) AddOption(builder, "Dashboard", null);
        };

        var component = RenderComponent<BitNavPanel<BitNavOption>>(parameters =>
        {
            parameters.Add(p => p.Options, options);
            parameters.Add(p => p.SearchText, "da");
            parameters.Add(p => p.AutoReorderOptions, autoReorderOptions);
        });

        isAdmin = true;
        await component.InvokeAsync(component.Instance.ExpandAll);

        component.WaitForAssertion(() => CollectionAssert.Contains(GetShownTexts(component), "Dashboard"));

        static void AddOption(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder, string text, RenderFragment? children)
        {
            builder.OpenComponent<BitNavOption>(0);
            builder.AddAttribute(1, nameof(BitNavOption.Text), text);
            builder.AddAttribute(2, nameof(BitNavOption.ChildContent), children);
            builder.CloseComponent();
        }
    }

    [TestMethod]
    public async Task BitNavPanelMethodsShouldReachTheOptionsOfADrawerNeverOpened()
    {
        Context.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

        var component = RenderComponent<BitNavPanelOptionsTest>(parameters =>
        {
            parameters.Add(p => p.DrawerBreakpoint, BitNavPanelBreakpoint.Always);
            parameters.Add(p => p.IsOpen, false);
        });

        var management = component.Instance.Management;
        Assert.IsNotNull(management);

        await component.InvokeAsync(() => component.Instance.Panel.ExpandItem(management));

        Assert.IsTrue(component.Instance.Panel.IsItemExpanded(management));
    }

    [TestMethod]
    public async Task BitNavPanelMethodsShouldIgnoreANullItem()
    {
        var component = RenderComponent<BitNavPanelOptionsTest>();
        var panel = component.Instance.Panel;

        await component.InvokeAsync(async () =>
        {
            await panel.ExpandItem(null!);
            await panel.CollapseItem(null!);
            await panel.ToggleItem(null!);
            await panel.FocusItem(null!);
        });

        Assert.IsFalse(panel.IsItemExpanded(null!));
        AssertShown(component, "Home", "Management", "Settings");
    }

    [TestMethod]
    public void BitNavPanelEndOfTheSearchShouldKeepTheFocusedOptionOnScreen()
    {
        var component = RenderComponent<BitNavPanelOptionsTest>();

        Search(component, "roles");
        PressKeyOn(component, "Roles", Key.Escape);

        // Both options it is nested in are opened: hiding the one with the focus would drop it out of the panel.
        AssertShown(component, "Home", "Management", "Users", "Access", "Roles", "Settings");

        // One the search did not bring on screen opens nothing.
        component.Find(".management > button").Click();
        Search(component, "settings");
        Search(component, null);
        AssertShown(component, "Home", "Management", "Settings");
    }

    [TestMethod]
    public void BitNavPanelFocusItemShouldReachAnOptionTheSearchHadHidden()
    {
        var component = RenderComponent<BitNavPanelOptionsTest>();
        Remember(component);
        Search(component, "settings");

        // Read as the browser is asked to move the focus: an option still hidden takes none.
        bool? isShown = null;
        Context.JSInterop.SetupVoid("Blazor._internal.domWrapper.focus", _ =>
        {
            isShown = IsShown(component.Find("a[href='/home']"));
            return true;
        }).SetVoidResult();

        // Both are called by one handler of the page, whose render waits for it.
        component.Find(".clear-and-focus").Click();

        component.WaitForAssertion(() => Assert.IsTrue(isShown));
        AssertFocused(component, "Home");
    }

    [TestMethod]
    public void BitNavPanelSearchShouldFollowOptionsRenamedByAComponentInsideThePanel()
    {
        var component = RenderComponent<BitNavPanel<BitNavOption>>(parameters =>
        {
            parameters.Add(p => p.SearchText, "alpha");
            parameters.AddChildContent<RenamingMenu>();
        });
        CollectionAssert.AreEqual(new[] { "Alpha" }, GetShownTexts(component));

        // Only the menu renders, and hands the options it has the texts of others.
        component.FindComponent<RenamingMenu>().Render(parameters => parameters.Add(p => p.Texts, ["Gamma", "Beta", "Alpha"]));

        CollectionAssert.AreEqual(new[] { "Alpha" }, GetShownTexts(component));
    }

    [TestMethod]
    public async Task BitNavPanelSearchShouldFollowAnOptionRenamedBeforeInteractivity()
    {
        var html = await Prerenderer.RenderAsync<LateCaptionMenu>(new Dictionary<string, object?>());

        var document = new HtmlParser().ParseDocument(html);

        CollectionAssert.AreEqual(new[] { "People" }, GetTexts(document.QuerySelectorAll(".bit-nav-itx")));
        Assert.IsFalse(html.Contains("No results found"));
    }

    [TestMethod]
    public void BitNavPanelSearchShouldSettleOverOptionsThatNeverSayTheSame()
    {
        var component = RenderComponent<BitNavPanelOptionsTest>(parameters =>
        {
            parameters.Add(p => p.UnstableData, true);
            parameters.Add(p => p.SearchText, "1");
        });

        var before = component.RenderCount;
        component.Render(parameters => parameters.Add(p => p.UsersText, "People"));

        Assert.IsTrue(component.RenderCount - before < 10, $"{component.RenderCount - before} renders");
    }

    [TestMethod]
    public void BitNavPanelSearchShouldHideAnOptionWhateverDisplayItIsGiven()
    {
        var component = RenderComponent<BitNavPanelOptionsTest>();

        Search(component, "settings");

        StringAssert.EndsWith(component.Find(".bit-nav-lst > li").GetAttribute("style"), "display:none!important");
    }

    [TestMethod]
    public void BitNavPanelSearchShouldKeepNoGapFromTheRowOfAnOptionWithoutOne()
    {
        var component = RenderComponent<BitNavPanelOptionsTest>();

        Search(component, "users");
        Assert.AreEqual("margin-top:0", component.Find("a[href='/users']").Closest("ul")!.GetAttribute("style"));

        Search(component, null);
        component.Find(".management > button").Click();
        Assert.IsFalse(component.Find("a[href='/users']").Closest("ul")!.HasAttribute("style"));
    }

    [TestMethod]
    public void BitNavPanelNoSwipeShouldKeepTheStateOfTheOptions()
    {
        var component = RenderComponent<BitNavPanelOptionsTest>(parameters => parameters.Add(p => p.NavMode, BitNavMode.Manual));
        component.Find(".management > button").Click();
        component.Find("a[href='/users']").Click();

        component.Render(parameters => parameters.Add(p => p.NoSwipe, true));

        AssertShown(component, "Home", "Management", "Users", "Access", "Settings");
        Assert.AreEqual("Users", component.Find(".bit-nav-sel .bit-nav-itx").TextContent);
    }

    [TestMethod]
    public void BitNavPanelAsteriskShouldExpandEveryOptionTheSearchListed()
    {
        // Both are listed at the root, out of a group each.
        var component = RenderComponent<BitNavPanel<BitNavOption>>(parameters =>
        {
            parameters.Add(p => p.SearchText, "team");
            parameters.AddChildContent(builder =>
            {
                foreach (var (group, team) in new[] { ("Sales", "Team one"), ("Support", "Team two") })
                {
                    AddOption(builder, group, inner => AddOption(inner, team, leaf => AddOption(leaf, $"Member of {group}", null)));
                }
            });
        });

        CollectionAssert.AreEqual(new[] { "Team one", "Team two" }, GetShownTexts(component));

        var row = component.FindAll(".bit-nav-ict").First(IsShown);
        row.FocusIn();
        row.KeyDown(Key.Get('*'));

        CollectionAssert.AreEqual(new[] { "Team one", "Member of Sales", "Team two", "Member of Support" }, GetShownTexts(component));

        static void AddOption(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder, string text, RenderFragment? children)
        {
            builder.OpenComponent<BitNavOption>(0);
            builder.AddAttribute(1, nameof(BitNavOption.Text), text);
            builder.AddAttribute(2, nameof(BitNavOption.ChildContent), children);
            builder.CloseComponent();
        }
    }

    [TestMethod]
    public void BitNavPanelAutoReorderOptionsShouldReadTheOrderOnlyWhenThePageRenders()
    {
        const string identifier = "BitBlazorUI.Utils.getChildrenAttributes";
        var component = RenderComponent<BitNavPanelOptionsTest>(parameters => parameters.Add(p => p.AutoReorderOptions, true));

        var before = Context.JSInterop.Invocations[identifier].Count;
        Assert.IsTrue(before > 0);

        // A key pressed in the panel renders it, and moves no option.
        for (var i = 0; i < 5; i++)
        {
            component.Find(".bit-npn").KeyDown(Key.Down);
        }
        Assert.AreEqual(before, Context.JSInterop.Invocations[identifier].Count);

        component.Render(parameters => parameters.Add(p => p.UsersText, "People"));
        Assert.AreEqual(before + 1, Context.JSInterop.Invocations[identifier].Count);
    }

    [TestMethod]
    public void BitNavPanelShouldTakeOptionsInPlaceOfItsItems()
    {
        var component = RenderComponent<BitNavPanel<BitNavOption>>(parameters =>
        {
            parameters.Add(p => p.SearchDebounceTime, 0);
            parameters.Add(p => p.Items, [new BitNavOption { Text = "Old" }]);
        });
        CollectionAssert.AreEqual(new[] { "Old" }, GetShownTexts(component));

        component.Render(parameters => parameters.AddChildContent<RenamingMenu>());
        CollectionAssert.AreEqual(new[] { "Alpha", "Beta", "Gamma" }, GetShownTexts(component));

        Search(component, "beta");
        CollectionAssert.AreEqual(new[] { "Beta" }, GetShownTexts(component));
    }



    // A menu of the page's own inside the panel, whose options are given other texts as its list changes.
    private sealed class RenamingMenu : ComponentBase
    {
        [Parameter] public string[] Texts { get; set; } = ["Alpha", "Beta", "Gamma"];

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            foreach (var text in Texts)
            {
                builder.OpenComponent<BitNavOption>(0);
                builder.AddAttribute(1, nameof(BitNavOption.Text), text);
                builder.CloseComponent();
            }
        }
    }

    // A page that learns the text of an option after its first render.
    private sealed class LateCaptionMenu : ComponentBase
    {
        private string _usersText = "Users";

        protected override async Task OnInitializedAsync()
        {
            await Task.Yield();

            _usersText = "People";
        }

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.OpenComponent<BitNavPanelOptionsTest>(0);
            builder.AddAttribute(1, nameof(BitNavPanelOptionsTest.SearchText), "people");
            builder.AddAttribute(2, nameof(BitNavPanelOptionsTest.UsersText), _usersText);
            builder.CloseComponent();
        }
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
        FindRow(component, text).FocusIn();
        FindRow(component, text).KeyDown(key);
    }

    private static IElement FindRow(IRenderedComponent<BitNavPanelOptionsTest> component, string text)
        => component.FindAll(".bit-nav-ict").Single(e => e.QuerySelector(".bit-nav-itx")?.TextContent == text);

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
