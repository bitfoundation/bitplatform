namespace Bit.BlazorUI;

internal static class BitFileManagerJsRuntimeExtensions
{
    // Takes the keys the list's rows act on from the browser and from the list's own navigation, hands Alt+Left, Alt+Right
    // and Alt+Up to the file manager from anywhere in it but a field, and moves the one tab stop of the toolbar and of the
    // column headers with the arrow keys.
    public static ValueTask BitFileManagerSetup(this IJSRuntime jsRuntime, string id, ElementReference root, DotNetObjectReference<BitFileManager> dotnetObj)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.FileManager.setup", id, root, dotnetObj);
    }

    public static ValueTask BitFileManagerDispose(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.FileManager.dispose", id);
    }
}
