
namespace Bit.Bsync;

/// <summary>An immutable content snapshot; documents are serialized blobs, never mutable collection references.</summary>
/// <param name="Id">Item identity within the manifest.</param>
/// <param name="Sha256">Exact plaintext content hash.</param>
/// <param name="Size">Exact content length.</param>
/// <param name="Required">Whether activation requires this item.</param>
/// <param name="Dependencies">Other item IDs that must be present when this item is required.</param>
public sealed record BsyncOfflinePackageItem(string Id, string Sha256, long Size, bool Required, string[] Dependencies);
