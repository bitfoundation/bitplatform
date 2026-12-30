using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Infrastructure;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Utilities.Image;

/// <summary>
/// What an image looks like before the page is interactive - prerendered, or statically rendered for good - and
/// how the interactive render takes it over. Nothing attaches a load handler to a prerendered or a static img,
/// so the image is left to the browser there rather than hidden until a load event that is never coming.
/// </summary>
[TestClass]
public class BitImagePrerenderTests : BunitTestContext
{
    [TestMethod]
    public async Task BitImageShouldPrerenderTheImageVisible()
    {
        var html = await Prerenderer.RenderAsync<BitImage>(new Dictionary<string, object?>
        {
            [nameof(BitImage.Src)] = "image.png",
            [nameof(BitImage.Alt)] = "A lighthouse",
        });

        StringAssert.Contains(html, @"src=""image.png""");
        Assert.DoesNotContain("bit-img-hid", html);

        // The img is on screen with its own alt, so there is no stand-in to announce in its place.
        Assert.DoesNotContain("bit-img-alt", html);
    }

    [TestMethod]
    public async Task BitImageShouldPrerenderALazyImageVisible()
    {
        var html = await Prerenderer.RenderAsync<BitImage>(new Dictionary<string, object?>
        {
            [nameof(BitImage.Src)] = "image.png",
            [nameof(BitImage.Loading)] = BitImageLoading.Lazy,
        });

        StringAssert.Contains(html, @"loading=""lazy""");
        Assert.DoesNotContain("bit-img-hid", html);
        Assert.DoesNotContain("bit-img-lzy", html);
    }

    [TestMethod]
    public async Task BitImageShouldPrerenderTheImageRatherThanTheLoadingTemplate()
    {
        var html = await Prerenderer.RenderAsync<BitImage>(new Dictionary<string, object?>
        {
            [nameof(BitImage.Src)] = "image.png",
            [nameof(BitImage.LoadingTemplate)] = (RenderFragment)(b => b.AddContent(0, "loading...")),
        });

        Assert.DoesNotContain("bit-img-hid", html);
        Assert.DoesNotContain("loading...", html);
    }

    [TestMethod]
    public async Task BitImageShouldPrerenderThePlaceholderBehindTheImage()
    {
        var html = await Prerenderer.RenderAsync<BitImage>(new Dictionary<string, object?>
        {
            [nameof(BitImage.Src)] = "image.png",
            [nameof(BitImage.PlaceholderSrc)] = "tiny.png",
        });

        StringAssert.Contains(html, @"src=""tiny.png""");
        StringAssert.Contains(html, "bit-img-nat");
        Assert.DoesNotContain("bit-img-hid", html);
    }

    [TestMethod]
    public async Task BitImageShouldNotPrerenderAFadeIn()
    {
        var html = await Prerenderer.RenderAsync<BitImage>(new Dictionary<string, object?>
        {
            [nameof(BitImage.Src)] = "image.png",
            [nameof(BitImage.FadeIn)] = true,
        });

        Assert.DoesNotContain("bit-img-hid", html);
        Assert.DoesNotContain("bit-img-fde", html);
    }

    [TestMethod]
    public async Task BitImageShouldPrerenderAnImageWithNothingToLoadHidden()
    {
        var html = await Prerenderer.RenderAsync<BitImage>(new Dictionary<string, object?>
        {
            [nameof(BitImage.Alt)] = "A lighthouse",
            [nameof(BitImage.LoadingTemplate)] = (RenderFragment)(b => b.AddContent(0, "loading...")),
        });

        StringAssert.Contains(html, "bit-img-hid");
        StringAssert.Contains(html, "loading...");
    }

