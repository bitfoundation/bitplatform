
namespace Bit.Bsync;

/// <summary>A position in an index: the key and id of the last document returned.</summary>
/// <param name="Key">The encoded key.</param>
/// <param name="Id">The document id.</param>
public readonly record struct BsyncIndexCursor(string Key, string Id);
