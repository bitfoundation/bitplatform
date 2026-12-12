
namespace Bit.Bsync;

/// <summary>The configured capacity is exhausted by content that cannot be evicted.</summary>
public sealed class BsyncBlobCapacityException() : IOException("Insufficient unprotected blob capacity. Release unneeded pins or increase the budget.");
