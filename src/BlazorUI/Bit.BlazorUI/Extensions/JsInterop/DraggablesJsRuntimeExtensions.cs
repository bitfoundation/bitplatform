using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

internal static class DraggablesJsRuntimeExtensions
{
    internal static ValueTask BitDraggablesEnable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] T>(
        this IJSRuntime jsRuntime,
        string id,
        DotNetObjectReference<T>? dotnetObj,
        ElementReference element,
        string? selector = null) where T : class
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.Draggables.enable", id, dotnetObj, element, selector);
    }

    internal static ValueTask BitDraggablesReset(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.Draggables.reset", id);
    }

    internal static ValueTask BitDraggablesDisable(this IJSRuntime jsRuntime, string id, bool keepsMove = false, ElementReference? element = null)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.Draggables.disable", id, keepsMove, element);
    }
}
