
namespace Bit.Bsync;

/// <summary>Identifies an existing local encryption key. It is not a credential, authorization claim or key material.</summary>
public sealed record BsyncLocalKeyReference
{
    /// <summary>Creates an account-scoped, explicitly versioned key reference.</summary>
    public BsyncLocalKeyReference(BsyncAccountScope account, string keyId, int version)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        if (keyId.Length > 128 || keyId.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')))
            throw new ArgumentException("Key identifiers must be at most 128 ASCII letters, digits, dots, underscores or hyphens.", nameof(keyId));
        ArgumentOutOfRangeException.ThrowIfLessThan(version, 1);
        Account = account; KeyId = keyId; Version = version;
    }

    /// <summary>Local account namespace.</summary>
    public BsyncAccountScope Account { get; }
    /// <summary>Host-owned key identifier; never infer it from server access tokens.</summary>
    public string KeyId { get; }
    /// <summary>Version required by the existing encrypted resource.</summary>
    public int Version { get; }
}
