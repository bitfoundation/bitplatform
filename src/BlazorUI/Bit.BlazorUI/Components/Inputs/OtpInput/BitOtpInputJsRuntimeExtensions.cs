namespace Bit.BlazorUI;

internal static class BitOtpInputJsRuntimeExtensions
{
    internal static ValueTask BitOtpInputSetup(this IJSRuntime jsRuntime, string id, DotNetObjectReference<BitOtpInput> obj, ElementReference root, bool smsAutoFill)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.OtpInput.setup", id, obj, root, smsAutoFill);
    }

    internal static ValueTask BitOtpInputBlur(this IJSRuntime jsRuntime, ElementReference root)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.OtpInput.blur", root);
    }

    internal static ValueTask BitOtpInputFocusAfterArrow(this IJSRuntime jsRuntime, ElementReference input)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.OtpInput.focusAfterArrow", input);
    }

    internal static ValueTask BitOtpInputAnswerInput(this IJSRuntime jsRuntime, ElementReference input)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.OtpInput.answerInput", input);
    }

    /// <param name="keys">How many keys the input had been typed by the one answered, or null to answer it regardless.</param>
    /// <param name="text">What the input shows after that key, written only along with <paramref name="keys"/>.</param>
    /// <returns>Whether keys typed since have overtaken the one answered.</returns>
    internal static ValueTask<bool> BitOtpInputFocusAfterInput(this IJSRuntime jsRuntime, ElementReference to, ElementReference from, int? keys, string? text)
    {
        return jsRuntime.Invoke<bool>("BitBlazorUI.OtpInput.focusAfterInput", to, from, keys, text);
    }

    internal static ValueTask BitOtpInputSubmit(this IJSRuntime jsRuntime, ElementReference root)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.OtpInput.submit", root);
    }

    internal static ValueTask BitOtpInputDispose(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.OtpInput.dispose", id);
    }
}
