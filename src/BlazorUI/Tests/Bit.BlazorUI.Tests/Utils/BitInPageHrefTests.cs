using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils;

/// <summary>
/// The in-page hrefs (#section) of every component that renders an anchor from an address of the app: they name the page
/// they are on, and follow it, since the browser resolves a fragment alone against the base element.
/// </summary>
[TestClass]
public class BitInPageHrefTests : BunitTestContext
{
    private static readonly Dictionary<string, RenderFragment> _components = new()
    {
        [nameof(BitLink)] = Of<BitLink>((nameof(BitLink.Href), "#section")),
        [nameof(BitButton)] = Of<BitButton>((nameof(BitButton.Href), "#section")),
        [nameof(BitActionButton)] = Of<BitActionButton>((nameof(BitActionButton.Href), "#section")),
        [nameof(BitTag)] = Of<BitTag>((nameof(BitTag.Href), "#section"), (nameof(BitTag.Text), "Tag")),
        [nameof(BitBadge)] = Of<BitBadge>((nameof(BitBadge.Href), "#section"), (nameof(BitBadge.Content), "5")),
        [nameof(BitCard)] = Of<BitCard>((nameof(BitCard.Href), "#section")),
        [nameof(BitPersona)] = Of<BitPersona>((nameof(BitPersona.Href), "#section"), (nameof(BitPersona.PrimaryText), "Jane Doe")),
        [nameof(BitButtonGroup<>)] = Of<BitButtonGroup<BitButtonGroupItem>>(
            (nameof(BitButtonGroup<>.Items), new List<BitButtonGroupItem> { new() { Text = "Section", Href = "#section" } })),
        [nameof(BitButtonGroupOption)] = Of<BitButtonGroup<BitButtonGroupOption>>(
            (nameof(BitButtonGroup<>.ChildContent), Of<BitButtonGroupOption>((nameof(BitButtonGroupOption.Text), "Section"), (nameof(BitButtonGroupOption.Href), "#section")))),
        [nameof(BitMenuButton<>)] = Of<BitMenuButton<BitMenuButtonItem>>(
            (nameof(BitMenuButton<>.IsOpen), true),
            (nameof(BitMenuButton<>.Items), new List<BitMenuButtonItem> { new() { Text = "Section", Href = "#section" } })),
        [nameof(BitBreadcrumb<>)] = Of<BitBreadcrumb<BitBreadcrumbItem>>(
            (nameof(BitBreadcrumb<>.Items), new List<BitBreadcrumbItem> { new() { Text = "Section", Href = "#section" } })),
        [nameof(BitNav<>)] = Of<BitNav<BitNavItem>>(
            (nameof(BitNav<>.Items), new List<BitNavItem> { new() { Text = "Section", Url = "#section" } })),
        [nameof(BitNavOption)] = Of<BitNav<BitNavOption>>(
            (nameof(BitNav<>.ChildContent), Of<BitNavOption>((nameof(BitNavOption.Text), "Section"), (nameof(BitNavOption.Url), "#section")))),
        [nameof(BitNavBar<>)] = Of<BitNavBar<BitNavBarItem>>(
            (nameof(BitNavBar<>.Items), new List<BitNavBarItem> { new() { Text = "Section", Url = "#section" } })),
        [nameof(BitNavBarOption)] = Of<BitNavBar<BitNavBarOption>>(
            (nameof(BitNavBar<>.ChildContent), Of<BitNavBarOption>((nameof(BitNavBarOption.Text), "Section"), (nameof(BitNavBarOption.Url), "#section")))),
        [nameof(BitPagination)] = Of<BitPagination>(
            (nameof(BitPagination.Count), 3), (nameof(BitPagination.DefaultSelectedPage), 2), (nameof(BitPagination.GetPageHref), (Func<int, string?>)(_ => "#section")))
    };

    public static IEnumerable<object[]> Components => _components.Keys.Select(name => new object[] { name });

    private static RenderFragment Of<TComponent>(params (string Name, object Value)[] parameters) where TComponent : IComponent => builder =>
    {
        builder.OpenComponent<TComponent>(0);
        foreach (var (name, value) in parameters)
        {
            builder.AddComponentParameter(1, name, value);
        }
        builder.CloseComponent();
    };

