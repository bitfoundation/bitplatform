namespace Bit.Bsync;

/// <summary>
/// The device's content-addressed store of attachment bytes (task F1). Content becomes readable only after its SHA-256 was
/// checked, so a partial or corrupted transfer is never opened as complete; a transfer in progress is kept as a partial
/// and continues after a restart. Implemented by <see cref="BsyncFileBlobCache"/> (native) and by the browser store in
/// <c>Bit.Bsync.Blazor</c>.
/// </summary>
public interface IBsyncBlobCache
{
    /// <summary>The size of the verified content, or <see langword="null"/> when it is not on this device.</summary>
    Task<long?> SizeAsync(string sha256, CancellationToken cancellationToken = default);

    /// <summary>How many bytes of an unfinished transfer of <paramref name="sha256"/> are kept.</summary>
    Task<long> PartialLengthAsync(string sha256, CancellationToken cancellationToken = default);

    /// <summary>Appends bytes to the unfinished transfer of <paramref name="sha256"/>, durably.</summary>
    Task AppendPartialAsync(string sha256, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default);

    /// <summary>Verifies the unfinished transfer and makes it the content; <see langword="false"/> (and discarded) on a mismatch.</summary>
    Task<bool> CompletePartialAsync(string sha256, CancellationToken cancellationToken = default);

    /// <summary>Discards the unfinished transfer of <paramref name="sha256"/>.</summary>
    Task DiscardPartialAsync(string sha256, CancellationToken cancellationToken = default);

    /// <summary>Opens verified content (seekable), or returns <see langword="null"/> when it is not on this device.</summary>
    Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores <paramref name="content"/>, durably and verified, and returns its SHA-256 and size. Save the document that
    /// names it only after this returns, so a saved reference always has its bytes.
    /// </summary>
    Task<(string Sha256, long Size)> ImportAsync(Stream content, CancellationToken cancellationToken = default);

    /// <summary>Removes verified content (eviction, wipe).</summary>
    Task DeleteAsync(string sha256, CancellationToken cancellationToken = default);

    /// <summary>The hashes of the verified content on this device.</summary>
    Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default);
}
