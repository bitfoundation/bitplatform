
namespace Bit.Bsync;

/// <summary>
/// The server side of the protocol for one collection (docs/protocol.md §4 and §6). Implementations
/// must pass the cases in <c>Bit.Bsync.Testing.AuthorityConformance</c> (in this package).
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public interface IBsyncAuthority<TDocument>
    where TDocument : class, IBsyncEntity
{
    /// <summary>The limits this authority enforces.</summary>
    BsyncAuthorityLimits Limits { get; }

    /// <summary>Serves the next page of the caller's feed.</summary>
    /// <exception cref="BsyncResetRequiredException">The checkpoint cannot be served.</exception>
    /// <exception cref="BsyncProtocolException">The request is malformed.</exception>
    Task<BsyncPullResult<TDocument>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default);

    /// <summary>Decides each operation and returns one outcome per operation, in order.</summary>
    /// <exception cref="BsyncTransportException">The request exceeds <see cref="Limits"/> (<c>payload-too-large</c>).</exception>
    Task<BsyncPushResult<TDocument>> PushAsync(BsyncCallContext context, BsyncPushRequest<TDocument> request, CancellationToken cancellationToken = default);
}
