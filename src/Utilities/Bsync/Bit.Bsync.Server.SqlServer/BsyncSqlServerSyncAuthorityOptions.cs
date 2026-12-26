using System.Text.Json.Serialization.Metadata;

namespace Bit.Bsync;

/// <summary>Configuration for <see cref="BsyncSqlServerSyncAuthority{TDocument}"/>.</summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed record BsyncSqlServerSyncAuthorityOptions<TDocument>
    where TDocument : class, IBsyncEntity
{
    /// <summary>
    /// Connection string of the application's database. The authority keeps its tables in <see cref="Schema"/> there,
    /// next to the application's own tables (ADR-014). Set this or <see cref="CreateConnection"/>.
    /// </summary>
    public string? ConnectionString { get; init; }

    /// <summary>
    /// Creates each connection (unopened) to the application's database instead of <see cref="ConnectionString"/>: for an
    /// access token callback (<c>AccessTokenCallback</c>, Microsoft Entra ID), a <c>SqlCredential</c> or a retry provider.
    /// Set this or <see cref="ConnectionString"/>.
    /// </summary>
    public Func<Microsoft.Data.SqlClient.SqlConnection>? CreateConnection { get; init; }

    /// <summary>Source-generated JSON metadata for the document type. Documents are stored as their exact JSON text.</summary>
    public required JsonTypeInfo<TDocument> DocumentType { get; init; }

    /// <summary>The database schema holding the protocol tables. Default <c>bsync</c>; letters, digits and underscores.</summary>
    public string Schema { get; init; } = "bsync";

    /// <summary>
    /// Whether the authority creates and upgrades its tables in <see cref="Schema"/> at startup (the default). Set it to
    /// <see langword="false"/> when the application's migrations apply <see cref="BitBsyncServerSqlServer.GetSchemaScript"/>:
    /// the authority then only checks the schema version (O2).
    /// </summary>
    public bool CreateSchema { get; init; } = true;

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

    /// <summary>Optional write authorization, checked before validation.</summary>
    public Func<BsyncCallContext, BsyncPushOperation<TDocument>, TDocument?, bool>? CanWrite { get; init; }

    /// <summary>Optional application validation: return an error code to reject the operation permanently.</summary>
    public Func<BsyncCallContext, BsyncPushOperation<TDocument>, TDocument?, string?>? Validator { get; init; }

    /// <summary>
    /// Optional read membership (ADR-015): the principal keys that may read a document, computed at every write (replicated,
    /// handler or publisher). With it, each caller's pull reads only its own access rows (full pages), and documents that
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

    /// <summary>
    /// Optional application logic that runs in the authority's transaction for every write about to be accepted
    /// (ADR-014). Without one, the submitted document is stored unchanged.
    /// </summary>
    public IBsyncWriteHandler<TDocument>? WriteHandler { get; init; }

    /// <summary>
    /// How often the authority reads the collection's feed heads while it has <c>Committed</c> subscribers, to announce
    /// commits made by other processes (hints only, I13). Default 5 seconds; <see cref="TimeSpan.Zero"/> disables polling,
    /// for example when the host forwards commits from its own message bus with <c>NotifyCommitted</c>.
    /// </summary>
    public TimeSpan CommitPollInterval { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Command timeout for the authority's statements. Default 30 seconds.</summary>
    public TimeSpan CommandTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How long a push waits for its feed lock before answering <c>unavailable</c> (P1). Default 10 seconds;
    /// <see cref="TimeSpan.Zero"/> waits without limit (up to <see cref="CommandTimeout"/>). Not applied inside a caller's
    /// transaction.
    /// </summary>
    public TimeSpan LockTimeout { get; init; } = TimeSpan.FromSeconds(10);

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

    /// <summary>Receives warnings, for example when commit polling fails or a commit subscriber throws. Optional.</summary>
    public Microsoft.Extensions.Logging.ILogger? Logger { get; init; }

    /// <summary>The collection and schema only: a record would print <see cref="ConnectionString"/>, password included.</summary>
    public override string ToString() => $"{nameof(BsyncSqlServerSyncAuthorityOptions<TDocument>)} {{ Collection = {Collection}, Schema = {Schema} }}";
}
