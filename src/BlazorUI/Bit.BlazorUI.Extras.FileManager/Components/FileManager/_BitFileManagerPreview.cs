namespace Bit.BlazorUI;

// What a BitFileManager's details pane previews of an item (BL-56 §5): the address of an image, a sound or a video (the
// provider's own, or one the browser made of the bytes it was sent), the bytes of a PDF (for the PdfPreviewTemplate), or
// the text of a text or code file.
internal sealed class _BitFileManagerPreview(BitFileManagerItem item, _BitFileManagerKind kind)
{
    public BitFileManagerItem Item { get; } = item;

    public _BitFileManagerKind Kind { get; } = kind;

    public string? Url { get; init; }

    public BitFileManagerPdfPreview? Pdf { get; init; }

    public string? Text { get; init; }

    // The language a code file is highlighted in: its extension, which BitCodeBlock takes by most of its names.
    public string? Language { get; init; }
}
