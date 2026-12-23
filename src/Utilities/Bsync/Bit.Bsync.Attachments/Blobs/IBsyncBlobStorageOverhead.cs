namespace Bit.Bsync;

/// <summary>
/// A cache that stores each written part with a fixed overhead (an encryption envelope, a header):
/// <see cref="BsyncManagedBlobCache"/> adds it to the capacity it reserves before an append, a completion or a rotation, and
/// measures the stored bytes again after each append. <see cref="BsyncEncryptedBlobCache"/> implements it.
/// </summary>
public interface IBsyncBlobStorageOverhead
{
    /// <summary>The bytes stored for one part of <paramref name="logicalBytes"/> content bytes (for AES-GCM, the content plus nonce and tag).</summary>
    long StoredBytes(long logicalBytes);
}
