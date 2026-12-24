namespace Bit.BlazorUI;

internal static class BitDiffViewerJsRuntimeExtensions
{
    // Scrolls each side's text sideways with the scroll bar under it, and a sideways wheel or touch swipe over the side;
    // hands F7, Shift+F7 and the Enter of a fold to the viewer, and tells it the row the focus moves to; puts the buttons of
    // a change in the tab order while the focus is on their row, and keeps a selection to the side it started in.
    public static ValueTask BitDiffViewerSetup(this IJSRuntime jsRuntime, string id, ElementReference root, DotNetObjectReference<BitDiffViewer> dotnetObj)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.DiffViewer.setup", id, root, dotnetObj);
    }

    // Sets each side's offset to the scroll of its bar, after a render that drew new bars (a change of the View).
    public static ValueTask BitDiffViewerSync(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.DiffViewer.sync", id);
    }

    public static ValueTask BitDiffViewerDispose(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.DiffViewer.dispose", id);
    }
}