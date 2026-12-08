namespace Bit.Bsync;

/// <summary>Thrown when a conformance expectation fails.</summary>
public sealed class BsyncConformanceFailure(string message) : Exception(message);
