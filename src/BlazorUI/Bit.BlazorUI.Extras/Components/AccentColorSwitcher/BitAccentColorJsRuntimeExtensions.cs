using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

internal static class BitAccentColorJsRuntimeExtensions
{
    public static ValueTask<string?> BitAccentColorGetPersisted(this IJSRuntime jsRuntime, BitAccentColorPersistence persistence)
    {
        return jsRuntime.Invoke<string?>("BitBlazorUI.AccentColor.getPersisted", (int)persistence);
    }

    public static ValueTask<string?> BitAccentColorGetRootAttribute(this IJSRuntime jsRuntime, string name)
    {
        return jsRuntime.Invoke<string?>("BitBlazorUI.AccentColor.getRootAttribute", name);
    }

    public static ValueTask BitAccentColorRegisterDotNetNotifier<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] T>(this IJSRuntime jsRuntime, DotNetObjectReference<T> notifier) where T : class
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.AccentColor.registerDotNetNotifier", notifier);
    }

    public static ValueTask BitAccentColorApply(this IJSRuntime jsRuntime, string token, string? css, string? version, bool setAttribute, BitAccentColorPersistence persistence)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.AccentColor.apply", token, css, version, setAttribute, (int)persistence);
    }

    public static ValueTask BitAccentColorClear(this IJSRuntime jsRuntime)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.AccentColor.clear");
    }
}
