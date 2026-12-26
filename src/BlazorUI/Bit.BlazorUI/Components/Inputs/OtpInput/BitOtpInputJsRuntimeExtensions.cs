namespace Bit.BlazorUI;

internal static class BitOtpInputJsRuntimeExtensions
{
    internal static ValueTask BitOtpInputSetup(this IJSRuntime jsRuntime, string id, DotNetObjectReference<BitOtpInput> obj, ElementReference root, bool smsAutoFill)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.OtpInput.setup", id, obj, root, smsAutoFill);
    }

    internal static ValueTask BitOtpInputBlur(this IJSRuntime jsRuntime, ElementReference root)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.OtpInput.blur", root);
    }

    internal static ValueTask BitOtpInputFocusAfterArrow(this IJSRuntime jsRuntime, ElementReference input)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.OtpInput.focusAfterArrow", input);
    }

    internal static ValueTask BitOtpInputFocusAfterInput(this IJSRuntime jsRuntime, ElementReference to, ElementReference from)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.OtpInput.focusAfterInput", to, from);
    }

    internal static ValueTask BitOtpInputSubmit(this IJSRuntime jsRuntime, ElementReference root)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.OtpInput.submit", root);
    }

    internal static ValueTask BitOtpInputDispose(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.OtpInput.dispose", id);
    }
}
