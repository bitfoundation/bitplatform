using Microsoft.AspNetCore.Components.Routing;

namespace Bit.BlazorUI;

/// <summary>
/// The navigation manager as a component reads it wherever it is rendered: one that was never initialized (a component
/// rendered outside a page, such as for an email) throws from every member, the event included.
/// </summary>
internal static class NavigationManagerExtensions
{
    internal static void TryAddLocationChanged(this NavigationManager navigationManager, EventHandler<LocationChangedEventArgs> handler)
    {
        try
        {
            navigationManager.LocationChanged += handler;
        }
        catch (InvalidOperationException) { } // no page, and so no navigation to hear of
    }

    internal static void TryRemoveLocationChanged(this NavigationManager navigationManager, EventHandler<LocationChangedEventArgs> handler)
    {
        try
        {
            navigationManager.LocationChanged -= handler;
        }
        catch (InvalidOperationException) { } // never subscribed (see TryAddLocationChanged)
    }

    /// <summary>
    /// The address of the page, or null where there is none.
    /// </summary>
    internal static string? TryGetUri(this NavigationManager navigationManager)
    {
        try
        {
            return navigationManager.Uri;
        }
        catch (InvalidOperationException) { return null; }
    }
}
