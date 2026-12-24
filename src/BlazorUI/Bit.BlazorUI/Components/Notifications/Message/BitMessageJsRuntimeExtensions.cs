namespace Bit.BlazorUI;

internal static class BitMessageJsRuntimeExtensions
{
    internal static ValueTask BitMessageObserveOverflow(this IJSRuntime jsRuntime,
                                                        string id,
                                                        ElementReference root,
                                                        DotNetObjectReference<BitMessage> dotnetObj,
                                                        bool reflow)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.Message.observeOverflow", id, root, dotnetObj, reflow);
    }

    internal static ValueTask BitMessageAfterPaint(this IJSRuntime jsRuntime)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Message.afterPaint");
    }

    internal static ValueTask BitMessageDispose(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.Message.dispose", id);
    }
}
