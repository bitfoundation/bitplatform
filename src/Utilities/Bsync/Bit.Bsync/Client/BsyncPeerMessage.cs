namespace Bit.Bsync;

/// <summary>One message between sessions sharing a replica.</summary>
/// <param name="Signal">What happened.</param>
/// <param name="Ids">
/// For <see cref="BsyncPeerSignal.Changed"/>, the ids of the changed records; for <see cref="BsyncPeerSignal.SyncRequested"/>
/// and <see cref="BsyncPeerSignal.Synced"/>, the tokens of the goal waits concerned (possibly none); otherwise empty.
/// </param>
public sealed record BsyncPeerMessage(BsyncPeerSignal Signal, IReadOnlyList<string> Ids);
