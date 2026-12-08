namespace Bit.Bsync;

/// <summary>Bytes to transfer: a length and a stream that can start at any offset (to resume).</summary>
public interface IBsyncBlobSource
{
    /// <summary>The content length in bytes.</summary>
    long Length { get; }

    /// <summary>Opens the content at <paramref name="offset"/>.</summary>
    ValueTask<Stream> OpenAsync(long offset, CancellationToken cancellationToken = default);
}
