namespace Bit.BlazorUI;

internal static class BitVirtualizeJsRuntimeExtensions
{
    public static ValueTask<BitVirtualizeMetrics?> BitVirtualizeSetup<T>(this IJSRuntime jsRuntime,
                                                                              string id,
                                                                              ElementReference rootElement,
                                                                              bool horizontal,
                                                                              bool dynamic,
                                                                              double scrollThreshold,
                                                                              string? scrollerSelector,
                                                                              DotNetObjectReference<BitVirtualize<T>> dotnetObj)
    {
        // Asynchronous, though the script is not: the initial scroll needs the size the first load, made next, is rendered at.
        return jsRuntime.Invoke<BitVirtualizeMetrics?>("BitBlazorUI.Virtualize.setup", id, rootElement, horizontal, dynamic, scrollThreshold, scrollerSelector, dotnetObj);
    }

    public static ValueTask BitVirtualizeUpdate(this IJSRuntime jsRuntime, string id, bool horizontal, bool dynamic, double scrollThreshold)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.Virtualize.update", id, horizontal, dynamic, scrollThreshold);
    }

    public static ValueTask BitVirtualizeSync(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.Virtualize.sync", id);
    }

    public static ValueTask<bool> BitVirtualizeHasFocus(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeSync<bool>("BitBlazorUI.Virtualize.hasFocus", id);
    }

    public static ValueTask BitVirtualizeFocusIndex(this IJSRuntime jsRuntime, string id, int index)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Virtualize.focusIndex", id, index);
    }

    public static ValueTask BitVirtualizeScrollToOffset(this IJSRuntime jsRuntime, string id, double offset, bool smooth, int seq)
    {
        // Asynchronous, though the script is not: the item focused next is drawn by the render the scroll asks for.
        return jsRuntime.InvokeVoid("BitBlazorUI.Virtualize.scrollToOffset", id, offset, smooth, seq);
    }

    public static ValueTask BitVirtualizeScrollToEdge(this IJSRuntime jsRuntime, string id, bool end, bool smooth, int seq)
    {
        // Asynchronous, though the script is not: the end is scrolled to again once the count loaded next is rendered.
        return jsRuntime.InvokeVoid("BitBlazorUI.Virtualize.scrollToEdge", id, end, smooth, seq);
    }

    public static ValueTask BitVirtualizeDispose(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.Virtualize.dispose", id);
    }
}
