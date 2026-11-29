using System.Diagnostics;
using System.Globalization;
using Microsoft.AspNetCore.Components.Forms;

namespace Bit.BlazorUI;

// The image block (BL-49 §4, W8-30): the panel that edits an image's props (its address or an upload, its alternative
// text, its caption, its width), and the images a paste or a drop of files brings. An upload goes through the app's
// OnImageUpload, the RichTextEditor's contract, or into the document as a data URL without one.
public partial class BitBlockEditor
{
    private long _maxImageSize = BitRichTextEditor.DefaultMaxImageSize;

    // The image the panel edits, and where the focus goes when it closes: a caret (the panel was opened by a pick of the
    // slash menu), or, with none, the image selected.
    private string? _imageFor;
    private BitBlockCaret? _imageBack;
    private string _imageUrl = "";
    private string _imageAlt = "";
    private string _imageCaption = "";
    private string _imageWidth = "";
    // An uploaded image kept in the document as a data URL, which the address field does not show.
    private string? _imageData;
    private bool _imageInvalid;
    private bool _focusImage;
    private ElementReference _imageInputRef = default!;
    // What went wrong with the last image, shown in the panel while it is open and under the document otherwise.
    private string? _error;
    // The images being read or uploaded.
    private int _uploads;



    /// <summary>
    /// The largest image file, in bytes, the editor takes from an upload, a paste or a drop (10 MB by default). Zero or a
    /// negative value restores the default.
    /// </summary>
    [Parameter]
    public long MaxImageSize
    {
        get => _maxImageSize;
        set => _maxImageSize = value > 0 ? value : BitRichTextEditor.DefaultMaxImageSize;
    }

    /// <summary>
    /// Stores an image file the user uploads, pastes or drops, and returns the address the image block shows it from.
    /// Without one, the image goes into the document itself as a data URL, which makes the document as large as the image.
    /// A null or empty address, or an exception, fails the image, which the editor says.
    /// </summary>
    [Parameter] public Func<BitRichTextEditorImageUpload, Task<string?>>? OnImageUpload { get; set; }



    /// <summary>
    /// Called by the script for each image file pasted into a text or dropped on the document: the block it goes after
    /// (or in place of, when that holds no text), with the text its host holds, and the file. Returns the id of the image
    /// block it made, which the next file goes after, or null when the file was refused.
    /// </summary>
    [JSInvokable("OnImageFile")]
    public async Task<string?> _OnImageFile(string? after, string? html, int offset, string name, string? contentType, long size, IJSStreamReference content)
    {
        // The script's file is released whatever comes of it.
        await using var file = content;

        if (IsDisposing || Editable is false) return null;

        if (after is not null && html is not null) await TakeTextAsync(after, html, offset);

        var src = await ResolveImageAsync(name, contentType, size, async max => await content.OpenReadStreamAsync(max));
        if (src is null || IsDisposing)
        {
            StateHasChanged();
            return null;
        }

        var image = new BitBlock { Type = BitBlockTypes.Image.Name, Props = new Dictionary<string, string> { ["src"] = src } };

        _history.Commit();
        var edit = BitBlockEditing.InsertAtom(_doc.Blocks, _registry, after is not null && Find(after) is not null ? after : null, image);
        _doc = new BitBlockDocument(edit.Blocks);
        ForgetSelection();
        if (edit.Caret is { } caret) _caret = caret;
        _needsSync = true;
        _history.Record(new(_doc, edit.Caret));

        Announce(ActiveStrings.ImageAdded);
        StateHasChanged();
        await PublishAsync();
        return image.Id;
    }

    /// <summary>Called by the script when the focus leaves the image panel for somewhere else, which closes it.</summary>
    [JSInvokable("OnImageDismissed")]
    public Task _OnImageDismissed()
    {
        if (IsDisposing || _imageFor is null) return Task.CompletedTask;

        CloseImagePanel(restoreFocus: false);
        StateHasChanged();
        return Task.CompletedTask;
    }



    // The image the built-in view shows: the type registered as "image" is the built-in one, or an app's with no view.
    private bool IsBuiltInImage(BitBlock block)
        => block.Type == BitBlockTypes.Image.Name && _registry.TryGetValue(block.Type, out var type) && type.Kind == BitBlockKind.Atom && type.View is null;

    // The block the block menu is open on, when that is one image the panel can edit.
    private BitBlock? MenuImage
        => _menuOpen && _anchor == _cursor && _cursor is not null && Find(_cursor) is { } block && IsBuiltInImage(block) ? block : null;

    private bool Uploading => _uploads > 0;

    private string ImageErrorId => $"{_Id}-img-err";

    private string? ImageError => _imageInvalid ? ActiveStrings.ImageInvalid : _error;

    private void OpenImagePanel(string id, BitBlockCaret? back)
    {
        if (Find(id) is not { } block) return;

        ForgetSelection();
        CloseSlash();
        _linkOpen = false;
        // The panel takes the focus; a caret placed now would take it straight back out of it, which closes it. The one
        // an edit was about to place is where the panel goes back to.
        _caret = null;

        var src = block.GetProp("src") ?? "";
        _imageFor = id;
        _imageBack = back;
        _imageData = src.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ? src : null;
        _imageUrl = _imageData is null ? src : "";
        _imageAlt = block.GetProp("alt") ?? "";
        _imageCaption = block.GetProp("caption") ?? "";
        _imageWidth = block.GetProp("width") ?? "";
        _imageInvalid = false;
        _error = null;
        _focusImage = true;
        _needsSync = true;
    }

