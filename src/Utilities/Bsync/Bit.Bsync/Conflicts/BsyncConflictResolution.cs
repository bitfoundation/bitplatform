namespace Bit.Bsync;

/// <summary>The outcome of resolving a single conflict.</summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed record BsyncConflictResolution<TDocument>
    where TDocument : class, IBsyncEntity
{
    private BsyncConflictResolution(BsyncConflictOutcome outcome, TDocument? resolved)
    {
        Outcome = outcome;
        Resolved = resolved;
    }

    /// <summary>The chosen outcome.</summary>
    public BsyncConflictOutcome Outcome { get; }

    /// <summary>
    /// The resolved document to persist and re-push when <see cref="Outcome"/> is
    /// <see cref="BsyncConflictOutcome.UseResolved"/>; otherwise <see langword="null"/>.
    /// </summary>
    public TDocument? Resolved { get; }

    /// <summary>Discard the local change and keep the server's state.</summary>
    public static BsyncConflictResolution<TDocument> AcceptMaster() => new(BsyncConflictOutcome.UseMaster, null);

    /// <summary>Show the server's state and keep the local change as an unresolved conflict.</summary>
    public static BsyncConflictResolution<TDocument> Defer() => new(BsyncConflictOutcome.Defer, null);

    /// <summary>Keep the local state (and its authoring timestamp) and re-push it.</summary>
    public static BsyncConflictResolution<TDocument> KeepFork() => new(BsyncConflictOutcome.KeepFork, null);

    /// <summary>Persist and re-push <paramref name="resolved"/> as a new local edit.</summary>
    public static BsyncConflictResolution<TDocument> Resolve(TDocument resolved)
    {
        ArgumentNullException.ThrowIfNull(resolved);
        return new BsyncConflictResolution<TDocument>(BsyncConflictOutcome.UseResolved, resolved);
    }
}
