namespace Bit.BlazorUI;

internal static class BitTimePickerJsRuntimeExtensions
{
    internal static ValueTask<string> BitTimePickerSetup(this IJSRuntime js, ElementReference callout, ElementReference? input, DotNetObjectReference<BitTimePicker> dotnetObj)
    {
        return js.InvokeSync<string>("BitBlazorUI.TimePicker.setup", callout, input, dotnetObj);
    }

    internal static ValueTask BitTimePickerDispose(this IJSRuntime js, string? abortControllerId)
    {
        return js.InvokeVoidSync("BitBlazorUI.TimePicker.dispose", abortControllerId);
    }
}
