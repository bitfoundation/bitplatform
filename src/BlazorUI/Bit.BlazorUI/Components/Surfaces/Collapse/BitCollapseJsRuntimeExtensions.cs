namespace Bit.BlazorUI;

internal static class BitCollapseJsRuntimeExtensions
{
    internal static ValueTask<double?> BitCollapseGetRemainingTransitionTime(this IJSRuntime jsRuntime, ElementReference root, double elapsed)
    {
        return jsRuntime.InvokeSync<double?>("BitBlazorUI.Collapse.getRemainingTransitionTime", root, elapsed);
    }
}
