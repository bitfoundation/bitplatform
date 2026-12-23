namespace Bit.Bsync;

/// <summary>
/// A cache that can re-encrypt one object with its current write key (<see cref="BsyncEncryptedBlobCache"/>,
/// <see cref="BsyncChunkedEncryptedBlobCache"/>): <see cref="BsyncManagedBlobCache.RotateEncryptionAsync"/> reserves capacity
/// for both generations, pins the object and calls <see cref="RotateAsync"/>.
/// </summary>
public interface IBsyncBlobCacheRotation
{
    /// <summary>
    /// Re-encrypts the object <paramref name="sha256"/> with the current write key without changing its plaintext identity. A
    /// crash keeps either the old or the new generation; repeating the call after an interruption is safe.
    /// </summary>
    Task RotateAsync(string sha256, CancellationToken cancellationToken = default);
}
