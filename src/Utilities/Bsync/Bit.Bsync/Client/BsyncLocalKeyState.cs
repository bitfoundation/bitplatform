
namespace Bit.Bsync;

/// <summary>Local key availability, independent of network credential validity.</summary>
public enum BsyncLocalKeyState
{
    /// <summary>The requested existing key is available.</summary>
    Available,
    /// <summary>Local interaction or device unlock is needed. Background work should defer.</summary>
    Locked,
    /// <summary>The requested key cannot be obtained. Preserve ciphertext; never generate a replacement implicitly.</summary>
    Unavailable,
}
