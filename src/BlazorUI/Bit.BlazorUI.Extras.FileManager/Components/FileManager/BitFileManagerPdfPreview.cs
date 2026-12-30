namespace Bit.BlazorUI;

/// <summary>
/// A PDF the details pane of a file manager previews, handed to its <see cref="BitFileManager.PdfPreviewTemplate"/>: the
/// item and the bytes the file manager read of it, through the provider's <see cref="BitFileManagerProvider.OpenAsync"/>.
/// </summary>
/// <remarks>
/// The same instance, holding the same bytes, comes with every render of the pane until another item is previewed, so a
/// viewer given <c>BitPdfSource.FromBytes(context.Bytes, context.Item.Name)</c> keeps the document it opened rather than
/// open it again.
/// </remarks>
public sealed class BitFileManagerPdfPreview
{
    internal BitFileManagerPdfPreview(BitFileManagerItem item, byte[] bytes)
    {
        Item = item;
        Bytes = bytes;
    }

    /// <summary>
    /// The bytes of the PDF, up to 16 MB.
    /// </summary>
    public byte[] Bytes { get; }

    /// <summary>
    /// The item previewed.
    /// </summary>
    public BitFileManagerItem Item { get; }
}
