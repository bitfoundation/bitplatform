using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Components.Web;

namespace Bit.BlazorUI;

/// <summary>
/// Whether a component renders what a visitor has already been shown by a prerender. A prerender (and a static SSR
/// page) is told apart by its renderer, which is not an interactive one; the interactive render that replaces it cannot
/// tell on its own, so the prerender has the page carry that over in its <see cref="PersistentComponentState"/>. A
/// component that hands something over from the browser at its first render (an image the browser was already
/// painting) does so only then, and a page that was never prerendered costs it nothing.
/// </summary>
internal static class BitPrerender
{
    private const string StateKey = "BitPrerendered";
    private const string PathStateKey = "BitPrerenderedPath";
    private const string ImagesStateKey = "BitPrerenderedImages";
    private const string ContentsStateKey = "BitPrerenderedContents";

    // The runtime the interactive render of a prerendered image runs in: the state of a page with islands of both
    // reaches each of them, with the images of the other one in it.
    private const char ServerImage = 's';
    private const char WebAssemblyImage = 'w';
    private const char AnyImage = 'a';

    // The updates of the state alone: the callback is called right away only on a page whose state came as one.
    private static readonly RestoreOptions UpdatesOnly = new()
    {
        AllowUpdates = true,
        RestoreBehavior = RestoreBehavior.SkipInitialValue | RestoreBehavior.SkipLastSnapshot
    };

    // Keyed on the state rather than held statically, so nothing outlives the request or the circuit it belongs to.
    // Components initialize and the persisting callbacks run on the renderer's dispatcher, so an entry is never
    // touched concurrently.
    private static readonly ConditionalWeakTable<PersistentComponentState, PageState> Pages = new();

    /// <summary>
    /// Whether the component rendering now is prerendered, or replaces what a prerender rendered. Once a page has
    /// been carried over from a prerender this keeps answering yes for the circuit (or the WebAssembly app) it
    /// started, since the persisted entry can be taken only once and a page reached later through an enhanced
    /// navigation is prerendered again - what it costs a page that was not is one look at the browser per component.
    /// </summary>
    /// <param name="services">The services of the component, which hold the state of the page.</param>
    /// <param name="staticRender">Whether the component is rendered statically (<see cref="BitComponentBase.IsStaticRender"/>).</param>
    internal static bool IsHandOver(IServiceProvider services, bool staticRender)
    {
        if (staticRender)
        {
            CarryOver(services);

            return true;
        }

        return TakeOver(services)?.Prerendered ?? false;
    }

    /// <summary>
    /// Has the page carry over that its prerender rendered the content of one more component that keeps it without
    /// asking the browser (BitLazy's content), for <see cref="IsContentHandOver"/> to hand over to the interactive render.
    /// </summary>
    /// <param name="services">The services of the component, which hold the state of the page.</param>
    internal static void CarryOverContent(IServiceProvider services)
    {
        if (CarryOver(services) is { } page) page.PrerenderedContents++;
    }

    /// <summary>
    /// Whether the interactive component rendering now replaces one whose content a prerender rendered (see
    /// <see cref="CarryOverContent"/>) - for a component that keeps what the prerender rendered without asking the
    /// browser (BitLazy's content), which <see cref="IsHandOver"/> cannot tell it: that one keeps answering yes on every
    /// page the app goes to later. The prerender counts the contents it rendered, and the page hands over that many, one
    /// to each component that asks, in the order they initialize - the order the prerender rendered them in. So a
    /// component that first appears later on the same page (once its data loads interactively), or on a page the app
    /// navigates to, is not handed over and waits for the viewport; a page prerendered again (an enhanced navigation,
    /// whose state the framework delivers to the components it adds) hands over its own count.
    /// </summary>
    /// <param name="services">The services of the component, which hold the state of the page.</param>
    internal static bool IsContentHandOver(IServiceProvider services)
    {
        if (TakeOver(services) is not { ContentsToHandOver: > 0 } page) return false;
        if (page.IsOnHandOverPage() is false) return false;

        page.ContentsToHandOver--;

        return true;
    }

