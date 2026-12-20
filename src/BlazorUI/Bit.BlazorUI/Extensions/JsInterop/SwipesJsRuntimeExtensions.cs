using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

internal static class SwipesJsRuntimeExtensions
{
    internal static ValueTask BitSwipesSetup<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(this IJSRuntime js,
             string id,
             decimal trigger,
             BitPlacement position,
             bool? isRtl,
             BitSwipeOrientation orientationLock,
             DotNetObjectReference<T>? dotnetObj,
             bool isResponsive = true,
             string scrollContainerId = "") where T : class
    {
        // A caller resolves its placement to one of the six edges a swipe can be set up for first (ToPanelSide),
        // so the fallback is only ever the default edge that resolution would have produced anyway.
        var edge = position.ToEdgeName(fallback: "end");

        return js.InvokeVoid("BitBlazorUI.Swipes.setup", id, trigger, edge, isRtl, (int)orientationLock, dotnetObj, isResponsive, scrollContainerId);
    }

    internal static ValueTask BitSwipesDispose(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Swipes.dispose", id);
    }
}
