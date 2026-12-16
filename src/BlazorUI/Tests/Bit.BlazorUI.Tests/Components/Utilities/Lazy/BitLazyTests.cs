using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Utilities.Lazy;

[TestClass]
public class BitLazyTests : BunitTestContext
{
    private const string Register = "BitBlazorUI.Observers.registerIntersection";
    private const string Unregister = "BitBlazorUI.Observers.unregisterIntersection";

    private IReadOnlyList<JSRuntimeInvocation> Registrations() => Context.JSInterop.Invocations.Where(i => i.Identifier == Register).ToList();

    private IReadOnlyList<JSRuntimeInvocation> Unregistrations() => Context.JSInterop.Invocations.Where(i => i.Identifier == Unregister).ToList();

    // The browser observes the element: the content waits for it to report.
    private void SetupObserver(bool observed = true) => Context.JSInterop.Setup<bool>(Register, _ => true).SetResult(observed);

    private IRenderedComponent<BitLazy> RenderLazy(InitCounter counter, System.Action<ComponentParameterCollectionBuilder<BitLazy>>? parameters = null)
    {
        return RenderComponent<BitLazy>(p =>
        {
            p.AddChildContent<CountedContent>(c => c.Add(x => x.Counter, counter));
            parameters?.Invoke(p);
        });
    }

    [TestMethod]
    public void BitLazyShouldRenderThePlaceholderAndNotTheContentUntilItNearsTheViewport()
    {
        SetupObserver();
        var counter = new InitCounter();

        var component = RenderLazy(counter, p => p.Add(x => x.PlaceholderTemplate, Markup("<span class=\"wait\">Soon</span>")));

        component.MarkupMatches(@"<div class=""bit-lzy"" aria-busy=""true"" id:ignore><div class=""bit-lzy-plh""><span class=""wait"">Soon</span></div></div>");
        Assert.AreEqual(0, counter.Initialized, "nothing of the content is initialized before it nears the viewport");
        Assert.IsEmpty(component.FindAll(".content"));
    }

    [TestMethod]
    public async Task BitLazyShouldBeBusyOnlyWhileItHoldsThePlaceholder()
    {
        SetupObserver();

        var component = RenderLazy(new());

        Assert.AreEqual("true", component.Find(".bit-lzy").GetAttribute("aria-busy"));

        await component.InvokeAsync(() => component.Instance._OnIntersect());

        Assert.IsFalse(component.Find(".bit-lzy").HasAttribute("aria-busy"));
    }

    [TestMethod]
    public void BitLazyShouldObserveItsRootWithTheDefaultRootMargin()
    {
        SetupObserver();

        var component = RenderLazy(new());

        var registration = Registrations().Single();
        Assert.AreEqual(component.Instance.UniqueId, registration.Arguments[0]);
        Assert.AreEqual(component.Instance.RootElement.Id, ((ElementReference)registration.Arguments[1]!).Id);
        Assert.AreEqual("200px", registration.Arguments[3]);
    }

    [TestMethod]
    public void BitLazyShouldObserveWithTheRootMarginItIsGiven()
    {
        SetupObserver();

        RenderLazy(new(), p => p.Add(x => x.RootMargin, "50% 0px"));

        Assert.AreEqual("50% 0px", Registrations().Single().Arguments[3]);
    }

    [TestMethod]
    public async Task BitLazyShouldRenderItsContentOnceItIntersectsAndReleaseTheObserver()
    {
        SetupObserver();
        var counter = new InitCounter();
        var visible = 0;

        var component = RenderLazy(counter, p => p.Add(x => x.OnVisible, () => visible++));

        await component.InvokeAsync(() => component.Instance._OnIntersect());

        Assert.AreEqual(1, counter.Initialized);
        Assert.AreEqual(1, visible);
        Assert.IsEmpty(component.FindAll(".bit-lzy-plh"), "the placeholder makes way for the content");
        Assert.HasCount(1, component.FindAll(".content"));
        Assert.HasCount(1, Unregistrations(), "the observer is released as soon as it has reported");
    }

