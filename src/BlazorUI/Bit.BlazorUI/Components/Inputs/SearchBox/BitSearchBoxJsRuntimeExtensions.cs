namespace Bit.BlazorUI;

internal static class BitSearchBoxJsRuntimeExtensions
{
    internal static ValueTask BitSearchBoxSetupInput(this IJSRuntime jsRuntime, ElementReference input)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.SearchBox.setupInput", input);
    }

    internal static ValueTask BitSearchBoxMoveCursorToEnd(this IJSRuntime jsRuntime, ElementReference input)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.SearchBox.moveCursorToEnd", input);
    }

    internal static ValueTask<bool> BitSearchBoxFillAndSelect(this IJSRuntime jsRuntime, ElementReference input, string value, string term)
    {
        return jsRuntime.InvokeSync<bool>("BitBlazorUI.SearchBox.fillAndSelect", input, value, term);
    }

    internal static ValueTask BitSearchBoxScrollItemIntoView(this IJSRuntime jsRuntime, string containerId, string itemId)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.SearchBox.scrollItemIntoView", containerId, itemId);
    }

    internal static ValueTask BitSearchBoxRegisterShortcut(this IJSRuntime jsRuntime, string inputId, string shortcut)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.SearchBox.registerShortcut", inputId, shortcut);
    }

    internal static ValueTask BitSearchBoxUnregisterShortcut(this IJSRuntime jsRuntime, string inputId)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.SearchBox.unregisterShortcut", inputId);
    }
}
