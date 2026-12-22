namespace Bit.Bsync;

/// <summary>Tuning knobs and work budgets for a <c>BsyncEngine</c>.</summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncOptions<TDocument>
    where TDocument : class, IBsyncEntity
{
    /// <summary>Monotonic clock and timer source for BsyncEngine.SyncForAsync budgets. Does not change document HLC timestamps or server time. Default TimeProvider.System.</summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    /// <summary>Maximum documents requested per pull page. Default 100.</summary>
    public int PullBatchSize { get; init; } = 100;

    /// <summary>
    /// Maximum pull pages applied by one pull. When reached, the pull stops at a committed checkpoint
    /// and reports <see cref="BsyncResult.HasRemainingWork"/>. Default 1000.
    /// </summary>
    public int MaxPullPages { get; init; } = 1000;

    /// <summary>Maximum operations sent per push request. Default 100.</summary>
    public int PushBatchSize { get; init; } = 100;

    /// <summary>
    /// Maximum push requests sent by one push. Normal queue draining uses as many batches as needed up
    /// to this bound; when it is reached the push reports <see cref="BsyncResult.HasRemainingWork"/>.
    /// Default 100.
    /// </summary>
    public int MaxPushBatches { get; init; } = 100;

    /// <summary>
    /// Maximum conflicts resolved for one document within one push. A document that keeps conflicting
    /// is left pending and counted in <see cref="BsyncResult.Deferred"/> so that it cannot starve
    /// unrelated documents. Default 3.
    /// </summary>
    public int MaxConflictRetries { get; init; } = 3;

    /// <summary>
    /// The engine's name in traces and metrics (tag <c>bsync.name</c>), for example the collection name. Keep it
    /// low-cardinality and free of personal data. Default: the document type name.
    /// </summary>
    public string DiagnosticsName { get; init; } = typeof(TDocument).Name;

    /// <summary>
    /// What a record shows while a conflict is kept by the default (<c>Defer</c>) policy: the server's state (default) or
    /// the local edit (F20). Either way the conflict is listed and nothing is lost.
    /// </summary>
    public BsyncKeptConflictView KeptConflictView { get; init; } = BsyncKeptConflictView.Server;

    /// <summary>Two-way (default) or pull-only (read-only replica that stores only current states).</summary>
    public BsyncMode Mode { get; init; } = BsyncMode.TwoWay;

    /// <summary>
    /// Decides, before each push, whether a pending document may be sent now. Return <see langword="false"/> to hold it
    /// back: it stays pending and is offered again on the next run, and it counts in <see cref="BsyncResult.Deferred"/>,
    /// so a session backs off instead of retrying at once. A held member holds its whole dependency group. Use it when a
    /// document must not reach the server before something else does, for example the bytes of an attachment it names
    /// (task F1). Default: every pending document is ready.
    /// </summary>
    public Func<TDocument, CancellationToken, ValueTask<bool>>? ReadyToPush { get; init; }

    /// <summary>
    /// Brings a document stored by an older version of the app to the current shape (C5), applied lazily: to every
    /// document the engine returns from the store (records, conflict and rejection lists included), to every pending document
    /// before it is pushed, and to the three sides a conflict handler compares (so they match what the editor saw).
    /// <see cref="BsyncEngine{TDocument}.UpgradeStoredAsync"/> rewrites the store in pages. It must be pure and idempotent
    /// (an upgraded document passes through unchanged) and keep the sync members (id, timestamp, deletion flag); read members the new type dropped from a
    /// <c>[JsonExtensionData]</c> bag with <c>BsyncDocumentUpgrade.TryTake</c>. Default: none.
    /// </summary>
    public Func<TDocument, TDocument>? Upgrade { get; init; }

    /// <summary>
    /// Whether writes the server rejected with <c>clock-skew</c> are re-stamped and sent again once the server's time is
    /// known (ADR-017 part 2). Their timestamps never left this device, so the clock is moved back and they get new,
    /// acceptable timestamps in their original order. Default <see langword="true"/>. Turn it off if the application
    /// relies on <see cref="IBsyncEntity.UpdatedAt"/> values it read before a write was uploaded.
    /// </summary>
    public bool RestampSkewedWrites { get; init; } = true;

    /// <summary>Throws <see cref="ArgumentOutOfRangeException"/> if any value is out of range.</summary>
    public void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(DiagnosticsName, nameof(DiagnosticsName));
        ArgumentOutOfRangeException.ThrowIfLessThan(PullBatchSize, 1, nameof(PullBatchSize));
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxPullPages, 1, nameof(MaxPullPages));
        ArgumentOutOfRangeException.ThrowIfLessThan(PushBatchSize, 1, nameof(PushBatchSize));
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxPushBatches, 1, nameof(MaxPushBatches));
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxConflictRetries, 1, nameof(MaxConflictRetries));
        if (!Enum.IsDefined(Mode))
        {
            throw new ArgumentOutOfRangeException(nameof(Mode));
        }
    }
}