    [TestMethod, DynamicData(nameof(Components))]
    public void AnInPageHrefShouldNameThePageItIsOnAndFollowIt(string name)
    {
        var navigation = AddNavigation("https://host/", "https://host/product/5?q=1#top");

        var component = Context.Render(_components[name]);

        Assert.AreEqual("./product/5?q=1#section", component.Find("a").GetAttribute("href"));

        // Nothing around the component renders it again: it follows the navigation itself.
        navigation.GoTo("https://host/cart");

        component.WaitForAssertion(() => Assert.AreEqual("./cart#section", component.Find("a").GetAttribute("href")));

        navigation.GoTo("https://host/");

        component.WaitForAssertion(() => Assert.AreEqual("#section", component.Find("a").GetAttribute("href")));
    }

    [TestMethod, DynamicData(nameof(Components))]
    public async Task ADisposedComponentShouldLeaveTheNavigation(string name)
    {
        var navigation = AddNavigation("https://host/", "https://host/product/5");

        Context.Render(_components[name]);

        Assert.AreNotEqual(0, navigation.Listeners);

        await Context.DisposeComponentsAsync();

        Assert.AreEqual(0, navigation.Listeners);
    }

    [TestMethod,
        DataRow("https://host/app/", "https://host/app", "#section", "https://host/app/#section"),
        DataRow("https://host/app/", "https://host/app#top", "#section", "https://host/app/#section"),
        DataRow("https://host/app/", "https://host/app?q=1", "./?q=1#section", "https://host/app/?q=1#section"),
        DataRow("https://host/app/", "https://host/app/", "#section", "https://host/app/#section"),
        DataRow("https://host/app/", "https://host/app/?q=1", "./?q=1#section", "https://host/app/?q=1#section"),
        DataRow("https://host/app/", "https://host/app/a/b", "./a/b#section", "https://host/app/a/b#section"),
        DataRow("https://host/", "https://host/a/", "./a/#section", "https://host/a/#section"),
        DataRow("https://host/", "https://host//other/a", ".//other/a#section", "https://host//other/a#section")
    ]
    public void AnInPageHrefShouldLeadToThePage(string baseUri, string uri, string expected, string address)
    {
        AddNavigation(baseUri, uri);

        var href = Context.Render(_components[nameof(BitLink)]).Find("a").GetAttribute("href")!;

        Assert.AreEqual(expected, href);
        Assert.AreEqual(address, new Uri(new Uri(baseUri), href).AbsoluteUri);
    }

    [TestMethod]
    public void ANavigationInsideThePageShouldRenderNothingAgain()
    {
        var navigation = AddNavigation("https://host/", "https://host/a");

        var component = RenderComponent<BitLink>(parameters => parameters.Add(p => p.Href, "#section"));

        navigation.GoTo("https://host/a#section");
        Assert.AreEqual(1, component.RenderCount);

        navigation.GoTo("https://host/b#section");
        component.WaitForAssertion(() => Assert.AreEqual(2, component.RenderCount));
        Assert.AreEqual(1, navigation.Listeners);
    }

