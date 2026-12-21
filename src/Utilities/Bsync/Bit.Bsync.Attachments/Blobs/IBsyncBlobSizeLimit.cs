namespace Bit.Bsync;

/// <summary>
/// A cache that holds no blob larger than <see cref="MaximumBlobBytes"/> (<see cref="BsyncEncryptedBlobCache"/>, which keeps
/// plaintext in memory): a download of larger content is refused with <see cref="BsyncBlobCapacityException"/> before any
/// byte is fetched, instead of failing after the limit was downloaded.
/// </summary>
internal interface IBsyncBlobSizeLimit
{
    /// <summary>The largest blob the cache stores.</summary>
    long MaximumBlobBytes { get; }
}