    [TestMethod]
    public void BitImageShouldKeepAnImageTheBrowserHadAlreadyLoadedWhenItTakesItOver()
    {
        SetupImage(complete: true, naturalWidth: 640);

        var component = RenderComponent<BitImage>(parameters =>
        {
            parameters.Add(p => p.Src, "image.png");
            parameters.Add(p => p.FadeIn, true);
            parameters.Add(p => p.PlaceholderSrc, "tiny.png");
        });

        var image = component.Find(".bit-img-img");

        Assert.AreEqual(BitImageState.Loaded, component.Instance.LoadingState);
        Assert.IsTrue(image.ClassList.Contains("bit-img-vis"));
        Assert.IsFalse(image.ClassList.Contains("bit-img-nat"));

        // It was on screen all along, so there is no arrival to fade in and no placeholder left to fade out.
        Assert.IsFalse(image.ClassList.Contains("bit-img-fde"));
        Assert.AreEqual(0, component.FindAll(".bit-img-plc").Count);
    }

    [TestMethod]
    public void BitImageShouldReportTheLoadOfAnImageTheBrowserHadAlreadyLoadedOnce()
    {
        SetupImage(complete: true, naturalWidth: 640);

        var loaded = 0;
        var states = new List<BitImageState>();

        var component = RenderComponent<BitImage>(parameters =>
        {
            parameters.Add(p => p.Src, "image.png");
            parameters.Add(p => p.OnLoad, () => loaded++);
            parameters.Add(p => p.OnLoadingStateChange, (BitImageState s) => states.Add(s));
        });

        // The load event of the img is still on its way, and it is what reports the load itself.
        component.Find(".bit-img-img").TriggerEvent("onload", new ProgressEventArgs());

        Assert.AreEqual(1, loaded);
        CollectionAssert.AreEqual(new[] { BitImageState.Loaded }, states);
    }

    [TestMethod]
    public void BitImageShouldHideAnImageStillOnItsWayWhenItTakesItOver()
    {
        SetupImage(complete: false, naturalWidth: 0);

        var component = RenderComponent<BitImage>(parameters =>
        {
            parameters.Add(p => p.Src, "image.png");
            parameters.Add(p => p.LoadingTemplate, (RenderFragment)(b => b.AddContent(0, "loading...")));
        });

        Assert.AreEqual(BitImageState.Loading, component.Instance.LoadingState);
        Assert.IsTrue(component.Find(".bit-img-img").ClassList.Contains("bit-img-hid"));
        Assert.AreEqual(1, component.FindAll(".bit-img-tpl").Count);

        component.Find(".bit-img-img").TriggerEvent("onload", new ProgressEventArgs());

        Assert.IsTrue(component.Find(".bit-img-img").ClassList.Contains("bit-img-vis"));
    }

    [TestMethod]
    public void BitImageShouldLeaveAnImageTheBrowserIsPaintingOnScreenWhenItTakesItOver()
    {
        SetupImage(complete: false, naturalWidth: 640);

        var component = RenderComponent<BitImage>(parameters =>
        {
            parameters.Add(p => p.Src, "image.png");
            parameters.Add(p => p.FadeIn, true);
            parameters.Add(p => p.LoadingTemplate, (RenderFragment)(b => b.AddContent(0, "loading...")));
        });

        // Part of it is on screen already, so it is not taken away for the loading template only to come back.
        Assert.AreEqual(BitImageState.Loading, component.Instance.LoadingState);
        Assert.IsFalse(component.Find(".bit-img-img").ClassList.Contains("bit-img-hid"));
        Assert.AreEqual(0, component.FindAll(".bit-img-tpl").Count);

        component.Find(".bit-img-img").TriggerEvent("onload", new ProgressEventArgs());

        // It was on screen as it arrived, so there is nothing to fade in.
        var image = component.Find(".bit-img-img");
        Assert.AreEqual(BitImageState.Loaded, component.Instance.LoadingState);
        Assert.IsTrue(image.ClassList.Contains("bit-img-vis"));
        Assert.IsFalse(image.ClassList.Contains("bit-img-fde"));
        Assert.IsFalse(image.ClassList.Contains("bit-img-nat"));
    }

