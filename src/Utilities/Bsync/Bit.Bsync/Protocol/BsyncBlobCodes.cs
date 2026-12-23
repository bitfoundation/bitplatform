namespace Bit.Bsync;

/// <summary>Stable codes of the blob routes.</summary>
public static class BsyncBlobCodes
{
    /// <summary>The uploaded bytes do not hash to the announced SHA-256; the server discarded them.</summary>
    public const string HashMismatch = "blob-hash-mismatch";

    /// <summary>The content is larger than the server accepts.</summary>
    public const string TooLarge = "blob-too-large";
}