    // Closes the panel, and puts the focus back where it came from: the caret it was opened for, else the image selected.
    // A panel the focus left on its own leaves it where it went.
    private void CloseImagePanel(bool restoreFocus)
    {
        var id = _imageFor;
        var back = _imageBack;

        _imageFor = null;
        _imageBack = null;
        _imageData = null;
        _imageInvalid = false;
        _error = null;
        _focusImage = false;

        if (restoreFocus is false || id is null) return;

        if (back is { } caret && Find(caret.Id) is not null)
        {
            _caret = caret;
        }
        else if (Find(id) is not null)
        {
            Select(id, id, announce: false, render: false);
        }

        _needsSync = true;
    }

    private void OpenImageFromView(string id)
    {
        if (Editable is false) return;

        OpenImagePanel(id, null);
    }

    private void CancelImage()
    {
        CloseImagePanel(restoreFocus: true);
    }

    private void OnImagePanelKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Escape") CloseImagePanel(restoreFocus: true);
    }

    private async Task OnImageFieldKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Enter") await ApplyImageAsync();
    }

    // Writes the panel into the image as one step of the history, and closes it. An address the image already has is
    // kept as it is, whatever it is (an app's upload may hand back a relative one); a new one has to be a web address.
    private async Task ApplyImageAsync()
    {
        if (Editable is false || _imageFor is not { } id || Find(id) is not { } block) return;

        var url = _imageUrl.Trim();
        var current = block.GetProp("src") ?? "";
        var src = url.Length == 0 && _imageData is not null ? _imageData
                : url.Length > 0 && url == current ? current
                : ImageAddress(url);

        if (src is null)
        {
            _imageInvalid = true;
            return;
        }

        var width = int.TryParse(_imageWidth.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var pixels) && pixels > 0
            ? pixels.ToString(CultureInfo.InvariantCulture)
            : null;

        var changed = block.WithProp("src", src)
                           .WithProp("alt", Text(_imageAlt))
                           .WithProp("caption", Text(_imageCaption))
                           .WithProp("width", width);

        CloseImagePanel(restoreFocus: true);

        if (changed.Equals(block)) return;

        await ChangeImageAsync(changed, ActiveStrings.ImageUpdated);

        static string? Text(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    // An address typed into the panel: a web address of no more than 2048 characters.
    internal static string? ImageAddress(string url)
    {
        if (url.Length is 0 or > 2048) return null;

        return Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? url
            : null;
    }

    // A file picked in the panel goes into the image at once, as a step of its own, and the panel stays open for its
    // alternative text and caption.
    private async Task OnImageFileChosenAsync(InputFileChangeEventArgs e)
    {
        if (Editable is false || _imageFor is not { } id) return;

        var file = e.File;
        var src = await ResolveImageAsync(file.Name, file.ContentType, file.Size, max => Task.FromResult(file.OpenReadStream(max)));
        if (src is null || _imageFor != id || Find(id) is not { } block) return;

        _imageInvalid = false;
        _imageData = src.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ? src : null;
        _imageUrl = _imageData is null ? src : "";

        await ChangeImageAsync(block.WithProp("src", src), ActiveStrings.ImageAdded);
    }

    private async Task ChangeImageAsync(BitBlock image, string announcement)
    {
        _history.Commit();
        _doc = new BitBlockDocument(BitBlockEditing.ReplaceBlock(_doc.Blocks, image));
        _needsSync = true;
        _history.Record(new(_doc, null));

        Announce(announcement);
        StateHasChanged();
        await PublishAsync();
    }

    // Reads an image file and stores it: through the app's OnImageUpload, or as a data URL without one. Returns its
    // address, or null when the file is refused or the upload fails, which sets the error the editor shows.
    private async Task<string?> ResolveImageAsync(string name, string? contentType, long size, Func<long, Task<Stream>> open)
    {
        var s = ActiveStrings;
        _error = null;

        if (size > MaxImageSize)
        {
            _error = string.Format(s.ImageTooLarge, name, BitRichTextEditor.FormatSize(MaxImageSize));
            return null;
        }

        if (BitRichTextEditor.TryNormalizeImageMimeType(contentType, out var mime) is false)
        {
            _error = string.Format(s.ImageUnsupported, name);
            return null;
        }

        _uploads++;
        Announce(string.Format(s.ImageUploading, name));
        StateHasChanged();

        try
        {
            byte[] bytes;
            await using (var stream = await open(MaxImageSize))
            {
                using var buffer = new MemoryStream();
                await stream.CopyToAsync(buffer);
                bytes = buffer.ToArray();
            }

            if (bytes.LongLength > MaxImageSize)
            {
                _error = string.Format(s.ImageTooLarge, name, BitRichTextEditor.FormatSize(MaxImageSize));
                return null;
            }

            if (OnImageUpload is null) return $"data:{mime};base64,{Convert.ToBase64String(bytes)}";

            var url = await OnImageUpload(new BitRichTextEditorImageUpload(name, mime, bytes));
            if (string.IsNullOrWhiteSpace(url))
            {
                _error = string.Format(s.ImageUploadFailed, name);
                return null;
            }

            return url.Trim();
        }
        catch (Exception ex) when (ex is not JSDisconnectedException)
        {
            // What went wrong stays out of the page; the log keeps it, in Release builds too.
            Trace.TraceError($"BitBlockEditor could not take the image \"{name}\": {ex}");
            _error = string.Format(s.ImageUploadFailed, name);
            return null;
        }
        finally
        {
            _uploads--;
        }
    }

    private async Task FocusImagePanelAsync()
    {
        if (_focusImage is false || _imageFor is null) return;

        _focusImage = false;
        try
        {
            await _imageInputRef.FocusAsync();
        }
        catch (JSDisconnectedException) { } // the circuit dropped; nothing to focus
    }
}
