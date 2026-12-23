
namespace Bit.Bsync;

/// <summary>Ephemeral part authorization. Never persist or log its signed URL.</summary>
public sealed record BsyncMultipartPartTicket(Uri Url, int Number, long Offset, int Length);
