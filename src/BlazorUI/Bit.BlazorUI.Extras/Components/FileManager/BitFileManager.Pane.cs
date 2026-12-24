using System.Globalization;
using System.Text;

namespace Bit.BlazorUI;

// The details pane (BL-56 §5): the preview and the properties of the current item, or a summary of a selection; and the
// handles that resize it and the folder tree.
public partial class BitFileManager
{
    // The most of a text or code file the pane reads to preview it, and of an image, a PDF, a sound or a video handed as a
    // stream: a larger one shows the icon of its kind.
    internal const int MaxPreviewTextBytes = 256 * 1024;
    internal const int MaxPreviewBytes = 16 * 1024 * 1024;

    // How long an item stays current before it is read for its preview: the arrow keys held down read none of the items
    // they pass.
    private const int PreviewDelayMilliseconds = 150;

    // The widths of the tree and of the pane, in pixels: what they start at, how narrow and how wide the handles take them,
    // and how far an arrow key moves a handle (four times as far with Shift).
    internal const double TreeMinWidth = 128;
    internal const double TreeMaxWidth = 480;
    internal const double DetailsMinWidth = 192;
    internal const double DetailsMaxWidth = 640;
    private const double SplitterStep = 16;

    private double _treeWidth = 224;
    private double _detailsWidth = 288;

    // The item the pane previews (or reads to), what it read, the token that reading goes by, and the addresses the browser
    // made of the bytes it was sent, which are let go of once the pane previews something else.
    private BitFileManagerItem? _previewItem;
    private _BitFileManagerPreview? _preview;
    private CancellationTokenSource? _previewCts;
    private readonly List<string> _objectUrls = [];



    private string PaneId => $"{_Id}-pan";

    // The item the pane shows: the list's current one, or the folder shown when none is.
    private BitFileManagerItem? PaneItem =>
        _stale is false && _focusId is not null && _rowsById.TryGetValue(_focusId, out var row) ? row.Item : _folder;

    // The pane's words for a selection of more than one item: how many, and the size of the files among them.
    private string SelectionSummary => SelectedText();

    // Where an item is: the names of the folders from the root down to the one it is in.
    private string? LocationOf(BitFileManagerItem item)
    {
        if (_path.Count == 0) return null;

        // The folder shown is in the one before it; an item of the list is in the folder shown.
        var count = item.Id == _folder?.Id ? _path.Count - 1 : _path.Count;
        if (count <= 0) return null;

        return string.Join(" / ", _path.Take(count).Select(p => p.Name));
    }

    // A width written into a style or an aria value, in whole pixels, the same in every culture.
    private static string Px(double width, bool unit = true)
    {
        var number = Math.Round(width).ToString(CultureInfo.InvariantCulture);
        return unit ? $"{number}px" : number;
    }

    private static string NodeStyle(_BitFileManagerNode node, string? style) =>
        string.Create(CultureInfo.InvariantCulture, $"--bit-flm-lvl:{node.Level};{style}");



    /// <summary>
    /// A handle dragged to a new width: the tree's (<c>tree</c>) or the details pane's (<c>details</c>).
    /// </summary>
    [JSInvokable("Resized")]
    public void _Resized(string pane, double width)
    {
        if (IsDisposing || Disabled || double.IsFinite(width) is false) return;

        SetPaneWidth(pane == "tree", width);
    }

    private void SetPaneWidth(bool tree, double width)
    {
        if (tree)
        {
            _treeWidth = Math.Clamp(width, TreeMinWidth, TreeMaxWidth);
        }
        else
        {
            _detailsWidth = Math.Clamp(width, DetailsMinWidth, DetailsMaxWidth);
        }

        StateHasChanged();
    }

    private Task OnTreeSplitterKeyDownAsync(KeyboardEventArgs e) => ResizeByKeyAsync(e, tree: true);

    private Task OnDetailsSplitterKeyDownAsync(KeyboardEventArgs e) => ResizeByKeyAsync(e, tree: false);

