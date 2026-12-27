using System.Text.Json.Serialization.Metadata;
using Microsoft.EntityFrameworkCore;

namespace Bit.Bsync;

/// <summary>Configuration for <see cref="BsyncEntityFrameworkSyncAuthority{TDocument, TContext}"/>.</summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
/// <typeparam name="TContext">The application's context, whose model has the Bsync tables (<see cref="BitBsyncServerEntityFrameworkCore.AddBitBsync"/>).</typeparam>
public sealed record BsyncEntityFrameworkSyncAuthorityOptions<TDocument, TContext>
    where TDocument : class, IBsyncEntity
    where TContext : DbContext
{
    /// <summary>
    /// Creates a context; the authority disposes it. Usually <c>IDbContextFactory&lt;TContext&gt;.CreateDbContext</c>,
    /// pooled or not. A context used in a caller's transaction is moved to that transaction's connection and moved back
    /// before it is disposed.
    /// </summary>
    public required Func<TContext> CreateContext { get; init; }

    /// <summary>Source-generated JSON metadata for the document type. Documents are stored as their exact JSON text.</summary>
    public required JsonTypeInfo<TDocument> DocumentType { get; init; }

    /// <summary>The collection name; several collections share the tables. Default <c>"default"</c>.</summary>
    public string Collection { get; init; } = "default";

    /// <summary>The physical clock used to validate origin timestamps. Defaults to the system clock.</summary>
    public IBsyncPhysicalClock? PhysicalClock { get; init; }

    /// <summary>How far an origin timestamp may be ahead of server time. Default five minutes.</summary>
    public TimeSpan MaxClockSkew { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>Maximum operations accepted in one push request. Default 1000.</summary>
    public int MaxOperationsPerPush { get; init; } = 1000;

    /// <summary>Maximum changes returned by one pull. Default 1000.</summary>
    public int MaxPageSize { get; init; } = 1000;

    /// <summary>Optional fingerprint of what the caller may see; bound into checkpoints (reset reason <c>scope-changed</c>).</summary>
    public Func<BsyncCallContext, string>? ScopeFingerprint { get; init; }

    /// <summary>Optional read authorization (pages skip unreadable documents; outcomes never reveal them).</summary>
    /// <remarks>
    /// This rule only filters, with or without read membership (<see cref="Readers"/> or <see cref="Rules"/>): the authority
    /// cannot tell whether a caller it refuses ever held a document, so a document a write makes unreadable is never
    /// removed from the replicas that pulled it before (a removal could name a document the caller never saw). Keep the
    /// rule independent of content that can change; express readability that follows the content as <see cref="Readers"/>
    /// or <see cref="Rules"/>, whose revocations are removals, and readability that follows the caller with
    /// <see cref="ScopeFingerprint"/>.
    /// </remarks>
    public Func<BsyncCallContext, TDocument, bool>? CanRead { get; init; }

    /// <summary>
    /// Read membership in the feed (ADR-015): the principal keys that may read a document, computed whenever it is written
    /// (push or publisher). With it, each caller's pull reads only its own access rows, and documents that leave its view
    /// are listed as removals. Set together with <see cref="PrincipalKey"/>.
    /// </summary>
    public Func<TDocument, IEnumerable<string>>? Readers { get; init; }

    /// <summary>The caller's principal key for <see cref="Readers"/> (for example a user id claim); <see langword="null"/> reads nothing.</summary>
    public Func<BsyncCallContext, string?>? PrincipalKey { get; init; }

    /// <summary>
    /// Declarative sync rules (C1) instead of <see cref="Readers"/> and <see cref="PrincipalKey"/>: documents join the
    /// buckets of their rule values, and replicas pull per subscription.
    /// </summary>
    public BsyncRules<TDocument>? Rules { get; init; }

    /// <summary>
    /// Optional authorization for writes that change a document's readers (A5), checked after <see cref="CanWrite"/> when
    /// <see cref="Readers"/> or <see cref="Rules"/> is set. It is not called for deletes or when the readers stay the same.
    /// A refused write is rejected with <c>forbidden</c>.
    /// </summary>
    public Func<BsyncCallContext, BsyncReaderChange<TDocument>, bool>? CanChangeReaders { get; init; }

    /// <summary>Optional write authorization, checked before validation.</summary>
    public Func<BsyncCallContext, BsyncPushOperation<TDocument>, TDocument?, bool>? CanWrite { get; init; }

    /// <summary>Optional application validation: return an error code to reject the operation permanently.</summary>
    public Func<BsyncCallContext, BsyncPushOperation<TDocument>, TDocument?, string?>? Validator { get; init; }

    /// <summary>
    /// Optional application logic that runs in the authority's transaction for every write about to be accepted (ADR-014,
    /// D8), on the authority's connection (<see cref="BsyncWriteContext{TDocument}.Connection"/> and
    /// <see cref="BsyncWriteContext{TDocument}.Transaction"/>), for example
    /// <see cref="BsyncEntityFrameworkWriteHandler{TDocument, TEntity, TContext}"/>.
    /// </summary>
    public IBsyncWriteHandler<TDocument>? WriteHandler { get; init; }

    /// <summary>Largest document accepted on push, in UTF-8 bytes of its JSON (P2). Default 4 MiB.</summary>
    public int MaxDocumentBytes { get; init; } = 4 * 1024 * 1024;

    /// <summary>Most document bytes (UTF-8 JSON) returned by one pull page (P2). Default 16 MiB.</summary>
    public int MaxPageBytes { get; init; } = 16 * 1024 * 1024;

    /// <summary>
    /// The command timeout of the authority's own contexts (it bounds how long a push waits for its feed lock); a
    /// timed-out push is answered <c>unavailable</c>. <see langword="null"/> (the default) keeps the context's own.
    /// Not applied inside a caller's transaction.
    /// </summary>
    public TimeSpan? CommandTimeout { get; init; }

    /// <summary>
    /// How often the feed heads are polled for commits by other processes while <c>Committed</c> has subscribers. Default
    /// five seconds; <see cref="TimeSpan.Zero"/> turns polling off (commits of this instance are still announced).
    /// </summary>
    public TimeSpan CommitPollInterval { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Announces this instance's commits to the other server processes of the database, and theirs to this one, at once;
    /// the poll (<see cref="CommitPollInterval"/>) stays beside it and finds what it lost. Optional;
    /// <c>UseEntityFrameworkCore</c> sets the container's, which <c>UsePostgreSqlCommitHints</c> of
    /// Bit.Bsync.Server.PostgreSql registers.
    /// </summary>
    public IBsyncCommitRelay? CommitRelay { get; init; }

    /// <summary>
    /// How long a retention lease (<see cref="IBsyncRetentionState.TryAcquireRetentionLeaseAsync"/>) lasts when its holder
    /// stops without releasing it. Longer than one retention run. Default 15 minutes.
    /// </summary>
    public TimeSpan RetentionLeaseDuration { get; init; } = TimeSpan.FromMinutes(15);

    /// <summary>Receives warnings, for example when polling for commits fails. Optional; <c>UseEntityFrameworkCore</c> sets the container's.</summary>
    public Microsoft.Extensions.Logging.ILogger? Logger { get; init; }
}
