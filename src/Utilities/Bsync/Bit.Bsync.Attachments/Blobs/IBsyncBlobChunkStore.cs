namespace Bit.Bsync;

/// <summary>Immutable bounded ciphertext storage for chunked encryption; IDs are ciphertext SHA-256 values.</summary>
public interface IBsyncBlobChunkStore
{
    /// <summary>Durably writes one immutable record, at most 1 MiB plus a 28-byte AES-GCM envelope.</summary>
    Task WriteAsync(string id, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default);
    /// <summary>Reads one bounded record; missing, oversized or truncated data must fail.</summary>
    Task<byte[]> ReadAsync(string id, int expectedLength, CancellationToken cancellationToken = default);
    /// <summary>Idempotently deletes one unreferenced record.</summary>
    Task DeleteAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>Physical payload bytes, including abandoned writes.</summary>
    Task<long> GetStoredBytesAsync(CancellationToken cancellationToken = default);
}