    [TestMethod]
    public async Task BitLazyShouldKeepItsContentRenderedAndNeverObserveAgain()
    {
        SetupObserver();
        var counter = new InitCounter();
        var visible = 0;

        var component = RenderLazy(counter, p => p.Add(x => x.OnVisible, () => visible++));

        await component.InvokeAsync(() => component.Instance._OnIntersect());
        await component.InvokeAsync(() => component.Instance._OnIntersect());
        component.Render(p => p.Add(x => x.RootMargin, "10px"));

        Assert.AreEqual(1, counter.Initialized, "the content is never replaced, so its state survives");
        Assert.AreEqual(1, visible, "OnVisible is raised once");
        Assert.HasCount(1, component.FindAll(".content"));
        Assert.HasCount(1, Registrations());
    }

    [TestMethod]
    public void BitLazyShouldRenderItsContentRightAwayWhereThereIsNoObserver()
    {
        // The script answers false: no IntersectionObserver, a rootMargin refused, or no element.
        SetupObserver(observed: false);
        var counter = new InitCounter();
        var visible = 0;

        var component = RenderLazy(counter, p => p.Add(x => x.OnVisible, () => visible++));

        Assert.AreEqual(1, counter.Initialized);
        Assert.AreEqual(1, visible);
        Assert.HasCount(1, component.FindAll(".content"));
    }

    [TestMethod]
    public void BitLazyShouldRenderItsContentRightAwayWhenTheObserverCannotBeRegistered()
    {
        Context.JSInterop.Setup<bool>(Register, _ => true).SetException(new JSException("The script failed."));
        var counter = new InitCounter();

        var component = RenderLazy(counter);

        Assert.AreEqual(1, counter.Initialized);
        Assert.HasCount(1, component.FindAll(".content"));
    }

    [TestMethod]
    public void BitLazyShouldRenderItsContentAndReleaseTheObserverWhenItsRegistrationTimesOut()
    {
        // A registration that timed out may still have been made in the browser.
        Context.JSInterop.Setup<bool>(Register, _ => true).SetCanceled();
        var counter = new InitCounter();

        var component = RenderLazy(counter);

        Assert.AreEqual(1, counter.Initialized);
        Assert.HasCount(1, component.FindAll(".content"));
        Assert.HasCount(1, Unregistrations(), "an observer the browser may have made is released");
    }

    [TestMethod]
    public void BitLazyShouldRenderItsContentOnAStaticSsrPage()
    {
        // A page rendered by static SSR never becomes interactive, so there is nothing to wait for.
        Context.SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var counter = new InitCounter();

        var component = RenderLazy(counter);

        Assert.AreEqual(1, counter.Initialized);
        Assert.HasCount(1, component.FindAll(".content"));
        Context.JSInterop.VerifyNotInvoke(Register);
    }

    [TestMethod]
    public async Task BitLazyShouldRenderItsContentThroughTheHtmlRendererOfAStaticPage()
    {
        var html = await Prerenderer.RenderAsync<BitLazy>(new Dictionary<string, object?>
        {
            [nameof(BitLazy.ChildContent)] = (RenderFragment)(b => b.AddMarkupContent(0, "<p class=\"content\">Heavy</p>")),
        });

        StringAssert.Contains(html, "<p class=\"content\">Heavy</p>");
    }

    [TestMethod]
    public void BitLazyShouldLeaveItsContentOutOfAPrerenderByDefault()
    {
        Context.SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var counter = new InitCounter();

        var component = RenderLazy(counter, p => p.SetAssignedRenderMode(Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveWebAssembly));

        Assert.AreEqual(0, counter.Initialized);
        Assert.HasCount(1, component.FindAll(".bit-lzy-plh"));
        Context.JSInterop.VerifyNotInvoke(Register);
    }

    [TestMethod]
    public void BitLazyShouldRenderItsContentInAPrerenderWithPrerender()
    {
        Context.SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var counter = new InitCounter();

        var component = RenderLazy(counter, p =>
        {
            p.SetAssignedRenderMode(Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer);
            p.Add(x => x.Prerender, true);
        });

        Assert.AreEqual(1, counter.Initialized);
        Assert.HasCount(1, component.FindAll(".content"));
        Context.JSInterop.VerifyNotInvoke(Register);
    }

    [TestMethod]
    public void BitLazyWithPrerenderShouldStillWaitForTheViewportOnceInteractive()
    {
        Context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        SetupObserver();
        var counter = new InitCounter();

        var component = RenderLazy(counter, p =>
        {
            p.SetAssignedRenderMode(Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer);
            p.Add(x => x.Prerender, true);
        });

        Assert.AreEqual(0, counter.Initialized);
        Assert.HasCount(1, Registrations());
    }