    /// <summary>
    /// Has the page carry over that its prerender rendered an image, for <see cref="IsImageHandOver"/> to hand over to
    /// the interactive render.
    /// </summary>
    /// <param name="services">The services of the component, which hold the state of the page.</param>
    /// <param name="renderMode">The render mode of the component, which says what runtime it is handed over to.</param>
    /// <param name="getKey">
    /// The key of the image (see <see cref="GetImageKey"/>), or null for one that is gone by then. Asked for once the
    /// page is complete: a prerender may well replace an image, or its source, while it loads its data.
    /// </param>
    internal static void CarryOverImage(IServiceProvider services, IComponentRenderMode renderMode, Func<string?> getKey)
    {
        var runtime = renderMode switch
        {
            InteractiveServerRenderMode => ServerImage,
            InteractiveWebAssemblyRenderMode => WebAssemblyImage,
            _ => AnyImage
        };

        CarryOver(services)?.PrerenderedImages.Add((runtime, getKey));
    }

    /// <summary>
    /// Whether the interactive image rendering now may be on screen already, as a prerendered one it replaces (see
    /// <see cref="CarryOverImage"/>). It is where the prerender rendered one of the same key that no other image has
    /// taken yet, so an image only the interactive render has takes nothing from the ones around it. It may be where
    /// the state of the page shown now is not known: an enhanced navigation re-creates a component whose parameters it
    /// changes before that state arrives, and in some cases (.NET 10 before 10.0.17) it never does. Asking the browser
    /// about an image that was not on screen costs it a fade at worst, while taking one that is for a new one takes it off the
    /// screen. Any other image - one that appears later, or on a page an interactive router renders - is a new one.
    /// </summary>
    /// <param name="services">The services of the component, which hold the state of the page.</param>
    /// <param name="key">The key of the image (see <see cref="GetImageKey"/>).</param>
    internal static bool IsImageHandOver(IServiceProvider services, string key)
    {
        if (TakeOver(services) is not { } page) return false;

        if (page.ImagesToHandOver.Count > 0 && page.IsOnHandOverPage() && page.ImagesToHandOver.Remove(key)) return true;

        // Rendered from a LocationChanged handler that runs ahead of the one here is what an interactive router does.
        return page.AwaitsState && page.Address == GetAddress(page.Navigation);
    }

    /// <summary>
    /// What an image and the prerendered one it replaces have in common: a hash of its sources, the same in every
    /// process (a string's own hash code is not).
    /// </summary>
    internal static string GetImageKey(params ReadOnlySpan<string?> sources)
    {
        // FNV-1a.
        var hash = 2166136261u;

        foreach (var source in sources)
        {
            foreach (var character in source ?? string.Empty)
            {
                hash = unchecked((hash ^ character) * 16777619u);
            }

            // Between two sources, so one moving into the next is another image.
            hash = unchecked((hash ^ '\n') * 16777619u);
        }

        return hash.ToString("x8", CultureInfo.InvariantCulture);
    }

    // The page as the interactive render has it, with whatever its state holds taken: once per prerendered page that
    // reaches this runtime. An entry left in the state is one the framework refuses the state of the next page for.
    private static PageState? TakeOver(IServiceProvider services)
    {
        if (services.GetService(typeof(PersistentComponentState)) is not PersistentComponentState state) return null;

        if (Pages.TryGetValue(state, out var page) is false)
        {
            page = new PageState { Navigation = services.GetService(typeof(NavigationManager)) as NavigationManager };
            Pages.Add(state, page);

            Start(services, state, page);
        }
        else
        {
            Take(services, state, page);
        }

        return page;
    }

