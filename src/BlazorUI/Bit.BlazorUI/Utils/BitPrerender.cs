using System.Diagnostics.CodeAnalysis;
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

    private const string ContentsStateKey = "BitPrerenderedContents";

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

        if (services.GetService(typeof(PersistentComponentState)) is not PersistentComponentState state) return false;

        return TakeOver(services, state).Prerendered;
    }

    /// <summary>
    /// Has the page carry over that its prerender rendered the content of one more component that keeps it without
    /// asking the browser (BitLazy's content), for <see cref="IsContentHandOver"/> to hand over to the interactive render.
    /// </summary>
    /// <param name="services">The services of the component, which hold the state of the page.</param>
    internal static void CarryOverContent(IServiceProvider services)
    {
        CarryOver(services);

        if (services.GetService(typeof(PersistentComponentState)) is not PersistentComponentState state) return;

        Pages.GetValue(state, static _ => new PageState()).PrerenderedContents++;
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
        if (services.GetService(typeof(PersistentComponentState)) is not PersistentComponentState state) return false;

        var page = TakeOver(services, state);

        if (page.ContentsToHandOver <= 0) return false;

        // Only on the page that was prerendered: a router renders the next page from its own LocationChanged handler,
        // which can run ahead of the one that clears the count, so the address is checked as well.
        if (AddressOf(services) != page.HandOverAddress)
        {
            page.ContentsToHandOver = 0;

            return false;
        }

        page.ContentsToHandOver--;

        return true;
    }

    // Takes the flag a prerender persisted whenever there is one to take - once per prerendered page that reaches this
    // runtime - and remembers both that the app started from a prerender and how many contents the page shown now hands
    // over.
    private static PageState TakeOver(IServiceProvider services, PersistentComponentState state)
    {
        var page = Pages.GetValue(state, static _ => new PageState());

        if (TakePersisted(state) is false) return page;

        page.Prerendered = true;
        page.ContentsToHandOver = TakePersistedContents(state);
        page.HandOverAddress = AddressOf(services);

        if (page.WatchesNavigation is false && services.GetService(typeof(NavigationManager)) is NavigationManager navigation)
        {
            page.WatchesNavigation = true;

            // Scoped like the state, so the handler lives exactly as long as both and is never removed on its own. What
            // a page left unclaimed (a content its interactive render no longer has) is not handed to the next page.
            navigation.LocationChanged += (_, _) => page.ContentsToHandOver = 0;
        }

        return page;
    }

    // The address of the page shown now, without its fragment: a jump to an anchor of the same page is still that page.
    private static string? AddressOf(IServiceProvider services)
    {
        if (services.GetService(typeof(NavigationManager)) is not NavigationManager navigation) return null;

        var uri = navigation.Uri;
        var hash = uri.IndexOf('#', StringComparison.Ordinal);

        return hash < 0 ? uri : uri[..hash];
    }

    /// <summary>
    /// The first prerendered component of a state registers the one callback that persists the flag, with an explicit
    /// render mode: the framework infers the mode of a callback registered without one from the component it belongs
    /// to, and this callback belongs to the page, not to a component - it would throw. Auto is accepted by the server
    /// store and the WebAssembly store alike, so the entry reaches whichever runtime renders the page next.
    /// </summary>
    private static void CarryOver(IServiceProvider services)
    {
        if (services.GetService(typeof(PersistentComponentState)) is not PersistentComponentState state) return;

        var page = Pages.GetValue(state, static _ => new PageState());

        if (page.Subscribed) return;

        page.Subscribed = true;

        // The subscription lives as long as the state does - the request's - so it is never disposed on its own.
        _ = state.RegisterOnPersisting(() =>
        {
            Persist(state);

            return Task.CompletedTask;
        }, RenderMode.InteractiveAuto);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026:RequiresUnreferencedCode", Justification = "The persisted value is a bool.")]
    private static void Persist(PersistentComponentState state)
    {
        state.PersistAsJson(StateKey, true);

        if (Pages.TryGetValue(state, out var page) && page.PrerenderedContents > 0)
        {
            PersistContents(state, page.PrerenderedContents);
        }
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026:RequiresUnreferencedCode", Justification = "The persisted value is an int.")]
    private static void PersistContents(PersistentComponentState state, int count) => state.PersistAsJson(ContentsStateKey, count);

    [UnconditionalSuppressMessage("Trimming", "IL2026:RequiresUnreferencedCode", Justification = "The persisted value is a bool.")]
    private static bool TakePersisted(PersistentComponentState state) => state.TryTakeFromJson<bool>(StateKey, out var value) && value;

    [UnconditionalSuppressMessage("Trimming", "IL2026:RequiresUnreferencedCode", Justification = "The persisted value is an int.")]
    private static int TakePersistedContents(PersistentComponentState state) => state.TryTakeFromJson<int>(ContentsStateKey, out var count) ? count : 0;

    private sealed class PageState
    {
        public bool Subscribed { get; set; }

        public bool Prerendered { get; set; }

        public int PrerenderedContents { get; set; }

        public int ContentsToHandOver { get; set; }

        public string? HandOverAddress { get; set; }

        public bool WatchesNavigation { get; set; }
    }
}
