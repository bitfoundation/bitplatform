using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

internal static class BitPivotJsRuntimeExtensions
{
    internal static ValueTask BitPivotSetup<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(
        this IJSRuntime jsRuntime,
        string id,
        ElementReference header,
        ElementReference? moreButton,
        bool isMenu,
        bool isSlide,
        bool isReorderable,
        // The direction the pivot's Dir names, or null when it leaves it to the page or the content: the header
        // then reads the one it is laid out in whenever it needs it.
        bool? isRtl,
        bool isVertical,
        DotNetObjectReference<T> dotnetObj) where T : class
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Pivot.setup", id, header, moreButton, isMenu, isSlide, isReorderable, isRtl, isVertical, dotnetObj);
    }

    internal static ValueTask<int[]?> BitPivotRefresh(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeArray("BitBlazorUI.Pivot.refresh", index => index.GetInt32(), id);
    }

    internal static ValueTask BitPivotSetupKeys(this IJSRuntime jsRuntime, string headerId, string[] keys)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.Pivot.setupKeys", headerId, keys);
    }

    internal static ValueTask BitPivotDisposeKeys(this IJSRuntime jsRuntime, string headerId)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.Pivot.disposeKeys", headerId);
    }

    internal static ValueTask BitPivotSlide(this IJSRuntime jsRuntime, string id, bool forward)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.Pivot.slide", id, forward);
    }

    internal static ValueTask<string[]?> BitPivotGetItemsOrder(this IJSRuntime jsRuntime, ElementReference header)
    {
        return jsRuntime.InvokeSync<string[]?>("BitBlazorUI.Pivot.getItemsOrder", header);
    }

    internal static ValueTask BitPivotScrollToItem(this IJSRuntime jsRuntime, ElementReference element)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.Pivot.scrollToItem", element);
    }

    internal static ValueTask BitPivotDispose(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.Pivot.dispose", id);
    }
}
