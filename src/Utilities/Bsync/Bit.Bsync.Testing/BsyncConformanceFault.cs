namespace Bit.Bsync;

/// <summary>Thrown by conformance cases to simulate a failure inside a transform.</summary>
public sealed class BsyncConformanceFault(string message) : Exception(message);
