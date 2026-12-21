using System.Text.Json.Serialization.Metadata;

namespace Bit.Bsync;

/// <summary>
/// A collection registered with <see cref="BitBsyncServer.AddBitBsyncServerServices"/> (D3), with the
/// application hooks every authority supports. Change hooks with <c>collection with { … }</c> in the
/// <c>configure</c> callback of <c>BsyncServerBuilder.AddCollection</c>.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
/// <param name="Name">The collection name (endpoint path and storage key).</param>
/// <param name="SchemaId">The schema id clients send (<c>Bsync-Schema</c>).</param>
/// <param name="DocumentType">Source-generated JSON metadata for the document type.</param>
/// <param name="Json">The protocol messages' JSON metadata.</param>
public sealed record BsyncServerCollection<TDocument>(string Name, string SchemaId, JsonTypeInfo<TDocument> DocumentType, BsyncJsonTypes<TDocument> Json)
    where TDocument : class, IBsyncEntity
{
    /// <summary>Read authorization (pages skip unreadable documents; outcomes never reveal them).</summary>
    /// <remarks>
    /// This rule only filters, with or without read membership (<see cref="Readers"/> or <see cref="Rules"/>): the authority
    /// cannot tell whether a caller it refuses ever held a document, so a document a write makes unreadable is never
    /// removed from the replicas that pulled it before (a removal could name a document the caller never saw). Keep the
    /// rule independent of content that can change; express readability that follows the content as <see cref="Readers"/>
    /// or <see cref="Rules"/>, whose revocations are removals, and readability that follows the caller with
    /// <see cref="ScopeFingerprint"/>.
    /// </remarks>
    public Func<BsyncCallContext, TDocument, bool>? CanRead { get; init; }

    /// <summary>Write authorization, checked before validation; a refusal is <c>forbidden</c>.</summary>
    public Func<BsyncCallContext, BsyncPushOperation<TDocument>, TDocument?, bool>? CanWrite { get; init; }

    /// <summary>Application validation: an error code rejects the operation permanently.</summary>
    public Func<BsyncCallContext, BsyncPushOperation<TDocument>, TDocument?, string?>? Validator { get; init; }

    /// <summary>A fingerprint of what the caller may see, bound into checkpoints (<c>scope-changed</c>).</summary>
    public Func<BsyncCallContext, string>? ScopeFingerprint { get; init; }

    /// <summary>Read membership (ADR-015): who may read a document. Set together with <see cref="PrincipalKey"/>.</summary>
    public Func<TDocument, IEnumerable<string>>? Readers { get; init; }

    /// <summary>The caller's principal key for <see cref="Readers"/>.</summary>
    public Func<BsyncCallContext, string?>? PrincipalKey { get; init; }

    /// <summary>Declarative sync rules (C1) instead of <see cref="Readers"/> and <see cref="PrincipalKey"/>.</summary>
    public BsyncRules<TDocument>? Rules { get; init; }

    /// <summary>Authorization for writes that change a document's readers (A5).</summary>
    public Func<BsyncCallContext, BsyncReaderChange<TDocument>, bool>? CanChangeReaders { get; init; }

    /// <summary>Application logic in the authority's transaction (ADR-014, D8); not supported by the in-memory storage.</summary>
    public IBsyncWriteHandler<TDocument>? WriteHandler { get; init; }

    /// <summary>
    /// Where this collection's feeds live, instead of the builder's storage (<see cref="BsyncServerBuilder.Storage"/>): for
    /// example another database (<c>BitBsyncServerPostgreSql.CreateStorage</c>, <c>BitBsyncServerSqlServer.CreateStorage</c>)
    /// or <see cref="BsyncInMemoryServerStorage"/>. Default: the builder's.
    /// </summary>
    public IBsyncServerStorage? Storage { get; init; }

    /// <summary>
    /// Wraps the collection's authority once, when it is created: the HTTP endpoints, the administration endpoints,
    /// retention, <c>IBsyncAuthority&lt;TDocument&gt;</c> in the container and every in-process caller then use what this
    /// returns (logging, metrics, caching, extra checks). The endpoints look for the authority's other interfaces
    /// (<see cref="IBsyncCommitNotifier"/> for hints, <see cref="IBsyncDocumentReader{TDocument}"/>,
    /// <see cref="IBsyncAdministration"/>, <see cref="IBsyncRetentionTarget"/>): a wrapper forwards those it wants to keep.
    /// </summary>
    public Func<IServiceProvider, IBsyncAuthority<TDocument>, IBsyncAuthority<TDocument>>? DecorateAuthority { get; init; }
}