    [TestMethod]
    public void BitLazyWithPrerenderShouldKeepTheContentItsPrerenderRendered()
    {
        // The interactive render replaces a prerender, which carried that over in the state of the page.
        var state = Context.AddBunitPersistentComponentState();
        state.Persist("BitPrerendered", true);
        state.Persist("BitPrerenderedContents", 1);
        Context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        SetupObserver();
        var counter = new InitCounter();
        var visible = 0;

        var component = RenderLazy(counter, p =>
        {
            p.SetAssignedRenderMode(Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer);
            p.Add(x => x.Prerender, true);
            p.Add(x => x.OnVisible, () => visible++);
        });

        Assert.AreEqual(1, counter.Initialized, "the content is never swapped for the placeholder and back");
        Assert.AreEqual(1, visible);
        Assert.IsEmpty(component.FindAll(".bit-lzy-plh"));
        Assert.IsEmpty(Registrations(), "there is nothing left to wait for");
    }

    [TestMethod]
    public void BitLazyWithPrerenderShouldWaitForTheViewportOnAPageTheAppNavigatesToAfterAPrerenderedOne()
    {
        var state = Context.AddBunitPersistentComponentState();
        state.Persist("BitPrerendered", true);
        state.Persist("BitPrerenderedContents", 1);
        Context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        SetupObserver();

        void Prerendered(ComponentParameterCollectionBuilder<BitLazy> p)
        {
            p.SetAssignedRenderMode(Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer);
            p.Add(x => x.Prerender, true);
        }

        // The page the prerender rendered keeps its content.
        var first = new InitCounter();
        RenderLazy(first, Prerendered);
        Assert.AreEqual(1, first.Initialized);

        // A globally interactive app renders the next page in the browser: nothing was prerendered there.
        Context.Services.GetRequiredService<NavigationManager>().NavigateTo("/next");
        var second = new InitCounter();
        RenderLazy(second, Prerendered);
        Assert.AreEqual(0, second.Initialized);
        Assert.HasCount(1, Registrations());

        // A page prerendered again (an enhanced navigation that carries a prerender's state) hands over again.
        state.Persist("BitPrerendered", true);
        state.Persist("BitPrerenderedContents", 1);
        var third = new InitCounter();
        RenderLazy(third, Prerendered);
        Assert.AreEqual(1, third.Initialized);
        Assert.HasCount(1, Registrations());
    }

    [TestMethod]
    public void BitLazyWithPrerenderShouldWaitForTheViewportWhenItAppearsAfterThePrerenderedOnes()
    {
        // The prerender rendered one content; a second BitLazy appears later on the same page (once its data loads).
        var state = Context.AddBunitPersistentComponentState();
        state.Persist("BitPrerendered", true);
        state.Persist("BitPrerenderedContents", 1);
        Context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        SetupObserver();

        void Prerendered(ComponentParameterCollectionBuilder<BitLazy> p)
        {
            p.SetAssignedRenderMode(Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer);
            p.Add(x => x.Prerender, true);
        }

        var first = new InitCounter();
        RenderLazy(first, Prerendered);
        Assert.AreEqual(1, first.Initialized);
        Assert.IsEmpty(Registrations());

        var later = new InitCounter();
        RenderLazy(later, Prerendered);
        Assert.AreEqual(0, later.Initialized, "nothing of it was prerendered, so it waits for the viewport");
        Assert.HasCount(1, Registrations());
    }

    [TestMethod]
    public async Task BitLazyWithPrerenderShouldNotTakeAHandOverThePreviousPageLeftThroughARouter()
    {
        // The prerender of the first page rendered two contents, of which its interactive render has only one: one is
        // left unclaimed as the router renders the next page from its own LocationChanged handler.
        var state = Context.AddBunitPersistentComponentState();
        state.Persist("BitPrerendered", true);
        state.Persist("BitPrerenderedContents", 2);
        Context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        SetupObserver();
        var navigation = Context.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(RouterFirstPage.Route);

        var router = RenderComponent<Router>(p => p
            .Add(r => r.AppAssembly, typeof(BitLazyTests).Assembly)
            .Add(r => r.Found, (RenderFragment<RouteData>)(data => b =>
            {
                b.OpenComponent<RouteView>(0);
                b.AddAttribute(1, nameof(RouteView.RouteData), data);
                b.CloseComponent();
            })));

        Assert.HasCount(1, router.FindAll(".first-content"));

        await router.InvokeAsync(() => navigation.NavigateTo(RouterSecondPage.Route));

        Assert.IsEmpty(router.FindAll(".second-content"), "nothing of the next page was prerendered");
        Assert.HasCount(1, router.FindAll(".bit-lzy-plh"));
    }

