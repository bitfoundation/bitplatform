using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// Which of the gesture's steps the component wants to hear of through <c>OnStart</c>, <c>OnMove</c> and <c>OnEnd</c>.
/// The script calls none of them otherwise: a step no one listens to is a round trip per pointer move on the server for
/// nothing. <c>OnClose</c> and <c>OnSnap</c>, which act on the surface, are always called.
/// </summary>
[Flags]
internal enum BitSwipeReports
{
    None = 0,
    Start = 1,
    Move = 2,
    End = 4,
}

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
             string scrollContainerId = "",
             BitSwipeReports reports = BitSwipeReports.None) where T : class
    {
        // A caller resolves its placement to one of the six edges a swipe can be set up for first (ToPanelSide),
        // so the fallback is only ever the default edge that resolution would have produced anyway.
        var edge = position.ToEdgeName(fallback: "end");

        // The flags cross as a number: a Native AOT app cannot build the converter of an enum by reflection.
        return js.InvokeVoidSync("BitBlazorUI.Swipes.setup", id, trigger, edge, isRtl, (int)orientationLock, dotnetObj, isResponsive, scrollContainerId, (int)reports);
    }

    internal static ValueTask BitSwipesDispose(this IJSRuntime jsRuntime, string id)
    {
        // Asynchronous, though the script is not: the script releases the reference first, which waits for this to yield, and the component after it.
        return jsRuntime.InvokeVoid("BitBlazorUI.Swipes.dispose", id);
    }
}
