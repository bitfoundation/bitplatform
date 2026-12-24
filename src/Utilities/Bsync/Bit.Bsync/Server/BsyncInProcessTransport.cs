using System.Runtime.CompilerServices;

namespace Bit.Bsync;

/// <summary>
/// An <see cref="IBsyncTransport{TDocument}"/> that calls an <see cref="IBsyncAuthority{TDocument}"/> directly
/// in-process, with no network, on behalf of a fixed caller. Server-rendered hosts use it so in-process calls
/// go through the same authority and authorization as HTTP calls (I18).
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncInProcessTransport<TDocument> : IBsyncTransport<TDocument>
    where TDocument : class, IBsyncEntity
{
    private readonly IBsyncAuthority<TDocument> _authority;
    private readonly BsyncCallContext _context;

    /// <summary>Calls <paramref name="authority"/> as <paramref name="context"/> (anonymous by default).</summary>
    public BsyncInProcessTransport(IBsyncAuthority<TDocument> authority, BsyncCallContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(authority);
        _authority = authority;
        _context = context ?? BsyncCallContext.Anonymous;
    }

    /// <inheritdoc />
    public Task<BsyncPullResult<TDocument>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default) =>
        _authority.PullAsync(_context, request, cancellationToken);

    /// <inheritdoc />
    public Task<BsyncPushResult<TDocument>> PushAsync(BsyncPushRequest<TDocument> request, CancellationToken cancellationToken = default) =>
        _authority.PushAsync(_context, request, cancellationToken);

    /// <inheritdoc />
    public async IAsyncEnumerable<BsyncStreamEvent<TDocument>> StreamAsync(
        BsyncCheckpoint since,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // Live notifications are not implemented; callers use checkpoint pulls.
        await Task.CompletedTask.ConfigureAwait(false);
        throw new NotSupportedException("Live streaming is not implemented for the in-process transport.");
#pragma warning disable CS0162 // Unreachable code: required to satisfy the iterator's yield contract.
        yield break;
#pragma warning restore CS0162
    }
}