    [TestMethod,
        DataRow(nameof(BitButton)),
        DataRow(nameof(BitActionButton)),
        DataRow(nameof(BitTag)),
        DataRow(nameof(BitBadge)),
        DataRow(nameof(BitCard)),
        DataRow(nameof(BitPersona)),
        DataRow(nameof(BitPagination)),
        DataRow(nameof(BitButtonGroup<>))
    ]
    public async Task AHostWithoutANavigationManagerShouldRenderTheFragmentAlone(string name)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IJSRuntime>(Context.JSInterop.JSRuntime);
        services.AddBitBlazorUIServices();

        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, NullLoggerFactory.Instance);

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<Host>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(Host.ChildContent)] = _components[name]
            }))).ToHtmlString());

        StringAssert.Contains(html, "href=\"#section\"");
    }

    [TestMethod]
    public async Task AnInPageItemShouldBeTheCurrentOneOfItsOwnPage()
    {
        var navigation = AddNavigation("https://host/", "https://host/docs?v=2");

        var component = RenderComponent<BitNav<BitNavItem>>(parameters =>
        {
            parameters.Add(p => p.Items, [new() { Text = "First", Url = "#first" }, new() { Text = "Second", Url = "#second" }]);
        });

        Assert.IsEmpty(component.FindAll("[aria-current]"));

        // A navigation Blazor raises, such as going back; a click on such an item raises none (see the next tests).
        await component.InvokeAsync(() => navigation.GoTo("https://host/docs?v=2#second"));

        component.WaitForAssertion(() => Assert.AreEqual("./docs?v=2#second", component.Find("[aria-current]").GetAttribute("href")));
    }

    private static readonly Dictionary<string, RenderFragment> _sections = new()
    {
        [nameof(BitNav<>)] = Of<BitNav<BitNavItem>>((nameof(BitNav<>.Items), new List<BitNavItem>
        {
            new() { Text = "Overview", Url = "/docs" }, new() { Text = "First", Url = "#first" }, new() { Text = "Second", Url = "#second" }
        })),
        [nameof(BitNavBar<>)] = Of<BitNavBar<BitNavBarItem>>((nameof(BitNavBar<>.Items), new List<BitNavBarItem>
        {
            new() { Text = "Overview", Url = "/docs" }, new() { Text = "First", Url = "#first" }, new() { Text = "Second", Url = "#second" }
        })),
        [nameof(BitMenuButton<>)] = Of<BitMenuButton<BitMenuButtonItem>>(
            (nameof(BitMenuButton<>.IsOpen), true),
            (nameof(BitMenuButton<>.Items), new List<BitMenuButtonItem>
            {
                new() { Text = "First", Href = "#first", Match = BitNavMatch.Exact }, new() { Text = "Second", Href = "#second", Match = BitNavMatch.Exact }
            }))
    };

    [TestMethod,
        DataRow(nameof(BitNav<>)),
        DataRow(nameof(BitNavBar<>)),
        DataRow(nameof(BitMenuButton<>))
    ]
    public async Task AClickOnAnInPageItemShouldMakeItTheCurrentOneWithoutANavigation(string name)
    {
        var navigation = AddNavigation("https://host/", "https://host/docs#first");

        var component = Context.Render(_sections[name]);

        Assert.AreEqual("./docs#first", component.Find("[aria-current]").GetAttribute("href"));

        // Opened in another tab, the link leaves this page where it is.
        await component.Find("a[href$='#second']").ClickAsync(new MouseEventArgs { CtrlKey = true });

        Assert.AreEqual("./docs#first", component.Find("[aria-current]").GetAttribute("href"));

        await component.Find("a[href$='#second']").ClickAsync(new MouseEventArgs());

        component.WaitForAssertion(() => Assert.AreEqual("./docs#second", component.FindAll("[aria-current]").Single().GetAttribute("href")));

        // Going back leads to the very address the navigation manager has held all along.
        await component.InvokeAsync(() => navigation.GoTo("https://host/docs#first"));

        component.WaitForAssertion(() => Assert.AreEqual("./docs#first", component.FindAll("[aria-current]").Single().GetAttribute("href")));
    }

    [TestMethod]
    public void AClickOnAnInPageItemShouldReportTheSelectionOnce()
    {
        AddNavigation("https://host/", "https://host/docs");

        List<string?> selected = [];
        var items = new List<BitNavItem> { new() { Text = "First", Url = "#first" }, new() { Text = "Second", Url = "#second" } };

        var component = RenderComponent<BitNav<BitNavItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.OnSelectItem, item => selected.Add(item?.Text));
        });

        component.Find("a[href$='#second']").Click();

        // Another match of the nav, over the address the navigation manager still holds, keeps it.
        items.Add(new() { Text = "Third", Url = "#third" });
        component.Render(parameters => parameters.Add(p => p.Items, items));

        Assert.AreEqual("./docs#second", component.Find("[aria-current]").GetAttribute("href"));
        CollectionAssert.AreEqual(new[] { "Second" }, selected);
    }

    [TestMethod,
        DataRow("#far", true),
        DataRow("/popups#far", true),
        DataRow("/other#far", false),
        DataRow("#", false)
    ]
    public void AMenuShouldHandTheFocusBackWithoutScrollingAwayFromTheSection(string href, bool preventScroll)
    {
        AddNavigation("https://host/", "https://host/popups");

        var component = RenderComponent<BitMenuButton<BitMenuButtonItem>>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, true, _ => { });
            parameters.Add(p => p.Items, [new() { Text = "Far", Href = href }]);
        });

        component.Find(".bit-mnb-itm").Click();

        component.WaitForAssertion(() => Assert.AreEqual(preventScroll, Context.JSInterop.VerifyFocusAsyncInvoke().Arguments[1]));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public async Task ADrawerShouldCloseOnAnInPageLinkOfAReplacedItemAlone(bool inPage)
    {
        AddNavigation("https://host/", "https://host/docs");

        Context.JSInterop.Setup<bool>("BitBlazorUI.NavBar.isInPageClick").SetResult(inPage);

        var component = RenderComponent<BitNavBar<BitNavBarItem>>(parameters =>
        {
            parameters.Add(p => p.DrawerBreakpoint, BitScreenQuery.LtMd);
            parameters.Bind(p => p.DrawerOpen, true, _ => { });
            parameters.Add(p => p.ItemTemplateRenderMode, BitNavItemTemplateRenderMode.Replace);
            parameters.Add(p => p.ItemTemplate, item => builder => builder.AddMarkupContent(0, "<a class=\"far\" href=\"./docs#far\">Far</a>"));
            parameters.Add(p => p.Items, [new() { Text = "Far" }]);
        });

        await component.InvokeAsync(() => component.Instance._OnMatchChange(true));

        component.Find(".bit-nbr-lit").Click();

        component.WaitForAssertion(() => Assert.AreEqual(inPage is false, component.Instance.DrawerOpen));

        var restores = Context.JSInterop.Invocations["BitBlazorUI.Utils.restoreFocus"];

        Assert.HasCount(inPage ? 1 : 0, restores);
        if (inPage) Assert.AreEqual(true, restores[0].Arguments[3]);
    }

    [TestMethod]
    public void AnItemNoTemplateReplacedShouldRenderNoClickHandlerAroundItsLink()
    {
        AddNavigation("https://host/", "https://host/docs");

        var component = Context.Render(_components[nameof(BitNavBar<>)]);

        Assert.IsFalse(component.Find(".bit-nbr-lit").HasAttribute("blazor:onclick"));
    }

    [TestMethod,
        DataRow(nameof(BitNav<>)),
        DataRow(nameof(BitNavBar<>)),
        DataRow(nameof(BitMenuButton<>)),
        DataRow(nameof(BitBreadcrumb<>)),
        DataRow(nameof(BitLink))
    ]
    public async Task ANavigationManagerThatWasNeverInitializedShouldRenderTheFragmentAlone(string name)
    {
        Services.AddSingleton<NavigationManager>(new UninitializedNavigationManager());

        var component = Context.Render(name is nameof(BitLink)
            ? Of<BitLink>((nameof(BitLink.Href), "#section"), (nameof(BitLink.Match), BitNavMatch.Exact))
            : _components[name]);

        Assert.AreEqual("#section", component.Find("a").GetAttribute("href"));

        await Context.DisposeComponentsAsync();
    }

    [TestMethod]
    public void TheLogoLinkOfANavPanelShouldNameThePageItIsOn()
    {
        AddNavigation("https://host/", "https://host/docs");

        var component = RenderComponent<BitNavPanel<BitNavItem>>(parameters =>
        {
            parameters.Add(p => p.Items, [new() { Text = "Home", Url = "/" }]);
            parameters.Add(p => p.IconUrl, "logo.svg");
            parameters.Add(p => p.IconNavUrl, "#top");
        });

        Assert.AreEqual("./docs#top", component.Find(".bit-npn-hln").GetAttribute("href"));
    }

    [TestMethod,
        DataRow("#pricing ", "https://host/docs#pricing"),
        DataRow("#sec 1", "https://host/docs#sec%201"),
        DataRow("#sec%201", "https://host/docs#sec%201"),
        DataRow("#caf\u00e9", "https://host/docs#caf%C3%A9")
    ]
    public void AnInPageItemShouldBeTheCurrentOneHoweverItsFragmentIsWritten(string url, string uri)
    {
        AddNavigation("https://host/", uri);

        var component = RenderComponent<BitNav<BitNavItem>>(parameters =>
        {
            parameters.Add(p => p.Items, [new() { Text = "Other", Url = "#other" }, new() { Text = "Target", Url = url }]);
        });

        Assert.Contains("Target", component.Find("[aria-current]").TextContent);
    }

    [TestMethod,
        DataRow("https://host/docs#section/", "#section", "#section/"),
        DataRow("https://host/docs#section", "#section/", "#section"),
        DataRow("https://host/docs#section/", "/docs#section", "/docs#section/"),
        DataRow("https://host/docs?q=a/", "/docs?q=a", "/docs?q=a/")
    ]
    public void ASlashEndingAFragmentOrAQueryShouldTellTwoItemsApart(string uri, string other, string target)
    {
        AddNavigation("https://host/", uri);

        var component = RenderComponent<BitNav<BitNavItem>>(parameters =>
        {
            parameters.Add(p => p.Items, [new() { Text = "Other", Url = other }, new() { Text = "Target", Url = target }]);
        });

        Assert.Contains("Target", component.Find("[aria-current]").TextContent);
    }

    [TestMethod,
        DataRow("https://host/docs?gclid=visitor-1", "https://host/docs#section", "./docs?gclid=visitor-1#section"),
        DataRow("https://host/?gclid=visitor-1", "https://host/#section", "./?gclid=visitor-1#section"),
        DataRow("https://host/docs", "https://host/docs#section", "./docs#section")
    ]
    public void TheStructuredDataOfABreadcrumbShouldLeaveOutTheQueryOfTheVisit(string uri, string published, string link)
    {
        AddNavigation("https://host/", uri);

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.StructuredData, true);
            parameters.Add(p => p.Items, [new() { Text = "Section", Href = "#section" }]);
        });

        var json = component.Find("script").TextContent;

        Assert.Contains($"\"{published}\"", json);
        Assert.DoesNotContain("visitor-1", json);
        Assert.AreEqual(link, component.Find("a").GetAttribute("href"));
    }

    [TestMethod,
        DataRow("https://host/dashboard#", "/dashboard"),
        DataRow("https://host/#", "/")
    ]
    public void APlaceholderItemShouldNotTakeTheSelectionFromThePage(string uri, string page)
    {
        AddNavigation("https://host/", uri);

        var component = RenderComponent<BitNav<BitNavItem>>(parameters =>
        {
            parameters.Add(p => p.Items, [new() { Text = "Users", Url = "#" }, new() { Text = "Dashboard", Url = page }]);
        });

        Assert.Contains("Dashboard", component.Find("[aria-current]").TextContent);
    }

    [TestMethod,
        DataRow("https://host/app"),
        DataRow("https://host/app?q=1"),
        DataRow("https://host/app/")
    ]
    public void TheHomeItemShouldBeTheCurrentOneAtTheBaseAddressWithoutItsSlash(string uri)
    {
        AddNavigation("https://host/app/", uri);

        var component = RenderComponent<BitNav<BitNavItem>>(parameters =>
        {
            parameters.Add(p => p.Items, [new() { Text = "Home", Url = "/" }, new() { Text = "Apple", Url = "/apple" }]);
        });

        Assert.AreEqual("/", component.Find("[aria-current]").GetAttribute("href"));
    }

    private TestNavigationManager AddNavigation(string baseUri, string uri)
    {
        var navigation = new TestNavigationManager(baseUri, uri);

        Services.AddSingleton<NavigationManager>(navigation);

        return navigation;
    }

    private sealed class Host : ComponentBase
    {
        [Parameter] public RenderFragment? ChildContent { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, ChildContent);
    }

    private sealed class UninitializedNavigationManager : NavigationManager;

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager(string baseUri, string uri) => Initialize(baseUri, uri);

        // The event of the base class keeps its handlers to itself, in the one field of its type.
        public int Listeners => typeof(NavigationManager)
            .GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Select(info => info.GetValue(this)).OfType<EventHandler<LocationChangedEventArgs>>()
            .Sum(handler => handler.GetInvocationList().Length);

        public void GoTo(string uri)
        {
            Uri = uri;
            NotifyLocationChanged(isInterceptedLink: false);
        }

        protected override void NavigateToCore(string uri, NavigationOptions options) => GoTo(ToAbsoluteUri(uri).ToString());
    }
}
