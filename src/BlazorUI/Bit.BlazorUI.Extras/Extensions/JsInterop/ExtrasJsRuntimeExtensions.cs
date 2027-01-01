namespace Bit.BlazorUI;

internal static class ExtrasJsRuntimeExtensions
{
    internal static ValueTask BitExtrasApplyRootClasses(this IJSRuntime jsRuntime, List<string> cssClasses, Dictionary<string, string> cssVariables)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Extras.applyRootClasses", cssClasses, cssVariables);
    }

    internal static ValueTask BitExtrasCopyToClipboard(this IJSRuntime jsRuntime, string text)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Extras.copyToClipboard", text);
    }

    internal static ValueTask BitExtrasGoToTop(this IJSRuntime jsRuntime, ElementReference element, BitScrollBehavior? behavior = null)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Extras.goToTop", element, behavior?.ToString().ToLowerInvariant());
    }

    internal static ValueTask BitExtrasGoToBottom(this IJSRuntime jsRuntime, ElementReference element, BitScrollBehavior? behavior = null)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Extras.goToBottom", element, behavior?.ToString().ToLowerInvariant());
    }

    internal static ValueTask BitExtrasScrollTo(this IJSRuntime jsRuntime, ElementReference element, double? left, double? top, BitScrollBehavior? behavior = null)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Extras.scrollTo", element, left, top, behavior?.ToString().ToLowerInvariant());
    }

    internal static ValueTask BitExtrasScrollBy(this IJSRuntime jsRuntime, ElementReference element, double x, double y, BitScrollBehavior? behavior = null)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Extras.scrollBy", element, x, y, behavior?.ToString().ToLowerInvariant());
    }

    public static ValueTask BitExtrasInitScripts(this IJSRuntime jsRuntime, IEnumerable<string> scripts, bool isModule = false)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Extras.initScripts", scripts, isModule);
    }

    public static ValueTask BitExtrasInitStylesheets(this IJSRuntime jsRuntime, IEnumerable<string> stylesheets)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Extras.initStylesheets", stylesheets);
    }

    internal static ValueTask BitExtrasSetPreventKeys(this IJSRuntime jsRuntime, ElementReference element, string[] keys)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Extras.setPreventKeys", element, keys);
    }

    internal static ValueTask BitExtrasSetPreventKeys(this IJSRuntime jsRuntime, ElementReference element, string[] keys, string targetSelector, string scopeSelector)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Extras.setPreventKeys", element, keys, targetSelector, scopeSelector);
    }

    internal static ValueTask<int[]?> BitExtrasGetElementsOrder(this IJSRuntime jsRuntime, ElementReference[] elements)
    {
        return jsRuntime.InvokeArray("BitBlazorUI.Extras.getElementsOrder", index => index.GetInt32(), elements.ToJsList());
    }

    internal static ValueTask BitExtrasScrollIntoView(this IJSRuntime jsRuntime, ElementReference element)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Extras.scrollIntoView", element);
    }

    internal static ValueTask BitExtrasKeepInPlace(this IJSRuntime jsRuntime, ElementReference element)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Extras.keepInPlace", element);
    }

    internal static ValueTask BitExtrasDisposePreventKeys(this IJSRuntime jsRuntime, ElementReference element)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Extras.disposePreventKeys", element);
    }

    internal static ValueTask BitExtrasSetInputValue(this IJSRuntime jsRuntime, ElementReference element, string? value, string? expected)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Extras.setInputValue", element, value, expected);
    }

    internal static ValueTask BitExtrasTypeInto(this IJSRuntime jsRuntime, ElementReference element, string text)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Extras.typeInto", element, text);
    }

    internal static ValueTask BitExtrasAfterPaint(this IJSRuntime jsRuntime)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Extras.afterPaint");
    }

    internal static ValueTask BitExtrasScrollOptionIntoView(this IJSRuntime jsRuntime, string optionId)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Extras.scrollOptionIntoView", optionId);
    }

    internal static ValueTask<string?> BitExtrasGetTimeZone(this IJSRuntime jsRuntime)
    {
        return jsRuntime.Invoke<string?>("BitBlazorUI.Extras.getTimeZone");
    }

    internal static ValueTask<double[]?> BitExtrasGetContextMenuPoint(this IJSRuntime jsRuntime, ElementReference root)
    {
        return jsRuntime.InvokeArray("BitBlazorUI.Extras.getContextMenuPoint", value => value.GetDouble(), root);
    }
}
