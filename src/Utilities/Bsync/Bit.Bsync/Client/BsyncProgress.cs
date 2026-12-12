namespace Bit.Bsync;

/// <summary>Progress of a <see cref="IBsyncCollection{TDocument}.SyncAsync"/> wait, reported after each sync run.</summary>
/// <param name="Runs">Sync runs since the wait began.</param>
/// <param name="Pulled">Server changes applied since the wait began.</param>
/// <param name="Pushed">Local changes accepted since the wait began.</param>
/// <param name="Pending">Local changes still waiting to be uploaded.</param>
public sealed record BsyncProgress(int Runs, int Pulled, int Pushed, int Pending);
