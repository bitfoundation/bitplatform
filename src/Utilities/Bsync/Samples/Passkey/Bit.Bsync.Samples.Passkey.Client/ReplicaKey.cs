using System.Security.Cryptography;

namespace Bit.Bsync.Samples.Passkey.Client;

/// <summary>The key of this device's notes while they are unlocked. It is never stored: the passkey derives it again.</summary>
public sealed class ReplicaKey
{
    /// <summary>The sample has no sign-in, so it has one account.</summary>
    public const string Account = "default";

    private byte[]? _key;

    /// <summary>Keeps what the passkey derived until <see cref="Clear"/>.</summary>
    public void Set(byte[] key) => _key = key;

    /// <summary>The key, or the exception that puts the notes in the state Locked.</summary>
    public byte[] Get() => _key is { } key ? [.. key] : throw new BsyncReplicaKeyUnavailableException(locked: true);

    /// <summary>Forgets the key.</summary>
    public void Clear()
    {
        if (_key is { } key)
        {
            CryptographicOperations.ZeroMemory(key);
        }

        _key = null;
    }
}
