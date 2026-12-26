using System.Text.Json.Serialization.Metadata;
using Npgsql;

namespace Bit.Bsync;

/// <summary>Configuration for <see cref="BsyncPostgreSqlSyncAuthority{TDocument}"/>.</summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed record BsyncPostgreSqlSyncAuthorityOptions<TDocument>
    where TDocument : class, IBsyncEntity
{
    /// <summary>The data source (connection pool). Share one per database in the process.</summary>
    public required NpgsqlDataSource DataSource { get; init; }

    /// <summary>Source-generated JSON metadata for the document type. Documents are stored as their exact JSON text.</summary>
    public required JsonTypeInfo<TDocument> DocumentType { get; init; }

    /// <summary>The collection name; several collections share the tables. Default <c>"default"</c>.</summary>
    public string Collection { get; init; } = "default";

    /// <summary>
    /// Whether the authority creates and upgrades its <c>bs_*</c> tables at startup (the default). Set it to
    /// <see langword="false"/> when the application's migrations apply <see cref="BitBsyncServerPostgreSql.GetSchemaScript"/>:
    /// the authority then only checks the schema version (O2).
    /// </summary>
    public bool CreateSchema { get; init; } = true;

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
    /// (push or publisher). With it, each caller's pull reads only its own access rows (full pages), and documents that
    /// leave its view are listed as removals. A change of readers is a new version: republish a document after a membership
    /// change elsewhere. Set together with <see cref="PrincipalKey"/>.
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
    /// <see cref="Readers"/> is set. It receives the readers before the write (empty for a new document) and the readers
    /// the submitted document would grant; it is not called for deletes or when the readers stay the same. A refused write
    /// is rejected with <c>forbidden</c>. Without it, every current reader may change the readers, including removing
    /// other readers. A write handler's canonical document is not checked.
    /// </summary>
    public Func<BsyncCallContext, BsyncReaderChange<TDocument>, bool>? CanChangeReaders { get; init; }

    /// <summary>Optional write authorization, checked before validation.</summary>
    public Func<BsyncCallContext, BsyncPushOperation<TDocument>, TDocument?, bool>? CanWrite { get; init; }

    /// <summary>Optional application validation: return an error code to reject the operation permanently.</summary>
    public Func<BsyncCallContext, BsyncPushOperation<TDocument>, TDocument?, string?>? Validator { get; init; }

    /// <summary>
    /// Optional application logic that runs in the authority's transaction for every write about to be accepted (ADR-014,
    /// D8): recompute fields, enforce rules that need other rows, and write the application's own tables so they commit
    /// atomically with the feed. Without one, the submitted document is stored unchanged. The authority writes its own
    /// feed rows after every handler of the request has run.
    /// </summary>
    public IBsyncWriteHandler<TDocument>? WriteHandler { get; init; }

    /// <summary>
    /// Largest document accepted on push, in UTF-8 bytes of its JSON (P2). A larger one is rejected with
    /// <c>payload-too-large</c>. Default 4 MiB.
    /// </summary>
    public int MaxDocumentBytes { get; init; } = 4 * 1024 * 1024;

    /// <summary>
    /// Most document bytes (UTF-8 JSON) returned by one pull page (P2); a page ends early, with <c>hasMore</c>, once it is
    /// reached. A page always holds at least one change. Default 16 MiB.
    /// </summary>
    public int MaxPageBytes { get; init; } = 16 * 1024 * 1024;

    /// <summary>
    /// How long a push waits for its feed lock before answering <c>unavailable</c> (P1). Default 10 seconds;
    /// <see cref="TimeSpan.Zero"/> waits without limit. Not applied inside a caller's transaction.
    /// </summary>
    public TimeSpan LockTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Longest a single statement of a push may run before it is cancelled and the push answered <c>unavailable</c> (P1).
    /// Default 30 seconds; <see cref="TimeSpan.Zero"/> means no limit. Not applied inside a caller's transaction.
    /// </summary>
    public TimeSpan StatementTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Receives warnings, for example when the commit listener fails and reconnects (P7). Optional; <c>UsePostgreSql</c> sets the container's.</summary>
    public Microsoft.Extensions.Logging.ILogger? Logger { get; init; }

    /// <summary>
    /// Whether instances sharing the database tell each other about commits with <c>NOTIFY</c>/<c>LISTEN</c> on
    /// <see cref="NotifyChannel"/> (P7), so a client connected to one instance hears of a write made through another at once.
    /// Turn it off where another bus carries those hints, or where <c>NOTIFY</c> is unavailable (some poolers in
    /// transaction mode): this instance's own commits are still announced to its subscribers, other instances' clients
    /// reconcile on their own schedule (I13), and a write in a caller's transaction is announced only when the application
    /// calls <see cref="BsyncPostgreSqlSyncAuthority{TDocument}.NotifyCommitted"/> after committing. Default <see langword="true"/>.
    /// </summary>
    public bool CrossInstanceHints { get; init; } = true;

    /// <summary>
    /// The <c>NOTIFY</c> channel of <see cref="CrossInstanceHints"/>: lower-case letters, digits and underscores, starting
    /// with a letter or underscore, at most 63 characters. Give each deployment its own channel when several share a
    /// database. Default <see cref="BsyncPostgreSqlSyncAuthority{TDocument}.Channel"/> (<c>bsync_commits</c>).
    /// </summary>
    public string NotifyChannel { get; init; } = BsyncPostgreSqlSyncAuthority<TDocument>.Channel;
}