    [TestMethod]
    public async Task BitLazyShouldKeepAnAriaBusyTheAppSets()
    {
        SetupObserver();

        var component = RenderLazy(new(), p => p.Add(x => x.HtmlAttributes, new Dictionary<string, object> { ["aria-busy"] = "false" }));
        Assert.AreEqual("false", component.Find(".bit-lzy").GetAttribute("aria-busy"));

        component.Render(p => p.Add(x => x.HtmlAttributes, new Dictionary<string, object> { ["aria-busy"] = "true" }));
        await component.InvokeAsync(() => component.Instance._OnIntersect());
        Assert.AreEqual("true", component.Find(".bit-lzy").GetAttribute("aria-busy"), "the app's content still loads its own data");
    }

    [TestMethod]
    public void BitLazyWithoutPrerenderShouldWaitForTheViewportAfterAPrerender()
    {
        var state = Context.AddBunitPersistentComponentState();
        state.Persist("BitPrerendered", true);
        Context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        SetupObserver();
        var counter = new InitCounter();

        RenderLazy(counter, p => p.SetAssignedRenderMode(Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer));

        Assert.AreEqual(0, counter.Initialized);
        Assert.HasCount(1, Registrations());
    }

    [TestMethod]
    public async Task BitLazyShouldRenderItsContentBeforeTheObserverIsReleased()
    {
        SetupObserver();
        var release = Context.JSInterop.SetupVoid(Unregister, _ => true);
        var counter = new InitCounter();

        var component = RenderLazy(counter);

        var intersect = component.InvokeAsync(() => component.Instance._OnIntersect());

        // The release is still out, and the content is there already.
        Assert.AreEqual(1, counter.Initialized);
        Assert.HasCount(1, Unregistrations());
        Assert.IsFalse(intersect.IsCompleted, "the call returns only once the observer is released");

        release.SetVoidResult();
        await intersect;
    }

    [TestMethod]
    public async Task BitLazyShouldRenderItsContentEvenWhenTheObserverCannotBeReleased()
    {
        SetupObserver();
        Context.JSInterop.SetupVoid(Unregister, _ => true).SetException(new JSException("The script failed."));
        var counter = new InitCounter();

        var component = RenderLazy(counter);

        await component.InvokeAsync(() => component.Instance._OnIntersect());

        Assert.AreEqual(1, counter.Initialized);
        Assert.HasCount(1, component.FindAll(".content"));
    }

    [TestMethod]
    public void BitLazyShouldObserveAgainWithARootMarginChangedWhileItWaits()
    {
        SetupObserver();

        var component = RenderLazy(new(), p => p.Add(x => x.RootMargin, "10px"));

        component.Render(p => p.Add(x => x.RootMargin, "300px"));
        component.Render(p => p.Add(x => x.RootMargin, "300px"));

        var registrations = Registrations();
        Assert.HasCount(2, registrations, "a margin left as it was registers nothing again");
        Assert.AreEqual("10px", registrations[0].Arguments[3]);
        Assert.AreEqual("300px", registrations[1].Arguments[3]);
    }

    [TestMethod]
    public void BitLazyShouldObserveWithARootMarginChangedWhileItsFirstRegistrationWasOut()
    {
        var registration = Context.JSInterop.Setup<bool>(Register, _ => true);

        var component = RenderLazy(new(), p => p.Add(x => x.RootMargin, "10px"));

        component.Render(p => p.Add(x => x.RootMargin, "300px"));
        Assert.HasCount(1, Registrations(), "a registration that is out is not repeated");

        registration.SetResult(true);

        component.WaitForAssertion(() => Assert.HasCount(2, Registrations()));
        Assert.AreEqual("300px", Registrations()[1].Arguments[3]);
    }

    [TestMethod]
    public async Task BitLazyShouldReleaseAnObserverThatStillReportsAfterItsContentRendered()
    {
        SetupObserver();

        var component = RenderLazy(new());

        await component.InvokeAsync(() => component.Instance._OnIntersect());
        Assert.HasCount(1, Unregistrations());

        // Its release was lost: the observer reports again, and is released again.
        await component.InvokeAsync(() => component.Instance._OnIntersect());
        Assert.HasCount(2, Unregistrations());
    }

