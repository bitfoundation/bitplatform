namespace Bit.Bsync;

/// <summary>A document's local revision, as returned in <see cref="BsyncLocalWriteReceipt.LocalRevision"/>.</summary>
public sealed record BsyncDocumentRevision(string Id, long Revision);