    private static void Start(IServiceProvider services, PersistentComponentState state, PageState page)
    {
        page.Address = GetAddress(page.Navigation);

        var taken = Take(services, state, page);
        var isStarting = true;

        // Taken as it arrives, ahead of the components of the page it belongs to: the framework empties it once the first
        // of them has rendered. The subscriptions live as long as the state does, so they are never disposed on their own.
        _ = state.RegisterOnRestoring(() =>
        {
            // An update without an entry of the library is no answer: a circuit is sent an empty one with every change of
            // its islands, ahead of the state of the page.
            if (isStarting is false)
            {
                Take(services, state, page);
            }
            else if (taken is false)
            {
                // The state of this page has arrived before anything asked for it, and may be emptied by now.
                page.Prerendered = true;
                page.AwaitsState = true;
            }
        }, UpdatesOnly);

        isStarting = false;

        if (page.Navigation is null) return;

        page.Navigation.LocationChanged += (_, _) =>
        {
            page.Address = GetAddress(page.Navigation);

            // What a page left unclaimed (one its interactive render no longer has) is not handed to it on a later visit.
            if (page.IsOnHandOverPage() is false) page.ClearHandOver();

            if (page.IsRouted || page.Prerendered is false) return;

            page.AwaitsState = true;

            _ = FindRouter(services, page);
        };
    }

    // An interactive router renders the pages it navigates to in the browser, so there is no state to wait for: not on
    // this page, nor on any after it, since a router is there for as long as the runtime is.
    private static async Task FindRouter(IServiceProvider services, PageState page)
    {
        if (services.GetService(typeof(IJSRuntime)) is not IJSRuntime js) return;

        try
        {
            if (await js.BitUtilsIsRoutedPage() is false) return;
        }
        catch (JSDisconnectedException) { return; } // the circuit is gone
        catch (JSException) { return; } // not known, so the images are asked about
        catch (OperationCanceledException) { return; } // the interop call timed out or was cancelled
        catch (ObjectDisposedException) { return; } // the app is gone

        page.IsRouted = true;
        page.AwaitsState = false;
    }

    private static bool Take(IServiceProvider services, PersistentComponentState state, PageState page)
    {
        if (TakeValue<bool>(state, StateKey) is false) return false;

        page.Prerendered = true;
        page.SetHandOver(TakeValue<string>(state, PathStateKey),
                         TakeValue<int>(state, ContentsStateKey),
                         TakeValue<string>(state, ImagesStateKey));

        // The state of another page than the one shown: a link was followed before this runtime had started, which then
        // gets the state of the page it was left from, or a router has left a page that never asked for its state. (The
        // address may be another one for the server too: behind a proxy that rewrites it, or on a re-executed error page.)
        if (page.IsOnHandOverPage() is false)
        {
            page.AwaitsState = true;

            _ = FindRouter(services, page);
        }

        return true;
    }

    /// <summary>
    /// The first prerendered component of a state registers the one callback that persists the entries, with an explicit
    /// render mode: the framework infers the mode of a callback registered without one from the component it belongs
    /// to, and this callback belongs to the page, not to a component - it would throw. Auto is accepted by the server
    /// store and the WebAssembly store alike, so the entries reach whichever runtime renders the page next.
    /// </summary>
    private static PageState? CarryOver(IServiceProvider services)
    {
        if (services.GetService(typeof(PersistentComponentState)) is not PersistentComponentState state) return null;

        var page = Pages.GetValue(state, static _ => new PageState());

        if (page.Subscribed) return page;

        page.Subscribed = true;
        page.Navigation = services.GetService(typeof(NavigationManager)) as NavigationManager;

        // The subscription lives as long as the state does - the request's - so it is never disposed on its own.
        _ = state.RegisterOnPersisting(() =>
        {
            Persist(state, page);

            return Task.CompletedTask;
        }, RenderMode.InteractiveAuto);

        return page;
    }