    [TestMethod]
    public void BitLazyShouldApplyThePlaceholderAndRootStylesAndClasses()
    {
        SetupObserver();

        var component = RenderLazy(new(), p =>
        {
            p.Add(x => x.Classes, new BitLazyClassStyles { Root = "root-class", Placeholder = "plh-class" });
            p.Add(x => x.Styles, new BitLazyClassStyles { Root = "color: red", Placeholder = "min-height: 12rem" });
        });

        var root = component.Find(".bit-lzy");
        Assert.IsTrue(root.ClassList.Contains("root-class"));
        Assert.Contains("color: red", root.GetAttribute("style")!);

        var placeholder = component.Find(".bit-lzy-plh");
        Assert.IsTrue(placeholder.ClassList.Contains("plh-class"));
        Assert.AreEqual("min-height: 12rem", placeholder.GetAttribute("style"));
    }

    [TestMethod]
    public async Task BitLazyShouldReleaseTheObserverWhenDisposedWhileWaiting()
    {
        SetupObserver();

        RenderLazy(new());

        await Context.DisposeComponentsAsync();

        Assert.HasCount(1, Unregistrations());
    }

    [TestMethod]
    public async Task BitLazyShouldNotReleaseTheObserverAgainWhenDisposedAfterItsContentRendered()
    {
        SetupObserver();

        var component = RenderLazy(new());
        await component.InvokeAsync(() => component.Instance._OnIntersect());

        await Context.DisposeComponentsAsync();

        Assert.HasCount(1, Unregistrations());
    }

    [TestMethod]
    public async Task BitLazyDisposedWhileItsObserverIsBeingRegisteredShouldReleaseItOnceRegistered()
    {
        var registration = Context.JSInterop.Setup<bool>(Register, _ => true);
        var counter = new InitCounter();

        RenderLazy(counter);

        await Context.DisposeComponentsAsync();

        Assert.IsEmpty(Unregistrations(), "nothing to release before the registration has run");

        registration.SetResult(true);

        // The registration resumes on the dispatcher of the renderer.
        for (var i = 0; i < 100 && Unregistrations().Count == 0; i++)
        {
            await Task.Delay(10);
        }

        Assert.HasCount(1, Unregistrations(),"the registration releases the observer it made for a disposed component");
        Assert.AreEqual(0, counter.Initialized);
    }

    [TestMethod]
    public async Task BitLazyShouldIgnoreAnIntersectionAfterItWasDisposed()
    {
        SetupObserver();
        var counter = new InitCounter();
        var visible = 0;

        var component = RenderLazy(counter, p => p.Add(x => x.OnVisible, () => visible++));
        var instance = component.Instance;

        await Context.DisposeComponentsAsync();
        await instance._OnIntersect();

        Assert.AreEqual(0, counter.Initialized);
        Assert.AreEqual(0, visible);
    }

    private static RenderFragment Markup(string markup) => b => b.AddMarkupContent(0, markup);



    // Two pages a router renders, each with a lazy whose prerender rendered its content.
    [Route(Route)]
    public sealed class RouterFirstPage : ComponentBase
    {
        public const string Route = "/bit-lazy-tests/first";

        protected override void BuildRenderTree(RenderTreeBuilder builder) => LazyPage(builder, "first-content");
    }

    [Route(Route)]
    public sealed class RouterSecondPage : ComponentBase
    {
        public const string Route = "/bit-lazy-tests/second";

        protected override void BuildRenderTree(RenderTreeBuilder builder) => LazyPage(builder, "second-content");
    }

    private static void LazyPage(RenderTreeBuilder builder, string contentClass)
    {
        builder.OpenComponent<BitLazy>(0);
        builder.AddAttribute(1, nameof(BitLazy.Prerender), true);
        builder.AddAttribute(2, nameof(BitLazy.ChildContent), (RenderFragment)(b =>
        {
            b.OpenElement(0, "p");
            b.AddAttribute(1, "class", contentClass);
            b.CloseElement();
        }));
        builder.CloseComponent();
    }

    public sealed class InitCounter
    {
        public int Initialized;
    }

    // Content that counts how many times it is initialized, which is what BitLazy puts off.
    public sealed class CountedContent : ComponentBase
    {
        [Parameter] public InitCounter Counter { get; set; } = default!;

        protected override void OnInitialized() => Counter.Initialized++;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "p");
            builder.AddAttribute(1, "class", "content");
            builder.AddContent(2, "Heavy");
            builder.CloseElement();
        }
    }
}
