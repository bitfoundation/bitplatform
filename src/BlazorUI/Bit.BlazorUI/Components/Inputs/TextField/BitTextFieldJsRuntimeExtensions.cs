namespace Bit.BlazorUI;

internal static class BitTextFieldJsRuntimeExtensions
{
    internal static ValueTask BitTextFieldSetupMultilineInput(this IJSRuntime jsRuntime, string id, ElementReference input, bool autoHeight, bool preventEnter, int? maxRows)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.TextField.setupMultilineInput", id, input, autoHeight, preventEnter, maxRows);
    }

    internal static ValueTask BitTextFieldAdjustHeight(this IJSRuntime jsRuntime, string id, ElementReference input, int? maxRows)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.TextField.adjustHeight", id, input, maxRows);
    }

    internal static ValueTask BitTextFieldSetupComposition(this IJSRuntime jsRuntime, string id, ElementReference input)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.TextField.setupComposition", id, input);
    }

    internal static ValueTask BitTextFieldSetupChromeFocus(this IJSRuntime jsRuntime, string id, ElementReference root)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.TextField.setupChromeFocus", id, root);
    }

    internal static ValueTask BitTextFieldSetupGhostText(this IJSRuntime jsRuntime, string id, ElementReference input, DotNetObjectReference<BitTextField> dotnetObj)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.TextField.setupGhostText", id, input, dotnetObj);
    }

    internal static ValueTask BitTextFieldSetGhostText(this IJSRuntime jsRuntime, string id, string ghostText)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.TextField.setGhostText", id, ghostText);
    }

    internal static ValueTask BitTextFieldSetSelectionRange(this IJSRuntime jsRuntime, ElementReference input, int? start, int? end)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.TextField.setSelectionRange", input, start, end);
    }

    internal static ValueTask BitTextFieldSetMaskedValue(this IJSRuntime jsRuntime, ElementReference input, string value, string expected, string mask)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.TextField.setMaskedValue", input, value, expected, mask);
    }

    internal static ValueTask BitTextFieldSetupMaskedChange(this IJSRuntime jsRuntime, string id, ElementReference input)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.TextField.setupMaskedChange", id, input);
    }

    internal static ValueTask BitTextFieldDisposeFeature(this IJSRuntime jsRuntime, string id, string feature)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.TextField.disposeFeature", id, feature);
    }

    internal static ValueTask BitTextFieldDispose(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.TextField.dispose", id);
    }
}