    // The arrow keys move a handle the way they point (the tree's handle toward the list widens the tree, the pane's toward
    // the list widens the pane), Home and End take its pane to its narrowest and its widest.
    private async Task ResizeByKeyAsync(KeyboardEventArgs e, bool tree)
    {
        if (IsDisposing || Disabled || e.AltKey || e.CtrlKey || e.MetaKey || e.IsComposing) return;

        var width = tree ? _treeWidth : _detailsWidth;

        switch (e.Key)
        {
            case "Home":
                SetPaneWidth(tree, tree ? TreeMinWidth : DetailsMinWidth);
                return;
            case "End":
                SetPaneWidth(tree, tree ? TreeMaxWidth : DetailsMaxWidth);
                return;
            case "ArrowLeft" or "ArrowRight":
                // Toward the end of the line (the right, read left to right): the tree, at its start, grows, the pane, at
                // its end, shrinks.
                var towardEnd = (e.Key == "ArrowRight") != await IsRtlArrowAsync(_js, e.Key);
                var step = e.ShiftKey ? SplitterStep * 4 : SplitterStep;
                SetPaneWidth(tree, width + (towardEnd == tree ? step : -step));
                return;
        }
    }

    private async Task ToggleDetailsAsync()
    {
        if (IsDisposing || Disabled) return;

        // A ShowDetails the app sets without binding it stays as the app set it.
        if (await AssignShowDetails(ShowDetails is false) is false) return;

        if (ShowDetails is false) await ReleasePreviewAsync();

        StateHasChanged();
    }

    // The item the pane shows, read for its preview once it is another one: after a moment, so the items the arrow keys pass
    // are not read, and only where the provider can open it and the item says it may be read. A preview template reads
    // nothing.
    private void StartPreview()
    {
        var item = PreviewTemplate is null && (_selected.Count < 2 || SelectionMode != BitSelectionMode.Multiple) ? PaneItem : null;
        if (ReferenceEquals(item, _previewItem)) return;

        StopPreview();
        _previewItem = item;

        if (item is null || item.IsFolder || Provider is not { } provider) return;

        var kind = _BitFileManagerKinds.Of(item);
        if (_BitFileManagerKinds.Previews(kind) is false) return;
        if (provider.Capabilities.HasFlag(BitFileManagerCapabilities.Download) is false) return;
        if (item.Permissions.HasFlag(BitFileManagerPermissions.Read) is false) return;

        var cts = new CancellationTokenSource();
        _previewCts = cts;
        _ = ObserveAsync(LoadPreviewAsync(item, kind, provider, cts));
    }

    // The preview under way is dropped, and the addresses the browser made for the last one are let go of.
    private void StopPreview()
    {
        _previewCts?.Cancel();
        _previewCts?.Dispose();
        _previewCts = null;
        _previewItem = null;
        _preview = null;

        if (_objectUrls.Count > 0) _ = RevokeUrlsAsync();
    }

    private async Task ReleasePreviewAsync()
    {
        _previewCts?.Cancel();
        _previewCts?.Dispose();
        _previewCts = null;
        _previewItem = null;
        _preview = null;

        await RevokeUrlsAsync();
    }

    private async Task RevokeUrlsAsync()
    {
        if (_objectUrls.Count == 0) return;

        var urls = _objectUrls.ToArray();
        _objectUrls.Clear();

        foreach (var url in urls)
        {
            try
            {
                await _js.BitFileManagerRevokeUrl(url);
            }
            catch (Exception ex) when (ex is JSException or JSDisconnectedException or OperationCanceledException or ObjectDisposedException) { }
        }
    }

