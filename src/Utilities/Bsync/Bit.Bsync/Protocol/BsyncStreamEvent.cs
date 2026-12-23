namespace Bit.Bsync;

/// <summary>
/// An event from the server's live change stream. Live events are hints: missing any of them must
/// only delay synchronization until the next checkpoint pull, never lose data.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed record BsyncStreamEvent<TDocument>
    where TDocument : class, IBsyncEntity
{
    private BsyncStreamEvent(BsyncStreamEventKind kind, IReadOnlyList<BsyncRemoteChange<TDocument>> changes, BsyncCheckpoint checkpoint)
    {
        Kind = kind;
        Changes = changes;
        Checkpoint = checkpoint;
    }

    /// <summary>The event kind.</summary>
    public BsyncStreamEventKind Kind { get; }

    /// <summary>The changes (empty for a resync event).</summary>
    public IReadOnlyList<BsyncRemoteChange<TDocument>> Changes { get; }

    /// <summary>The checkpoint after applying <see cref="Changes"/> (ignored for a resync event).</summary>
    public BsyncCheckpoint Checkpoint { get; }

    /// <summary>Creates a changes event.</summary>
    public static BsyncStreamEvent<TDocument> ForChanges(IReadOnlyList<BsyncRemoteChange<TDocument>> changes, BsyncCheckpoint checkpoint) =>
        new(BsyncStreamEventKind.Changes, changes, checkpoint);

    /// <summary>Creates a resync signal event.</summary>
    public static BsyncStreamEvent<TDocument> Resync() =>
        new(BsyncStreamEventKind.Resync, Array.Empty<BsyncRemoteChange<TDocument>>(), BsyncCheckpoint.Start);
}
