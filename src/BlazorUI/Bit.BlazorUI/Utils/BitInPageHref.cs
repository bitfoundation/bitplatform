using Microsoft.AspNetCore.Components.Routing;

namespace Bit.BlazorUI;

/// <summary>
/// Writes the in-page hrefs (<c>#section</c>) of a component with the page they are on in front of them.
/// </summary>
/// <remarks>
/// The browser resolves a fragment alone against the base element rather than against the page, so followed as it is, or
/// copied, or opened in a new tab, <c>#section</c> is a link to the home page. A component makes one of these with the
/// first in-page href it renders and disposes it along with itself: it listens to the navigation, since the href of a link
/// that stays on the screen through one (in a layout, a footer) has to follow the page.
/// </remarks>
/// <param name="navigationManager">Null in a host without a router, where there is no page to name.</param>
/// <param name="refresh">Renders the component again, called on whichever thread the navigation is raised on.</param>
internal sealed class BitInPageHref(NavigationManager? navigationManager, Action refresh) : IDisposable
{
    // The page the hrefs were last refreshed for, null until the first one is resolved.
    private string? _page;
    private bool _disposed;



    /// <summary>
    /// For the components that need the navigation manager for nothing else: it is resolved through the provider, so they
    /// keep working in a host that has none.
    /// </summary>
    internal BitInPageHref(IServiceProvider? serviceProvider, Action refresh)
        : this(serviceProvider?.GetService(typeof(NavigationManager)) as NavigationManager, refresh) { }



    /// <summary>
    /// Whether the href is a fragment alone.
    /// </summary>
    internal static bool IsInPage(string? href) => href is ['#', ..];

    /// <summary>
    /// The href to render for an in-page one: the page, relative to the base address, followed by the fragment. It stays the
    /// fragment alone on the base address, where that already leads, and where there is no page, such as in an email.
    /// </summary>
    internal string Resolve(string href)
    {
        if (navigationManager is null || TryGetPage(navigationManager, out var page) is false) return href;

        if (_page is null && _disposed is false)
        {
            _page = page;
            navigationManager.LocationChanged += OnLocationChanged;
        }

        return Resolve(page, href);
    }

    /// <summary>
    /// The address an href leads to where it is followed at once rather than rendered: an in-page one as it is rendered,
    /// any other one as it is.
    /// </summary>
    internal static string Resolve(NavigationManager navigationManager, string href)
        => IsInPage(href) && TryGetPage(navigationManager, out var page) ? Resolve(page, href) : href;

    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;

        if (_page is not null)
        {
            navigationManager!.LocationChanged -= OnLocationChanged;
        }
    }



    private void OnLocationChanged(object? sender, LocationChangedEventArgs args)
    {
        // A navigation inside the page changes the fragment alone, which none of the hrefs carries.
        if (_disposed || TryGetPage(navigationManager!, out var page) is false || page == _page) return;

        _page = page;

        refresh();
    }

    // The dot keeps the address on this site, also for a path like "//host".
    private static string Resolve(string page, string href) => page is "/" ? href : $".{page}{href}";

    private static bool TryGetPage(NavigationManager navigationManager, out string page)
    {
        var hasPage = navigationManager.TryGetUri() is not null;

        page = hasPage ? BitNavUrlMatcher.RemoveFragment(BitNavUrlMatcher.GetCurrentUrl(navigationManager).Url) : string.Empty;

        return hasPage;
    }
}
