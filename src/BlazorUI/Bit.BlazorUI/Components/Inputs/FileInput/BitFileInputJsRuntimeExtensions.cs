using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// Provides JavaScript interop extension methods for the <see cref="BitFileInput"/> component.
/// </summary>
internal static class BitFileInputJsRuntimeExtensions
{
    /// <summary>
    /// Initializes the file input on the JavaScript side, registers selected files, and returns their metadata.
    /// </summary>
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(BitFileInputInfo))]
    internal static ValueTask<BitFileInputInfo[]> BitFileInputSetup(this IJSRuntime jsRuntime,
                                                                    string id,
                                                                    ElementReference element,
                                                                    bool append,
                                                                    bool showPreview,
                                                                    bool readImageDimensions)
    {
        return jsRuntime.Invoke<BitFileInputInfo[]>("BitBlazorUI.FileInput.setup",
                                                    id, element, append, showPreview, readImageDimensions);
    }

    /// <summary>
    /// Sets up drag-and-drop and paste event handlers on the drop zone element to forward files to the input element,
    /// toggling the provided CSS class and inline style on the drop zone while files are being dragged over it.
    /// </summary>
    internal static ValueTask<IJSObjectReference> BitFileInputSetupDragDrop(this IJSRuntime jsRuntime,
                                                                            ElementReference dragDropZoneElement,
                                                                            ElementReference inputFileElement,
                                                                            string dragClass,
                                                                            string? dragStyle,
                                                                            bool allowDrop,
                                                                            bool allowPaste,
                                                                            bool expandDirectories,
                                                                            string? dropZoneSelector)
    {
        return jsRuntime.InvokeSync<IJSObjectReference>("BitBlazorUI.FileInput.setupDragDrop",
                                                    dragDropZoneElement, inputFileElement, dragClass, dragStyle,
                                                    allowDrop, allowPaste, expandDirectories, dropZoneSelector);
    }

    /// <summary>
    /// Removes the stored reference of a specific file from the JavaScript side and revokes its preview object URL.
    /// </summary>
    internal static ValueTask BitFileInputRemoveFile(this IJSRuntime jsRuntime, string id, string fileId)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.FileInput.removeFile", id, fileId);
    }

    /// <summary>
    /// Programmatically triggers a click on the file input element to open the file browser dialog, resetting the
    /// component's files (as <see cref="BitFileInputReset"/> does) first when a <paramref name="resetId"/> is given.
    /// </summary>
    internal static ValueTask BitFileInputBrowse(this IJSRuntime jsRuntime, ElementReference inputFileElement, string? resetId = null)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.FileInput.browse", inputFileElement, resetId);
    }

    /// <summary>
    /// Removes all stored file references for the given component from the JavaScript side.
    /// </summary>
    internal static ValueTask BitFileInputClear(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.FileInput.clear", id);
    }

    /// <summary>
    /// Clears all stored file references and resets the file input element's value.
    /// </summary>
    internal static ValueTask BitFileInputReset(this IJSRuntime jsRuntime, string id, ElementReference inputFileElement)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.FileInput.reset", id, inputFileElement);
    }

    /// <summary>
    /// Hands back a stream reference over a specific file of the JavaScript file store, which the runtime reads
    /// in chunks straight off the disk instead of materializing the whole file on either side.
    /// </summary>
    internal static ValueTask<IJSStreamReference> BitFileInputOpenReadStream(this IJSRuntime jsRuntime, string id, string fileId)
    {
        return jsRuntime.Invoke<IJSStreamReference>("BitBlazorUI.FileInput.openReadStream", id, fileId);
    }

    /// <summary>
    /// Reads the content of a specific file from the JavaScript file store and returns it as a byte array.
    /// </summary>
    internal static ValueTask<byte[]> BitFileInputReadContent(this IJSRuntime jsRuntime,
                                                              string id,
                                                              string fileId,
                                                              CancellationToken cancellationToken)
    {
        // the token overload replaces the runtime's default timeout with the token, so a call that was
        // handed no token keeps the timeout it has always had.
        return cancellationToken.CanBeCanceled
                ? jsRuntime.Invoke<byte[]>("BitBlazorUI.FileInput.readContent", cancellationToken, id, fileId)
                : jsRuntime.Invoke<byte[]>("BitBlazorUI.FileInput.readContent", id, fileId);
    }
}