    // Strings and numbers alone, which are read and written without any reflection over a type of the library.
    private static void Persist(PersistentComponentState state, PageState page)
    {
        PersistValue(state, StateKey, true);

        if (GetPath(page.Navigation) is { } path) PersistValue(state, PathStateKey, path);

        if (page.PrerenderedContents > 0) PersistValue(state, ContentsStateKey, page.PrerenderedContents);

        var images = page.PrerenderedImages.Select(image => (image.Runtime, Key: image.GetKey()))
                                           .Where(image => image.Key is not null)
                                           .Select(image => $"{image.Runtime}{image.Key}")
                                           .ToArray();

        if (images.Length > 0) PersistValue(state, ImagesStateKey, string.Join(' ', images));
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026:RequiresUnreferencedCode", Justification = "The persisted values are a bool, an int and strings.")]
    private static void PersistValue<[DynamicallyAccessedMembers(JsonSerialized)] T>(PersistentComponentState state, string key, T value) => state.PersistAsJson(key, value);

    [UnconditionalSuppressMessage("Trimming", "IL2026:RequiresUnreferencedCode", Justification = "The persisted values are a bool, an int and strings.")]
    private static T? TakeValue<[DynamicallyAccessedMembers(JsonSerialized)] T>(PersistentComponentState state, string key) => state.TryTakeFromJson<T>(key, out var value) ? value : default;

    private const DynamicallyAccessedMemberTypes JsonSerialized = DynamicallyAccessedMemberTypes.PublicConstructors |
                                                                  DynamicallyAccessedMemberTypes.PublicFields |
                                                                  DynamicallyAccessedMemberTypes.PublicProperties;

    // The address without its fragment: a jump to an anchor of the same page is still that page.
    private static string? GetAddress(NavigationManager? navigation) => navigation?.Uri.Split('#')[0];

    // The address without its query either, which a page may well change while it starts (its filters, its page number),
    // and unescaped, since the server and the browser do not escape the same characters.
    private static string? GetPath(NavigationManager? navigation) =>
        navigation is null ? null : Uri.UnescapeDataString(new Uri(navigation.Uri).AbsolutePath);

    private sealed class PageState
    {
        // What the prerender has rendered.

        public bool Subscribed { get; set; }

        public int PrerenderedContents { get; set; }

        public List<(char Runtime, Func<string?> GetKey)> PrerenderedImages { get; } = [];


        // What the interactive render replaces.

        public NavigationManager? Navigation { get; set; }

        public bool Prerendered { get; set; }

        public int ContentsToHandOver { get; set; }

        // The keys of the images of the page, each one as often as the prerender rendered it.
        public List<string> ImagesToHandOver { get; private set; } = [];

        // The path of the page the two above were rendered for.
        public string? HandOverPath { get; private set; }

        // The address of the last navigation this runtime was told of.
        public string? Address { get; set; }

        // Whether the page shown now may be a prerendered one whose state has not arrived.
        public bool AwaitsState { get; set; }

        // Whether the app navigates through an interactive router.
        public bool IsRouted { get; set; }

        // Checked as well as cleared on a navigation: a router renders the next page from its own LocationChanged handler,
        // which can run ahead of the one that clears it.
        public bool IsOnHandOverPage() => HandOverPath is null || HandOverPath == GetPath(Navigation);

        public void ClearHandOver()
        {
            ContentsToHandOver = 0;
            ImagesToHandOver.Clear();
        }

        public void SetHandOver(string? path, int contents, string? images)
        {
            // An island is sent the images of the ones of the other runtime as well.
            var otherRuntime = OperatingSystem.IsBrowser() ? ServerImage : WebAssemblyImage;

            AwaitsState = false;
            HandOverPath = path ?? GetPath(Navigation);
            ContentsToHandOver = contents;
            ImagesToHandOver = (images ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries)
                                                       .Where(image => image[0] != otherRuntime)
                                                       .Select(image => image[1..])
                                                       .ToList();
        }
    }
}
