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
            (nameof(BitNavBar<>.ChildContent), Of<BitNavBarOption>((nameof(BitNavBarOption.Text), "Section"), (nameof(BitNavBarOption.Url), "#section"))))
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

        await component.InvokeAsync(() => navigation.GoTo("https://host/docs?v=2#second"));

        component.WaitForAssertion(() => Assert.AreEqual("./docs?v=2#second", component.Find("[aria-current]").GetAttribute("href")));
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
