namespace Bit.Bsync;

/// <summary>Receiver guarantees, supplied by the server integration, never inferred from an HTTP method.</summary>
public sealed record BsyncExternalReceiverCapabilities(bool Deduplicates, bool StatusLookup);
