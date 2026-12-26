namespace Bit.BlazorUI;

internal static class BitFileManagerJsRuntimeExtensions
{
    // Takes the keys the list's rows act on from the browser and from the list's own navigation, hands Alt+Left, Alt+Right
    // and Alt+Up to the file manager from anywhere in it but a field, and moves the one tab stop of the toolbar and of the
    // column headers with the arrow keys. Says how wide the room of the panes is, whenever that changes.
    public static ValueTask BitFileManagerSetup(this IJSRuntime jsRuntime, string id, ElementReference root, DotNetObjectReference<BitFileManager> dotnetObj)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.FileManager.setup", id, root, dotnetObj);
    }

    public static ValueTask BitFileManagerDispose(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.FileManager.dispose", id);
    }

    // An address the browser makes of the bytes of a file the details pane previews (an image, a sound, a video handed as a
    // stream), which the pane lets go of once it previews something else.
    public static ValueTask<string?> BitFileManagerObjectUrl(this IJSRuntime jsRuntime, DotNetStreamReference stream, string contentType)
    {
        return jsRuntime.Invoke<string?>("BitBlazorUI.FileManager.objectUrl", stream, contentType);
    }

    // The bytes at an address, read by the browser: a PDF the details pane previews. It throws for an address that cannot be
    // read, or that holds more than the limit; however long it takes, it is waited for.
    public static ValueTask<IJSStreamReference?> BitFileManagerReadUrl(this IJSRuntime jsRuntime, string url, int limit)
    {
        return jsRuntime.Invoke<IJSStreamReference?>("BitBlazorUI.FileManager.readUrl", Timeout.InfiniteTimeSpan, url, limit);
    }

    public static ValueTask BitFileManagerRevokeUrl(this IJSRuntime jsRuntime, string url)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.FileManager.revokeUrl", url);
    }

    // Puts the focus in the field a name is typed in, once it is drawn, with the name selected up to the given end (all of
    // it for a negative one).
    public static ValueTask BitFileManagerEditName(this IJSRuntime jsRuntime, ElementReference root, int end)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.FileManager.editName", root, end);
    }

    // Where a toolbar's button opens a menu (the narrow toolbar's More, or Upload): under the button, at its start.
    public static ValueTask<double[]?> BitFileManagerMenuPoint(this IJSRuntime jsRuntime, ElementReference root, string buttonClass)
    {
        return jsRuntime.InvokeArray("BitBlazorUI.FileManager.menuPoint", value => value.GetDouble(), root, buttonClass);
    }

    // Scrolls the folder the picker's arrow keys are on into view.
    public static ValueTask BitFileManagerRevealOption(this IJSRuntime jsRuntime, string listId)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.FileManager.revealOption", listId);
    }

    // Sends a file a hidden file input holds straight to an upload target, reporting its progress and its end to the file
    // manager (UploadProgress, UploadDone) under the given key. False when the file is no longer there to send.
    public static ValueTask<bool> BitFileManagerSend(this IJSRuntime jsRuntime,
                                                     string id,
                                                     DotNetObjectReference<BitFileManager> dotnetObj,
                                                     int key,
                                                     string inputId,
                                                     string fileId,
                                                     string url,
                                                     string method,
                                                     string[] headers,
                                                     string? formField)
    {
        return jsRuntime.Invoke<bool>("BitBlazorUI.FileManager.send", id, dotnetObj, key, inputId, fileId, url, method, headers, formField);
    }

    // Aborts a file Send sends, which then ends as aborted.
    public static ValueTask BitFileManagerAbortSend(this IJSRuntime jsRuntime, string id, int key)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.FileManager.abortSend", id, key);
    }

    // Has the browser download the file at an address, under a name.
    public static ValueTask BitFileManagerDownload(this IJSRuntime jsRuntime, string url, string fileName, CancellationToken cancellationToken)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.FileManager.download", cancellationToken, url, fileName);
    }

    // Has the browser save the content of a stream as a file, under a name; however long the stream takes is waited for,
    // until the token is canceled.
    public static ValueTask BitFileManagerSave(this IJSRuntime jsRuntime, DotNetStreamReference stream, string fileName, string contentType, CancellationToken cancellationToken)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.FileManager.save", cancellationToken, stream, fileName, contentType);
    }
}
