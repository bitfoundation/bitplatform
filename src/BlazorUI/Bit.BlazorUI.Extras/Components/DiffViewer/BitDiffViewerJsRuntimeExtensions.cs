namespace Bit.BlazorUI;

internal static class BitDiffViewerJsRuntimeExtensions
{
    // Scrolls each side's text sideways with the scroll bar under it, and a sideways wheel or touch swipe over the side.
    public static ValueTask BitDiffViewerSetup(this IJSRuntime jsRuntime, string id, ElementReference root)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.DiffViewer.setup", id, root);
    }

    // Sets each side's offset to the scroll of its bar, after a render that drew new bars (a change of the View).
    public static ValueTask BitDiffViewerSync(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.DiffViewer.sync", id);
    }

    public static ValueTask BitDiffViewerDispose(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.DiffViewer.dispose", id);
    }
}