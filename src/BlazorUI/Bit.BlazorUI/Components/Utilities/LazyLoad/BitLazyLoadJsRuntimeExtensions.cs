namespace Bit.BlazorUI;

internal static class BitLazyLoadJsRuntimeExtensions
{
    internal static ValueTask BitLazyLoadForget(this IJSRuntime jsRuntime, string assembly)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.LazyLoad.forget", assembly);
    }
}