    [TestMethod]
    public void BitImageShouldNotTakeABrokenImageForALoadedOne()
    {
        // A failed image is complete as well; only the size it decoded tells the two apart.
        SetupImage(complete: true, naturalWidth: 0);

        var component = RenderComponent<BitImage>(parameters =>
        {
            parameters.Add(p => p.Src, "image.png");
        });

        Assert.AreEqual(BitImageState.Loading, component.Instance.LoadingState);
        Assert.IsTrue(component.Find(".bit-img-img").ClassList.Contains("bit-img-hid"));
    }

    [TestMethod]
    public void BitImageShouldShowAFallbackThatArrivesWhileItTakesTheImageOverAsItsOwn()
    {
        var state = Context.AddBunitPersistentComponentState();
        state.Persist("BitPrerendered", true);
        state.Persist("BitPrerenderedImages", KeyOf("missing.png"));

        // The browser is still being asked about the image when its error event lands.
        var progress = Context.JSInterop.Setup<int>("BitBlazorUI.Utils.getImageProgress", _ => true);

        var component = RenderComponent<BitImage>(parameters =>
        {
            parameters.Add(p => p.Src, "missing.png");
            parameters.Add(p => p.FallbackSrc, "fallback.png");
            parameters.Add(p => p.FadeIn, true);
        });

        component.Find(".bit-img-img").TriggerEvent("onerror", new ErrorEventArgs());

        // The fallback is a new image, so it is the component's from the start rather than the browser's until the
        // answer about the failed one lands - which would then take a fallback already painted away again.
        var image = component.Find(".bit-img-img");
        Assert.AreEqual("fallback.png", image.GetAttribute("src"));
        Assert.IsTrue(image.ClassList.Contains("bit-img-hid"));
        Assert.IsFalse(image.ClassList.Contains("bit-img-nat"));

        component.Find(".bit-img-img").TriggerEvent("onload", new ProgressEventArgs());

        // It arrives as the component's own, faded in.
        Assert.AreEqual(BitImageState.Loaded, component.Instance.LoadingState);
        Assert.IsTrue(component.Find(".bit-img-img").ClassList.Contains("bit-img-fde"));

        // The answer about the failed image that lands afterwards changes nothing.
        progress.SetResult(2);

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(BitImageState.Loaded, component.Instance.LoadingState);
            Assert.IsTrue(component.Find(".bit-img-img").ClassList.Contains("bit-img-fde"));
        });
    }



    [TestMethod]
    public void BitImageShouldNotAskTheBrowserAboutAnImageOfAPageThatWasNeverPrerendered()
    {
        Context.AddBunitPersistentComponentState();

        var component = RenderComponent<BitImage>(parameters =>
        {
            parameters.Add(p => p.Src, "image.png");
            parameters.Add(p => p.FadeIn, true);
            parameters.Add(p => p.LoadingTemplate, (RenderFragment)(b => b.AddContent(0, "loading...")));
        });

        // Nothing was on screen before this render, so the image is the component's from the start: hidden behind
        // its loading template, and faded in when it arrives.
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Utils.getImageProgress"].Count);
        Assert.IsTrue(component.Find(".bit-img-img").ClassList.Contains("bit-img-hid"));
        Assert.AreEqual(1, component.FindAll(".bit-img-tpl").Count);

        component.Find(".bit-img-img").TriggerEvent("onload", new ProgressEventArgs());

        Assert.IsTrue(component.Find(".bit-img-img").ClassList.Contains("bit-img-fde"));
    }



    [TestMethod]
    public void BitImageShouldFadeInAnImageThatAppearsAfterThePrerenderedOnes()
    {
        // The prerender rendered one image, and the browser has finished each one by the time it is asked (#16229).
        SetupImage(complete: true, naturalWidth: 100);

        AssertHandedOver(RenderComponent<BitImage>(FadingImage));
        AssertItsOwn(RenderComponent<BitImage>(FadingImage));
    }

    [TestMethod]
    public void BitImageShouldNotTakeTheHandOverOfAnotherImage()
    {
        // An image only the interactive render has initializes ahead of the one the prerender rendered.
        SetupImage(complete: true, naturalWidth: 100);

        AssertItsOwn(RenderComponent<BitImage>(p => FadingImage(p, "avatar.png")));
        AssertHandedOver(RenderComponent<BitImage>(FadingImage));
    }

    [TestMethod]
    public void BitImageShouldNotTakeTheHandOverOfAnImageOfTheOtherRuntime()
    {
        // The state of a page with islands of both runtimes reaches each of them.
        SetupImage(complete: true, naturalWidth: 100, images: $"w{KeyOf("image.png")[1..]} s{KeyOf("image.png")[1..]}");

        AssertHandedOver(RenderComponent<BitImage>(FadingImage));
        AssertItsOwn(RenderComponent<BitImage>(FadingImage));
    }

    [TestMethod]
    public void BitImageShouldFadeInTheImagesOfAPageThePrerenderedOneNavigatesTo()
    {
        // The interactive render of the first page has only one of the two images its prerender rendered, and the one
        // left is not handed to the next page, which a globally interactive app renders in the browser - nor to the
        // first page once it is navigated back to.
        SetupImage(complete: true, naturalWidth: 100, images: $"{KeyOf("image.png")} {KeyOf("image.png")}");
        SetupRouter(isRouted: true);

        AssertHandedOver(RenderComponent<BitImage>(FadingImage));

        var navigation = Context.Services.GetRequiredService<NavigationManager>();
        var first = navigation.Uri;

        navigation.NavigateTo("/next");
        AssertItsOwn(RenderComponent<BitImage>(FadingImage));

        navigation.NavigateTo(first);
        AssertItsOwn(RenderComponent<BitImage>(FadingImage));
    }

    [TestMethod]
    public void BitImageShouldTakeOverAnImageOfAPageThatChangesItsOwnQueryAsItStarts()
    {
        SetupImage(complete: true, naturalWidth: 100, images: $"{KeyOf("logo.png")} {KeyOf("image.png")}");
        SetupRouter(isRouted: true);

        AssertHandedOver(RenderComponent<BitImage>(p => FadingImage(p, "logo.png")));

        var navigation = Context.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(navigation.GetUriWithQueryParameter("page", 1));

        AssertHandedOver(RenderComponent<BitImage>(FadingImage));
        AssertItsOwn(RenderComponent<BitImage>(FadingImage));
    }

    [TestMethod]
    public async Task BitImageShouldAskTheBrowserUntilTheStateOfAnEnhancedNavigationArrives()
    {
        var page = await StartPageAsync(images: KeyOf("image.png"));

        AssertHandedOver(RenderComponent<BitImage>(FadingImage));
        AssertItsOwn(RenderComponent<BitImage>(FadingImage));

        // The component of an island whose parameters the navigation changes is replaced before the state arrives, while
        // the image is on screen.
        // A circuit is sent an empty state along with that change.
        Context.Services.GetRequiredService<NavigationManager>().NavigateTo("/next");
        await page.ArriveAsync([]);
        AssertHandedOver(RenderComponent<BitImage>(FadingImage));

        // Taken as it arrives, ahead of the first image that asks: the framework empties what is left of it by then.
        await page.ArriveAsync(new() { ["BitPrerendered"] = true, ["BitPrerenderedPath"] = "/next", ["BitPrerenderedImages"] = KeyOf("image.png") });
        page.Empty();

        AssertHandedOver(RenderComponent<BitImage>(FadingImage));
        AssertItsOwn(RenderComponent<BitImage>(FadingImage));
    }

    [TestMethod]
    public async Task BitImageShouldAskTheBrowserWhereTheStateArrivedBeforeAnyComponentAskedForIt()
    {
        // Nothing of the library was on the first page, nor in the first island of the next one, after which the
        // framework empties the state.
        var page = await StartPageAsync(images: null);
        await page.ArriveAsync(new() { ["BitPrerendered"] = true, ["BitPrerenderedImages"] = KeyOf("image.png") });
        page.Empty();

        AssertHandedOver(RenderComponent<BitImage>(FadingImage));
    }

    [TestMethod]
    public void BitImageShouldAskTheBrowserWhereTheStateIsTheOneOfAnotherPage()
    {
        // A link followed before the circuit had connected: the state is the one of the page it was left from.
        SetupImage(complete: true, naturalWidth: 100, path: "/previous");

        AssertHandedOver(RenderComponent<BitImage>(FadingImage));
        AssertHandedOver(RenderComponent<BitImage>(FadingImage));
    }

    [TestMethod]
    public void BitImageShouldNotTakeTheHandOverOfALazyContent()
    {
        // Each kind is handed over on its own.
        var state = Context.AddBunitPersistentComponentState();
        state.Persist("BitPrerendered", true);
        state.Persist("BitPrerenderedContents", 1);

        AssertItsOwn(RenderComponent<BitImage>(FadingImage));
    }

    [TestMethod]
    public void BitImageShouldCarryOverTheImagesItsPrerenderEndsWith()
    {
        var state = Context.AddBunitPersistentComponentState();
        Context.SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        // The page replaces a skeleton once its data has loaded, and gives another image its source.
        var skeleton = RenderComponent<Island>(p => p.Add(i => i.Src, "skeleton.png").SetAssignedRenderMode(RenderMode.InteractiveServer));
        skeleton.Render(p => p.Add(i => i.Src, null));

        var late = RenderComponent<BitImage>(p => p.SetAssignedRenderMode(RenderMode.InteractiveServer));
        late.Render(p => p.Add(i => i.Src, "late.png"));

        RenderComponent<BitImage>(p => p.Add(i => i.Src, "browser.png").SetAssignedRenderMode(RenderMode.InteractiveWebAssembly));
        RenderComponent<BitImage>(p => p.Add(i => i.Src, "auto.png").SetAssignedRenderMode(RenderMode.InteractiveAuto));

        // One of a static page is followed by no interactive render.
        RenderComponent<BitImage>(p => p.Add(i => i.Src, "static.png"));

        state.TriggerOnPersisting();

        Assert.IsTrue(state.TryTake<bool>("BitPrerendered", out var prerendered) && prerendered);
        Assert.IsTrue(state.TryTake<string>("BitPrerenderedImages", out var images));
        Assert.AreEqual($"s{KeyOf("late.png")[1..]} w{KeyOf("browser.png")[1..]} {KeyOf("auto.png")}", images);
    }

    private static void FadingImage(ComponentParameterCollectionBuilder<BitImage> parameters) => FadingImage(parameters, "image.png");

    private static void FadingImage(ComponentParameterCollectionBuilder<BitImage> parameters, string src)
    {
        parameters.Add(p => p.Src, src);
        parameters.Add(p => p.FadeIn, true);
        parameters.Add(p => p.LoadingTemplate, (RenderFragment)(b => b.AddContent(0, "loading...")));
    }

    private int AskedCount => Context.JSInterop.Invocations["BitBlazorUI.Utils.getImageProgress"].Count;

    private int _asked;

    // The image was on screen all along: the browser is asked about it, and it does not fade in.
    private void AssertHandedOver(IRenderedComponent<BitImage> component)
    {
        component.WaitForAssertion(() => Assert.AreEqual(BitImageState.Loaded, component.Instance.LoadingState));

        Assert.AreEqual(++_asked, AskedCount);
        Assert.IsFalse(component.Find(".bit-img-img").ClassList.Contains("bit-img-fde"));
    }

    // The image is the component's from its first render: held back behind its loading template without a look at the
    // browser, and faded in when it arrives.
    private void AssertItsOwn(IRenderedComponent<BitImage> component)
    {
        Assert.AreEqual(_asked, AskedCount);
        Assert.AreEqual(BitImageState.Loading, component.Instance.LoadingState);
        Assert.IsTrue(component.Find(".bit-img-img").ClassList.Contains("bit-img-hid"));
        Assert.AreEqual(1, component.FindAll(".bit-img-tpl").Count);

        component.Find(".bit-img-img").TriggerEvent("onload", new ProgressEventArgs());

        Assert.IsTrue(component.Find(".bit-img-img").ClassList.Contains("bit-img-fde"));
    }

    // What the prerender carries over of an image either runtime may take over: the FNV-1a hash of its Src, Srcset,
    // DarkSrc and DarkSrcset, each one ended by a line feed.
    internal static string KeyOf(string src, string? darkSrc = null)
    {
        var hash = $"{src}\n\n{darkSrc}\n\n".Aggregate(2166136261u, (hash, character) => unchecked((hash ^ character) * 16777619u));

        return $"a{hash:x8}";
    }

    // Answers the way Utils.getImageProgress reads an img: 2 finished, 1 painting, 0 nothing on screen (or broken),
    // to the interactive render that replaces a prerendered one, which the prerender carries over in the state along
    // with the images it rendered.
    private void SetupImage(bool complete, int naturalWidth, string? images = null, string? path = null)
    {
        var state = Context.AddBunitPersistentComponentState();
        state.Persist("BitPrerendered", true);
        state.Persist("BitPrerenderedImages", images ?? KeyOf("image.png"));
        if (path is not null) state.Persist("BitPrerenderedPath", path);

        SetupProgress(naturalWidth > 0 ? (complete ? 2 : 1) : 0);
    }

    private void SetupProgress(int progress) =>
        Context.JSInterop.Setup<int>("BitBlazorUI.Utils.getImageProgress", _ => true).SetResult(progress);

    private void SetupRouter(bool isRouted) =>
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isRoutedPage", _ => true).SetResult(isRouted);

    // A page of islands whose state the framework delivers, the way it does to a circuit or a WebAssembly app.
    private async Task<IslandsPage> StartPageAsync(string? images)
    {
        SetupProgress(2);
        SetupRouter(isRouted: false);

        var page = new IslandsPage();
        Context.Services.AddSingleton(page.State);

        await page.StartAsync(images is null ? [] : new() { ["BitPrerendered"] = true, ["BitPrerenderedImages"] = images });

        return page;
    }

    private sealed class IslandsPage : IPersistentComponentStateStore
    {
        private readonly ComponentStatePersistenceManager _manager = new(NullLogger<ComponentStatePersistenceManager>.Instance);

        private Dictionary<string, byte[]> _entries = [];

        public PersistentComponentState State => _manager.State;

        public Task StartAsync(Dictionary<string, object> entries) => RestoreAsync(entries, RestoreContext.InitialValue);

        public Task ArriveAsync(Dictionary<string, object> entries) => RestoreAsync(entries, RestoreContext.ValueUpdate);

        public void Empty() => _entries.Clear();

        private Task RestoreAsync(Dictionary<string, object> entries, RestoreContext context)
        {
            _entries = entries.ToDictionary(e => e.Key, e => JsonSerializer.SerializeToUtf8Bytes(e.Value));

            return _manager.RestoreStateAsync(this, context);
        }

        Task<IDictionary<string, byte[]>> IPersistentComponentStateStore.GetPersistedStateAsync() => Task.FromResult<IDictionary<string, byte[]>>(_entries);

        Task IPersistentComponentStateStore.PersistStateAsync(IReadOnlyDictionary<string, byte[]> state) => Task.CompletedTask;
    }

    private sealed class Island : ComponentBase
    {
        [Parameter] public string? Src { get; set; }

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            if (Src is null) return;

            builder.OpenComponent<BitImage>(0);
            builder.AddAttribute(1, nameof(BitImage.Src), Src);
            builder.CloseComponent();
        }
    }
}
