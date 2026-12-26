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
        return jsRuntime.Invoke<BitVirtualizeMetrics?>("BitBlazorUI.Virtualize.setup", id, rootElement, horizontal, dynamic, scrollThreshold, scrollerSelector, dotnetObj);
    }

    public static ValueTask BitVirtualizeUpdate(this IJSRuntime jsRuntime, string id, bool horizontal, bool dynamic, double scrollThreshold)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Virtualize.update", id, horizontal, dynamic, scrollThreshold);
    }

    public static ValueTask BitVirtualizeSync(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Virtualize.sync", id);
    }

    public static ValueTask<bool> BitVirtualizeHasFocus(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.Invoke<bool>("BitBlazorUI.Virtualize.hasFocus", id);
    }

    public static ValueTask BitVirtualizeFocusIndex(this IJSRuntime jsRuntime, string id, int index)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Virtualize.focusIndex", id, index);
    }

    public static ValueTask BitVirtualizeReleaseFocus(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Virtualize.releaseFocus", id);
    }

    public static ValueTask BitVirtualizeScrollToOffset(this IJSRuntime jsRuntime, string id, double offset, bool smooth, int seq)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Virtualize.scrollToOffset", id, offset, smooth, seq);
    }

    public static ValueTask BitVirtualizeScrollToEdge(this IJSRuntime jsRuntime, string id, bool end, bool smooth, int seq)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Virtualize.scrollToEdge", id, end, smooth, seq);
    }

    public static ValueTask BitVirtualizeDispose(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Virtualize.dispose", id);
    }
}
