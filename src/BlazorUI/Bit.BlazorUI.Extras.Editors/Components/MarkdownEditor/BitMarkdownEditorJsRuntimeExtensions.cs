using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

internal static class BitMarkdownEditorJsRuntimeExtensions
{
    // System.Text.Json reads the config's getters by reflection, which the trimmer cannot see: they survive today only
    // because other code reads them too, and a getter nothing else reads would reach the editor missing in trimmed
    // (release) builds.
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(BitMarkdownEditorConfig))]
    public static ValueTask BitMarkdownEditorInit(this IJSRuntime jsRuntime,
                                                       string id,
                                                       ElementReference textArea,
                                                       ElementReference root,
                                                       DotNetObjectReference<BitMarkdownEditor>? dotnetObj,
                                                       string? defaultValue,
                                                       BitMarkdownEditorConfig config)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.MarkdownEditor.init", id, textArea, root, dotnetObj, defaultValue, config);
    }

    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(BitMarkdownEditorConfig))]
    public static ValueTask BitMarkdownEditorSetConfig(this IJSRuntime jsRuntime, string id, BitMarkdownEditorConfig config)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.MarkdownEditor.setConfig", id, config);
    }

    public static ValueTask<string> BitMarkdownEditorGetValue(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.Invoke<string>("BitBlazorUI.MarkdownEditor.getValue", id);
    }

    public static ValueTask BitMarkdownEditorSetValue(this IJSRuntime jsRuntime, string id, string? value)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.MarkdownEditor.setValue", id, value);
    }

    public static ValueTask BitMarkdownEditorReportValue(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.MarkdownEditor.reportValue", id);
    }

    public static ValueTask BitMarkdownEditorRun(this IJSRuntime jsRuntime, string id, string command)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.MarkdownEditor.run", id, command);
    }

    public static ValueTask BitMarkdownEditorInsert(this IJSRuntime jsRuntime, string id, string text)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.MarkdownEditor.insert", id, text);
    }

    public static ValueTask<int> BitMarkdownEditorReplaceAll(this IJSRuntime jsRuntime, string id, string search, string replacement, bool all, bool matchCase)
    {
        return jsRuntime.Invoke<int>("BitBlazorUI.MarkdownEditor.replaceAll", id, search, replacement, all, matchCase);
    }

    public static ValueTask<BitMarkdownEditorFindResult> BitMarkdownEditorFind(this IJSRuntime jsRuntime, string id, string search, bool matchCase, bool backwards, bool focusEditor)
    {
        return jsRuntime.InvokeJson("BitBlazorUI.MarkdownEditor.find", BitMarkdownEditorJsonContext.Default.BitMarkdownEditorFindResult, id, search, matchCase, backwards, focusEditor);
    }

    public static ValueTask<BitMarkdownEditorFindResult> BitMarkdownEditorReplaceOne(this IJSRuntime jsRuntime, string id, string search, string replacement, bool matchCase, bool focusEditor)
    {
        return jsRuntime.InvokeJson("BitBlazorUI.MarkdownEditor.replaceOne", BitMarkdownEditorJsonContext.Default.BitMarkdownEditorFindResult, id, search, replacement, matchCase, focusEditor);
    }

    public static ValueTask<BitMarkdownEditorSelection> BitMarkdownEditorGetSelection(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeJson("BitBlazorUI.MarkdownEditor.getSelection", BitMarkdownEditorJsonContext.Default.BitMarkdownEditorSelection, id);
    }

    public static ValueTask BitMarkdownEditorSetSelection(this IJSRuntime jsRuntime, string id, int start, int end)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.MarkdownEditor.setSelection", id, start, end);
    }

    public static ValueTask BitMarkdownEditorClearDraft(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.MarkdownEditor.clearDraft", id);
    }

    public static ValueTask BitMarkdownEditorUndo(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.MarkdownEditor.undo", id);
    }

    public static ValueTask BitMarkdownEditorRedo(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.MarkdownEditor.redo", id);
    }

    public static ValueTask BitMarkdownEditorFocus(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.MarkdownEditor.focus", id);
    }

    public static ValueTask BitMarkdownEditorBlur(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.MarkdownEditor.blur", id);
    }

    public static ValueTask BitMarkdownEditorSyncFocus(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.MarkdownEditor.syncFocus", id);
    }

    public static ValueTask BitMarkdownEditorRestoreFocus(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.MarkdownEditor.restoreFocus", id);
    }

    public static ValueTask BitMarkdownEditorDispose(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.MarkdownEditor.dispose", id);
    }
}
