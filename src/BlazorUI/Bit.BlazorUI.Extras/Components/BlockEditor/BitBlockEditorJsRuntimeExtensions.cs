namespace Bit.BlazorUI;

internal static class BitBlockEditorJsRuntimeExtensions
{
    public static ValueTask BitBlockEditorSetup(this IJSRuntime jsRuntime, ElementReference document, DotNetObjectReference<BitBlockEditor>? dotnetObj)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.BlockEditor.setup", document, dotnetObj);
    }

    // Writes the text of every host .NET rewrote, and puts the caret in a block when one is given.
    public static ValueTask BitBlockEditorSync(this IJSRuntime jsRuntime, ElementReference document, string? caretId, int caretOffset)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.BlockEditor.sync", document, caretId, caretOffset);
    }

    public static ValueTask BitBlockEditorFocus(this IJSRuntime jsRuntime, ElementReference document, bool preventScroll)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.BlockEditor.focus", document, preventScroll);
    }

    // The block holding the caret (or the last one that held it), the caret's offset in it, and its text as typed: three
    // strings, so nothing crosses the interop that trimming could take the members off.
    public static ValueTask<string[]?> BitBlockEditorCaret(this IJSRuntime jsRuntime, ElementReference document)
    {
        return jsRuntime.Invoke<string[]?>("BitBlazorUI.BlockEditor.caret", document);
    }

    public static ValueTask BitBlockEditorDispose(this IJSRuntime jsRuntime, ElementReference document)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.BlockEditor.dispose", document);
    }
}
