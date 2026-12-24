using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

internal static class BitScrollablePaneJsRuntimeExtensions
{
    // Setup is what wires the callbacks up, so it is what has to keep the type they carry: a trimmed
    // application that never reads the position at a moment of its own choosing would otherwise lose the
    // members of BitScrollOffset with the GetOffset call below, and every OnScroll report would arrive
    // with all six of its measurements deserialized into nothing.
    // Generic in what holds the callbacks rather than tied to BitScrollablePane, because the browser side
    // only ever calls invokeMethodAsync on the reference it is handed: any component that declares the
    // four callback names this engine invokes - OnScroll, OnScrollStart, OnScrollEnd, OnReached - can be
    // driven by it. BitAppShell is the second such component, and it is in another assembly, which is why
    // the constraint is `class` rather than the component base type.
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(BitScrollablePaneOptions))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(BitScrollOffset))]
    internal static ValueTask BitScrollablePaneSetup<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] T>(this IJSRuntime jsRuntime,
                                                        string id,
                                                        ElementReference element,
                                                        DotNetObjectReference<T> dotnetObj,
                                                        BitScrollablePaneOptions options) where T : class
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.ScrollablePane.setup", id, element, dotnetObj, options);
    }

    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(BitScrollablePaneOptions))]
    internal static ValueTask BitScrollablePaneUpdate(this IJSRuntime jsRuntime, string id, BitScrollablePaneOptions options)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.ScrollablePane.update", id, options);
    }

    internal static ValueTask BitScrollablePaneRefresh(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.ScrollablePane.refresh", id);
    }

    internal static ValueTask BitScrollablePaneAutoScroll(this IJSRuntime jsRuntime, string id, bool force)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.ScrollablePane.autoScroll", id, force);
    }

    internal static ValueTask BitScrollablePaneDispose(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.ScrollablePane.dispose", id);
    }



    internal static ValueTask BitScrollablePaneScrollToEnd(this IJSRuntime jsRuntime, ElementReference element, bool smooth)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.ScrollablePane.scrollToEnd", element, smooth);
    }

    internal static ValueTask BitScrollablePaneScrollToStart(this IJSRuntime jsRuntime, ElementReference element, bool smooth)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.ScrollablePane.scrollToStart", element, smooth);
    }

    internal static ValueTask BitScrollablePaneScrollTo(this IJSRuntime jsRuntime, ElementReference element, double? left, double? top, bool smooth)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.ScrollablePane.scrollTo", element, left, top, smooth);
    }

    internal static ValueTask BitScrollablePaneScrollBy(this IJSRuntime jsRuntime, ElementReference element, double x, double y, bool smooth)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.ScrollablePane.scrollBy", element, x, y, smooth);
    }

    internal static ValueTask BitScrollablePaneScrollToElement(this IJSRuntime jsRuntime, ElementReference element, string elementId, double offset, bool smooth, string alignment)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.ScrollablePane.scrollToElement", element, elementId, offset, smooth, alignment);
    }

    internal static ValueTask BitScrollablePaneScrollToTarget(this IJSRuntime jsRuntime, ElementReference element, ElementReference target, double offset, bool smooth, string alignment)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.ScrollablePane.scrollToTarget", element, target, offset, smooth, alignment);
    }

    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(BitScrollOffset))]
    internal static ValueTask<BitScrollOffset?> BitScrollablePaneGetOffset(this IJSRuntime jsRuntime, ElementReference element)
    {
        return jsRuntime.InvokeSync<BitScrollOffset?>("BitBlazorUI.ScrollablePane.getOffset", element);
    }
}
