namespace Bit.BlazorUI;

internal static class BitInfiniteScrollingJsRuntimeExtensions
{
    public static ValueTask BitInfiniteScrollingSetup<T>(this IJSRuntime jsRuntime,
                                                              string id,
                                                              string? scrollerSelector,
                                                              ElementReference rootElement,
                                                              ElementReference lastElement,
                                                              decimal? threshold,
                                                              string? rootMargin,
                                                              bool horizontal,
                                                              bool autoLoad,
                                                              bool feed,
                                                              string tabStop,
                                                              DotNetObjectReference<BitInfiniteScrolling<T>> dotnetObj)
    {
        // Asynchronous, though the script is not: a reversed list scrolls to its end once the first page, loaded next, is rendered.
        return jsRuntime.InvokeVoid("BitBlazorUI.InfiniteScrolling.setup", id, scrollerSelector, rootElement, lastElement, threshold, rootMargin, horizontal, autoLoad, feed, tabStop, dotnetObj);
    }

    public static ValueTask BitInfiniteScrollingReobserve(this IJSRuntime jsRuntime,
                                                               string id,
                                                               ElementReference lastElement)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.InfiniteScrolling.reobserve", id, lastElement);
    }

    public static ValueTask BitInfiniteScrollingUnobserve(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.InfiniteScrolling.unobserve", id);
    }

    public static ValueTask BitInfiniteScrollingPrepareScroll(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.InfiniteScrolling.prepareScroll", id);
    }

    public static ValueTask BitInfiniteScrollingRestoreScroll(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.InfiniteScrolling.restoreScroll", id);
    }

    public static ValueTask BitInfiniteScrollingScrollTo(this IJSRuntime jsRuntime, string id, bool toEnd, bool smooth)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.InfiniteScrolling.scrollTo", id, toEnd, smooth);
    }

    public static ValueTask BitInfiniteScrollingScrollToOffset(this IJSRuntime jsRuntime, string id, double offset, bool smooth)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.InfiniteScrolling.scrollToOffset", id, offset, smooth);
    }

    public static ValueTask<double> BitInfiniteScrollingGetScrollOffset(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeSync<double>("BitBlazorUI.InfiniteScrolling.getScrollOffset", id);
    }

    public static ValueTask BitInfiniteScrollingFocusItem(this IJSRuntime jsRuntime, string id, int index)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.InfiniteScrolling.focusItem", id, index);
    }

    public static ValueTask BitInfiniteScrollingDispose(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.InfiniteScrolling.dispose", id);
    }
}
