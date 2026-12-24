namespace Bit.BlazorUI;

internal static class BitBlockEditorJsRuntimeExtensions
{
    public static ValueTask BitBlockEditorSetup(this IJSRuntime jsRuntime, ElementReference document, DotNetObjectReference<BitBlockEditor>? dotnetObj)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.BlockEditor.setup", document, dotnetObj);
    }

    // Writes the text of every host .NET rewrote, and puts the caret in a block when one is given, or the focus on the
    // document ("doc") or the block menu ("menu").
    public static ValueTask BitBlockEditorSync(this IJSRuntime jsRuntime, ElementReference document, string? caretId, int caretOffset, string? focus = null)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.BlockEditor.sync", document, caretId, caretOffset, focus);
    }

    public static ValueTask BitBlockEditorFocus(this IJSRuntime jsRuntime, ElementReference document, bool preventScroll)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.BlockEditor.focus", document, preventScroll);
    }

    // The block holding the caret (or the last one that held it), the caret's offset in it, and its text as typed: three
    // strings, so nothing crosses the interop that trimming could take the members off.
    public static ValueTask<string[]?> BitBlockEditorCaret(this IJSRuntime jsRuntime, ElementReference document)
    {
        return jsRuntime.InvokeSync<string[]?>("BitBlazorUI.BlockEditor.caret", document);
    }

    // Runs a formatting command on the selection of a text host: the one there now, or the last one put back first.
    public static ValueTask BitBlockEditorFormat(this IJSRuntime jsRuntime, ElementReference document, string command, string? value)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.BlockEditor.format", document, command, value);
    }

    // Puts the focus back in the text host that last held a selection, with that selection.
    public static ValueTask BitBlockEditorRestore(this IJSRuntime jsRuntime, ElementReference document)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.BlockEditor.restore", document);
    }

    public static ValueTask BitBlockEditorDispose(this IJSRuntime jsRuntime, ElementReference document)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.BlockEditor.dispose", document);
    }
}