    private async Task LoadPreviewAsync(BitFileManagerItem item, _BitFileManagerKind kind, BitFileManagerProvider provider, CancellationTokenSource cts)
    {
        var token = cts.Token;

        try
        {
            await Task.Delay(PreviewDelayMilliseconds, token);

            var content = await provider.OpenAsync(item.Id, token);
            if (content is null) return;

            await using (content)
            {
                var preview = await ReadPreviewAsync(item, kind, content, token);

                if (ReferenceEquals(_previewCts, cts) is false || token.IsCancellationRequested || IsDisposed)
                {
                    // Read for an item the pane no longer shows: the address the browser made for it goes too.
                    if (preview?.Url is { } url && _objectUrls.Remove(url)) await _js.BitFileManagerRevokeUrl(url);
                    return;
                }

                if (preview is null) return;

                _preview = preview;
                StateHasChanged();
            }
        }
        catch (Exception) when (token.IsCancellationRequested || IsDisposed)
        {
            // Another item, or the file manager gone.
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException)
        {
            // The browser could not make an address of the bytes: the pane shows the item's icon.
        }
        catch (Exception ex)
        {
            await OnError.InvokeAsync(new BitFileManagerErrorEventArgs(BitFileManagerOperationKind.Open, item.Id, ex, MessageOf(ex)));
        }
    }

    // What the pane shows of the content: an address the browser may load (never a script's), or the bytes - the text of a
    // text or code file, the bytes of a PDF, an address the browser makes of the bytes of an image, a sound or a video. Too
    // large a content, or text that is not text, previews nothing.
    private async Task<_BitFileManagerPreview?> ReadPreviewAsync(BitFileManagerItem item, _BitFileManagerKind kind, BitFileManagerContent content, CancellationToken token)
    {
        var text = kind is _BitFileManagerKind.Text or _BitFileManagerKind.Code;

        if (content.Url is { } address)
        {
            // An address of text is not read: the file manager reaches no storage by itself.
            if (text || _BitFileManagerKinds.SafeUrl(address) is not { } url) return null;

            return new(item, kind) { Url = url, Pdf = kind == _BitFileManagerKind.Pdf ? BitPdfSource.FromUrl(url, item.Name) : null };
        }

        if (content.Stream is not { } stream) return null;

        var bytes = await ReadUpToAsync(stream, text ? MaxPreviewTextBytes : MaxPreviewBytes, token);
        if (bytes is null) return null;

        if (text)
        {
            return DecodeText(bytes) is { } decoded
                ? new(item, kind) { Text = decoded, Language = kind == _BitFileManagerKind.Code ? _BitFileManagerKinds.Extension(item.Name) : null }
                : null;
        }

        if (kind == _BitFileManagerKind.Pdf) return new(item, kind) { Pdf = BitPdfSource.FromBytes(bytes, item.Name) };

        // An SVG needs its type to be drawn by an img; the browser reads the type of the rest off their bytes.
        var type = content.ContentType ?? item.ContentType ?? (_BitFileManagerKinds.Extension(item.Name) == "svg" ? "image/svg+xml" : string.Empty);
        using var reference = new DotNetStreamReference(new MemoryStream(bytes));
        var objectUrl = await _js.BitFileManagerObjectUrl(reference, type);
        if (objectUrl is null) return null;

        _objectUrls.Add(objectUrl);
        return new(item, kind) { Url = objectUrl };
    }

    // The bytes of a stream, up to a limit: null for a longer one.
    private static async Task<byte[]?> ReadUpToAsync(Stream stream, int limit, CancellationToken token)
    {
        if (stream.CanSeek && stream.Length - stream.Position > limit) return null;

        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, token)) > 0)
        {
            if (buffer.Length + read > limit) return null;
            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    // Text, read in the encoding its byte order mark names (UTF-8 without one); null for bytes that are not text, which hold
    // a zero byte where text in UTF-8 never does.
    private static string? DecodeText(byte[] bytes)
    {
        var utf16 = bytes.Length >= 2 && ((bytes[0] == 0xFF && bytes[1] == 0xFE) || (bytes[0] == 0xFE && bytes[1] == 0xFF));
        if (utf16 is false && Array.IndexOf(bytes, (byte)0) >= 0) return null;

        using var reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}
