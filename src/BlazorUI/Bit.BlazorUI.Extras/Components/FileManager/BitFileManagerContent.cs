namespace Bit.BlazorUI;

/// <summary>
/// A file's content, which a file manager downloads or previews (<see cref="BitFileManagerProvider.OpenAsync"/>): either an
/// address the browser reads it from, or a stream.
/// </summary>
/// <remarks>
/// An address is the better of the two: the browser reads it straight from the store, while a stream is read by .NET
/// and sent to the browser, through the circuit on Blazor Server. An address a browser downloads from another origin
/// has to send <c>Content-Disposition: attachment</c>, since a browser ignores the <c>download</c> attribute of a link to
/// another origin.
/// </remarks>
public sealed class BitFileManagerContent : IAsyncDisposable
{
    private BitFileManagerContent(string? url, Stream? stream, string? contentType, string? fileName)
    {
        Url = url;
        Stream = stream;
        ContentType = contentType;
        FileName = fileName;
    }



    /// <summary>
    /// The address the browser reads the content from, or null for content handed as a <see cref="Stream"/>.
    /// </summary>
    public string? Url { get; }

    /// <summary>
    /// The content as a stream, or null for content at a <see cref="Url"/>. Disposed with this object.
    /// </summary>
    public Stream? Stream { get; }

    /// <summary>
    /// The content's media type, if known.
    /// </summary>
    public string? ContentType { get; }

    /// <summary>
    /// The name to save the content under, or null for the item's own name.
    /// </summary>
    public string? FileName { get; }



    /// <summary>
    /// Content the browser reads from an address.
    /// </summary>
    public static BitFileManagerContent FromUrl(string url, string? contentType = null, string? fileName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);

        return new(url, null, contentType, fileName);
    }

    /// <summary>
    /// Content read from a stream, which is disposed with the content.
    /// </summary>
    public static BitFileManagerContent FromStream(Stream stream, string? contentType = null, string? fileName = null)
    {
        ArgumentNullException.ThrowIfNull(stream);

        return new(null, stream, contentType, fileName);
    }

    /// <summary>
    /// Disposes the <see cref="Stream"/>, if there is one.
    /// </summary>
    public ValueTask DisposeAsync() => Stream?.DisposeAsync() ?? ValueTask.CompletedTask;
}
