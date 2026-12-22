
namespace Bit.Bsync;

/// <summary>
/// How a case wants the authority under test configured. A driver must apply every member it is given; members
/// left <see langword="null"/> mean "no hook".
/// </summary>
public sealed class BsyncAuthorityConformanceOptions
{
    /// <summary>The physical clock the authority validates origin timestamps against.</summary>
    public required IBsyncPhysicalClock Clock { get; init; }

    /// <summary>How far an origin timestamp may be ahead of <see cref="Clock"/>. Default five minutes.</summary>
    public TimeSpan MaxClockSkew { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>Application validation: an error code rejects the operation permanently.</summary>
    public Func<BsyncCallContext, BsyncPushOperation<BsyncConformanceDocument>, BsyncConformanceDocument?, string?>? Validator { get; init; }

    /// <summary>Read authorization: documents the caller may not read are withheld.</summary>
    public Func<BsyncCallContext, BsyncConformanceDocument, bool>? CanRead { get; init; }

    /// <summary>A fingerprint of what the caller may see, bound into checkpoints.</summary>
    public Func<BsyncCallContext, string>? ScopeFingerprint { get; init; }

    /// <summary>Read membership: who may read a document (ADR-015). Set together with <see cref="PrincipalKey"/>.</summary>
    public Func<BsyncConformanceDocument, IEnumerable<string>>? Readers { get; init; }

    /// <summary>The caller's principal key for <see cref="Readers"/>.</summary>
    public Func<BsyncCallContext, string?>? PrincipalKey { get; init; }

    /// <summary>Declarative sync rules (C1) instead of <see cref="Readers"/> and <see cref="PrincipalKey"/>.</summary>
    public BsyncRules<BsyncConformanceDocument>? Rules { get; init; }

    /// <summary>Largest document accepted on push, in UTF-8 bytes of its JSON (P2); <see langword="null"/> keeps the default.</summary>
    public int? MaxDocumentBytes { get; init; }

    /// <summary>Most document bytes in one pull page (P2); <see langword="null"/> keeps the default.</summary>
    public int? MaxPageBytes { get; init; }

    /// <summary>Authorization for writes that change a document's readers (A5).</summary>
    public Func<BsyncCallContext, BsyncReaderChange<BsyncConformanceDocument>, bool>? CanChangeReaders { get; init; }

    /// <summary>
    /// Application logic run for every write that passed the protocol checks, in the authority's transaction (ADR-014, D8).
    /// It may call the authority's publisher (<see cref="BsyncAuthorityUnderTest.Publisher"/>) with the write's
    /// <see cref="BsyncWriteContext{TDocument}.Transaction"/>.
    /// </summary>
    public IBsyncWriteHandler<BsyncConformanceDocument>? WriteHandler { get; init; }
}
