
namespace Bit.Bsync;

/// <summary>Content verification outcome; only missing content and invalid plaintext identity are repair candidates.</summary>
public enum BsyncBlobVerificationResult
{
    /// <summary>Complete plaintext hash and length match.</summary>
    Verified,
    /// <summary>No complete logical object exists.</summary>
    Missing,
    /// <summary>The readable plaintext has an unexpected length or hash.</summary>
    InvalidContent,
    /// <summary>The host must unlock the existing key.</summary>
    KeyLocked,
    /// <summary>The existing key is unavailable.</summary>
    KeyUnavailable,
    /// <summary>Cryptographic verification failed; this does not distinguish wrong keys from damage.</summary>
    AuthenticationFailed,
    /// <summary>The stored format is not supported by this reader.</summary>
    UnsupportedFormat,
    /// <summary>Storage could not be read reliably; no destructive recovery is authorized.</summary>
    IoFailure,
    /// <summary>The declared content exceeds this invocation's byte allowance. Storage was not opened.</summary>
    ContentLimitExceeded,
}
