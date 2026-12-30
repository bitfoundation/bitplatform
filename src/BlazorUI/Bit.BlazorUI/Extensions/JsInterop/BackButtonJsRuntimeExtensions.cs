using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

// Apart from the rest of Utils' calls, which nearly every component reaches: a publish that is not trimmed by ILLink keeps
// the scripts named by every type an app reaches, and this one brings a listener that runs as the page loads.
internal static class BackButtonJsRuntimeExtensions
{
    // Gives an open surface an entry of its own in the browser's history, and calls OnBack when the user goes back over it;
    // see Utils.watchBackButton. surfaceId is the id of an element inside the surface.
    internal static ValueTask BitUtilsWatchBackButton<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] T>(
        this IJSRuntime jsRuntime, string id, DotNetObjectReference<T> dotnetObj, string surfaceId) where T : class
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.watchBackButton", id, dotnetObj, surfaceId);
    }

    internal static ValueTask BitUtilsUnwatchBackButton(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.unwatchBackButton", id);
    }

    // Tells the script that the press it calls OnBack about was heard of; see Utils.acknowledgeBackPress.
    internal static ValueTask BitUtilsAcknowledgeBackPress(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.acknowledgeBackPress", id);
    }

    // Tells the script the app has navigated with a watched surface still open; see Utils.syncBackButton.
    internal static ValueTask BitUtilsSyncBackButton(this IJSRuntime jsRuntime)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.syncBackButton");
    }
}
