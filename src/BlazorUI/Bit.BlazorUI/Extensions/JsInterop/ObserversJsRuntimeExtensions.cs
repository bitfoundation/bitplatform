using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

internal static class ObserversJsRuntimeExtensions
{
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(ContentRect))]
    internal static ValueTask<string> BitObserversRegisterResize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(
        this IJSRuntime jsRuntime, 
        string id, 
        ElementReference element, 
        DotNetObjectReference<T> obj) where T : class
    {
        return jsRuntime.Invoke<string>("BitBlazorUI.Observers.registerResize", id, element, obj);
    }

    internal static ValueTask BitObserversUnregisterResize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(
        this IJSRuntime jsRuntime,
        string id,
        ElementReference element,
        DotNetObjectReference<T> obj) where T : class
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Observers.unregisterResize", id, element, obj);
    }


    /// <summary>
    /// Observes the element for entering the visible region and calls <c>OnIntersect</c> of the .NET object when it does.
    /// Answers whether the element is observed: false where the browser has no IntersectionObserver, the
    /// <paramref name="rootMargin"/> is refused, or the script could not be loaded (the default of a call that was not made).
    /// </summary>
    internal static ValueTask<bool> BitObserversRegisterIntersection<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(
        this IJSRuntime jsRuntime,
        string id,
        ElementReference element,
        DotNetObjectReference<T> obj,
        string? rootMargin = null) where T : class
    {
        // A list observed against its own sentinel (BitBasicList) is registered with no margin at all, as before.
        return rootMargin is null
            ? jsRuntime.Invoke<bool>("BitBlazorUI.Observers.registerIntersection", id, element, obj)
            : jsRuntime.Invoke<bool>("BitBlazorUI.Observers.registerIntersection", id, element, obj, rootMargin);
    }

    internal static ValueTask BitObserversUnregisterIntersection(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Observers.unregisterIntersection", id);
    }
}
