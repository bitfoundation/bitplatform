namespace Bit.BlazorUI;

internal static class BitDiffViewerJsRuntimeExtensions
{
    // Scrolls each side's text sideways with the scroll bar under it, and a sideways wheel or swipe over the side.
    public static ValueTask BitDiffViewerSetup(this IJSRuntime jsRuntime, string id, ElementReference root)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.DiffViewer.setup", id, root);
    }

    public static ValueTask BitDiffViewerDispose(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.DiffViewer.dispose", id);
    }
}