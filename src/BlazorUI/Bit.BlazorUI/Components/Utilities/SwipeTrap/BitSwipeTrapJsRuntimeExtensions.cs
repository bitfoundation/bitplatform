namespace Bit.BlazorUI;

internal static class BitSwipeTrapJsRuntimeExtensions
{
    internal static ValueTask BitSwipeTrapSetup(this IJSRuntime js,
                                                     string id,
                                                     ElementReference element,
                                                     decimal trigger,
                                                     decimal triggerVelocity,
                                                     decimal threshold,
                                                     int throttle,
                                                     BitSwipeOrientation orientationLock,
                                                     bool touchOnly,
                                                     string? skipSelector,
                                                     bool keyboardTrigger,
                                                     DotNetObjectReference<BitSwipeTrap>? dotnetObjectReference,
                                                     BitSwipeReports reports)
    {
        // The flags cross as a number: a Native AOT app cannot build the converter of an enum by reflection.
        return js.InvokeVoid("BitBlazorUI.SwipeTrap.setup", id, element, trigger, triggerVelocity, threshold, throttle, (int)orientationLock, touchOnly, skipSelector, keyboardTrigger, dotnetObjectReference, (int)reports);
    }

    internal static ValueTask BitSwipeTrapDispose(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.SwipeTrap.dispose", id);
    }
}
