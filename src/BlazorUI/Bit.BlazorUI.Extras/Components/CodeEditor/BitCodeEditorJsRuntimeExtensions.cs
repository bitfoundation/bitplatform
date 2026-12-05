using System.Text;
using System.Text.Json.Nodes;

namespace Bit.BlazorUI;

internal static class BitCodeEditorJsRuntimeExtensions
{
    public static ValueTask BitCodeEditorSetup(this IJSRuntime jsRuntime, ElementReference root, DotNetObjectReference<BitCodeEditor>? dotnetObj, JsonObject options)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.CodeEditor.setup", root, dotnetObj, options);
    }

    public static ValueTask BitCodeEditorUpdate(this IJSRuntime jsRuntime, ElementReference root, JsonObject options)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.CodeEditor.update", root, options);
    }

    // A value set from .NET, with the epoch the edits the script sends from then on build on.
    public static ValueTask BitCodeEditorSetValue(this IJSRuntime jsRuntime, ElementReference root, string? value, int epoch)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.CodeEditor.setValue", root, value, epoch);
    }

    public static ValueTask BitCodeEditorUndo(this IJSRuntime jsRuntime, ElementReference root)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.CodeEditor.undo", root);
    }

    public static ValueTask BitCodeEditorRedo(this IJSRuntime jsRuntime, ElementReference root)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.CodeEditor.redo", root);
    }

    // The whole text, as the UTF-8 bytes of a stream: past the 32 KB one message of a Blazor Server circuit holds, a
    // string result would tear the circuit down.
    public static async ValueTask<string> BitCodeEditorText(this IJSRuntime jsRuntime, ElementReference root)
    {
        var reference = await jsRuntime.InvokeScriptAsync<IJSStreamReference?>("BitBlazorUI.CodeEditor.text", root);

        return await ReadText(reference);
    }

    public static ValueTask BitCodeEditorDispose(this IJSRuntime jsRuntime, ElementReference root)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.CodeEditor.dispose", root);
    }

    public static async ValueTask<string> ReadText(IJSStreamReference? reference)
    {
        if (reference is null) return "";

        await using (reference)
        {
            if (reference.Length == 0) return "";

            await using var stream = await reference.OpenReadStreamAsync(maxAllowedSize: reference.Length);
            using var reader = new StreamReader(stream, Encoding.UTF8);

            return await reader.ReadToEndAsync();
        }
    }
}
