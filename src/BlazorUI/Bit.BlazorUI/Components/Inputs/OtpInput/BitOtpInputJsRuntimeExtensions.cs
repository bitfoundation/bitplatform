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
    /// <param name="clicks">How many clicks on the inputs came before that key, or null to answer it whatever was clicked since.</param>
    /// <returns>Whether keys typed since have overtaken the one answered, or null when the call was not acted on.</returns>
    internal static ValueTask<bool?> BitOtpInputFocusAfterInput(this IJSRuntime jsRuntime, ElementReference to, ElementReference from, int? keys, string? text, int? clicks)
    {
        return jsRuntime.Invoke<bool?>("BitBlazorUI.OtpInput.focusAfterInput", to, from, keys, text, clicks);
    }

    internal static ValueTask BitOtpInputFocusAfterCode(this IJSRuntime jsRuntime, ElementReference to, ElementReference from)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.OtpInput.focusAfterCode", to, from);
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
