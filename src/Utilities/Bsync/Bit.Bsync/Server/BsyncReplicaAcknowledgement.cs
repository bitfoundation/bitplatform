namespace Bit.Bsync;

/// <summary>
/// That a replica had caught up with a feed at a point in time (task H): after a pull that left nothing more to fetch,
/// the replica held everything up to <see cref="Checkpoint"/>.
/// </summary>
/// <param name="Replica">The replica's stable id, as sent in the pull request (the engine's replica id, without the per-instance suffix the node in its timestamps may carry).</param>
/// <param name="Account">The authenticated caller's name, if any.</param>
/// <param name="Collection">The collection.</param>
/// <param name="Scope">The feed (tenant) within the collection.</param>
/// <param name="Checkpoint">The checkpoint the replica reached (opaque; it includes the version position).</param>
/// <param name="At">When the server answered the pull.</param>
public sealed record BsyncReplicaAcknowledgement(string Replica, string? Account, string Collection, string Scope, string Checkpoint, DateTimeOffset At);
