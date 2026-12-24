using System.Security.Cryptography;

namespace Bit.Bsync;

/// <summary>
/// A disposable copy of a 256-bit local key, or an explicit unavailable outcome. Dispose zeroes this owned copy only;
/// host/provider/runtime copies and keys already imported by a storage engine have separate lifetimes.
/// Not thread-safe with concurrent disposal. Never serialize, log or persist Key bytes beside encrypted resources.
/// </summary>
public sealed class BsyncLocalKeyAccess : IDisposable
{
    private byte[]? _key;
    private bool _disposed;

    private BsyncLocalKeyAccess(BsyncLocalKeyReference reference, BsyncLocalKeyState state, byte[]? key)
    { ArgumentNullException.ThrowIfNull(reference); Reference = reference; State = state; _key = key; }

    /// <summary>The exact requested key identity.</summary>
    public BsyncLocalKeyReference Reference { get; }
    /// <summary>Availability at acquisition time; this is not a remote revocation check.</summary>
    public BsyncLocalKeyState State { get; }

    /// <summary>Creates available access by copying exactly 32 bytes. The caller remains responsible for its original.</summary>
    public static BsyncLocalKeyAccess Available(BsyncLocalKeyReference reference, ReadOnlySpan<byte> key)
    {
        ArgumentNullException.ThrowIfNull(reference);
        if (key.Length != 32) throw new ArgumentException("Local keys must contain exactly 32 bytes.", nameof(key));
        return new(reference, BsyncLocalKeyState.Available, key.ToArray());
    }

    /// <summary>Reports that unlocking the existing key requires host interaction.</summary>
    public static BsyncLocalKeyAccess Locked(BsyncLocalKeyReference reference) => new(reference, BsyncLocalKeyState.Locked, null);
    /// <summary>Reports missing/inaccessible key material without creating a substitute.</summary>
    public static BsyncLocalKeyAccess Unavailable(BsyncLocalKeyReference reference) => new(reference, BsyncLocalKeyState.Unavailable, null);

    /// <summary>Gets the owned key or throws BsyncReplicaKeyUnavailableException for a locked/unavailable outcome.</summary>
    public ReadOnlyMemory<byte> Key
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_key is null) throw new BsyncReplicaKeyUnavailableException(State == BsyncLocalKeyState.Locked);
            return _key;
        }
    }

    /// <summary>Zeroes this handle's owned key bytes. Idempotent; retained memory views also observe zeros.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_key is { } key) CryptographicOperations.ZeroMemory(key);
        _key = null;
    }
}
