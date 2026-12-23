namespace Bit.Bsync;

/// <summary>Content failed hash/length verification. Corrupt partials are discarded; existing content is retained when an announced length disagrees.</summary>
public sealed class BsyncBlobCorruptedException(string message) : IOException(message);
