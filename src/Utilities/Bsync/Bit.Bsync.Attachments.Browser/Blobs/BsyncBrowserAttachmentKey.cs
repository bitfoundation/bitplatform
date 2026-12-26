using System.Security.Cryptography;
using System.Text;

namespace Bit.Bsync;

/// <summary>
/// The key of an account's encrypted attachments, derived from the key the application gives, so the same key can encrypt
/// the replica too: neither the files' ciphertext nor <see cref="Id"/> says anything about it.
/// </summary>
internal sealed class BsyncBrowserAttachmentKey : IBsyncLocalKeyProvider, IDisposable
{
    // Frozen: attachments on devices are encrypted with keys derived under these names.
    private static readonly byte[] KeyInfo = Encoding.UTF8.GetBytes("Bsync.attachments/1/key");
    private static readonly byte[] IdInfo = Encoding.UTF8.GetBytes("Bsync.attachments/1/id");

    private readonly Dictionary<string, byte[]> _keys = new(StringComparer.Ordinal);
    private bool _disposed;

    /// <summary>Derives the attachments' key from <paramref name="encryptionKey"/>.</summary>
    public BsyncBrowserAttachmentKey(byte[] encryptionKey) => Id = Add(encryptionKey);

    /// <summary>Identifies the key in the metadata: another key has another id.</summary>
    public string Id { get; }

    /// <summary>Also answers for what <paramref name="encryptionKey"/> encrypted, and returns its id.</summary>
    public string Add(byte[] encryptionKey)
    {
        var id = Convert.ToHexStringLower(HKDF.DeriveKey(HashAlgorithmName.SHA256, encryptionKey, 16, info: IdInfo));
        var key = HKDF.DeriveKey(HashAlgorithmName.SHA256, encryptionKey, 32, info: KeyInfo);
        lock (_keys)
        {
            _keys[id] = key;
        }

        return id;
    }

    /// <inheritdoc />
    /// <remarks>Locked, not gone, once disposed: a transfer still running then waits for the attachments to open again instead of failing for good.</remarks>
    public ValueTask<BsyncLocalKeyAccess> AcquireAsync(BsyncLocalKeyReference reference, CancellationToken cancellationToken = default)
    {
        lock (_keys)
        {
            return ValueTask.FromResult(
                _disposed ? BsyncLocalKeyAccess.Locked(reference)
                : _keys.TryGetValue(reference.KeyId, out var key) ? BsyncLocalKeyAccess.Available(reference, key)
                : BsyncLocalKeyAccess.Unavailable(reference));
        }
    }

    /// <summary>Clears the derived keys.</summary>
    public void Dispose()
    {
        lock (_keys)
        {
            _disposed = true;
            foreach (var key in _keys.Values)
            {
                CryptographicOperations.ZeroMemory(key);
            }

            _keys.Clear();
        }
    }
}
