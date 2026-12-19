
namespace Bit.Bsync;

/// <summary>Outcome of one bounded drain. Remaining work includes paused/failed jobs requiring host action.</summary>
/// <param name="Completed">Jobs completed by this drain.</param>
/// <param name="HasRemainingWork">Nonterminal work remains, or the bounded scan cannot establish that the queue is empty.</param>
/// <param name="Owned">Whether this caller acquired execution ownership.</param>
public sealed record BsyncBlobDrainResult(int Completed, bool HasRemainingWork, bool Owned);
