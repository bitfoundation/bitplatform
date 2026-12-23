using System.Runtime.CompilerServices;

namespace Bit.Bsync;

/// <summary>
/// Refuses every request of an account that is no longer the signed-in one (I24). The builder's sessions switch account
/// lazily, so a session nobody used since the switch still replicates the previous account while a shared client may
/// already attach the next account's credentials: its pushes would land in the other account's scope and the other
/// account's pages in its replica. Before each request the signed-in account is resolved again; when it is another one,
/// nothing is sent and the previous account's replica is closed (its pending work stays in it for its next sign-in).
/// </summary>
/// <remarks>
/// It wraps the whole transport of the replica, sync-rule subscriptions included: its refusals are
/// <see cref="BsyncErrorCodes.AccountSwitched"/>, never <see cref="BsyncErrorCodes.Forbidden"/>, so no layer takes them for a
/// refused subscription (which would drop the subscription and reset the replica, purging the account's documents).
/// </remarks>
/// <param name="inner">The network transport of <paramref name="account"/>.</param>
/// <param name="account">The account the transport replicates for.</param>
/// <param name="signedIn">Resolves the signed-in account (<see cref="BsyncClientBuilder.UseAccount"/>).</param>
/// <param name="switched">Closes <paramref name="account"/>'s replica once another account is signed in.</param>
internal sealed class BsyncAccountGuardTransport<TDocument>(
    IBsyncTransport<TDocument> inner,
    string account,
    Func<CancellationToken, Task<string>> signedIn,
    Action<string> switched) : IBsyncTransport<TDocument>
    where TDocument : class, IBsyncEntity
{
    public async Task<BsyncPullResult<TDocument>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default)
    {
        await EnsureSignedInAsync(cancellationToken).ConfigureAwait(false);
        return await inner.PullAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<BsyncPushResult<TDocument>> PushAsync(BsyncPushRequest<TDocument> request, CancellationToken cancellationToken = default)
    {
        await EnsureSignedInAsync(cancellationToken).ConfigureAwait(false);
        return await inner.PushAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async IAsyncEnumerable<BsyncStreamEvent<TDocument>> StreamAsync(BsyncCheckpoint since, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await EnsureSignedInAsync(cancellationToken).ConfigureAwait(false);
        await foreach (var item in inner.StreamAsync(since, cancellationToken).ConfigureAwait(false))
        {
            yield return item;
        }
    }

    private async Task EnsureSignedInAsync(CancellationToken cancellationToken)
    {
        string current;
        try
        {
            current = await signedIn(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (error is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // Transient: a resolver that could not answer now (an identity provider out of reach) says nothing about the
            // account. Nothing is sent, and the session retries with backoff.
            throw new BsyncTransportException(BsyncErrorCodes.Unavailable, "The signed-in account could not be resolved; nothing was sent.", isTransient: true, innerException: error);
        }

        if (!string.Equals(current, account, StringComparison.Ordinal))
        {
            switched(account);

            // Not forbidden: the server refused nothing, so nothing may treat this as a refused subscription or scope.
            throw new BsyncTransportException(BsyncErrorCodes.AccountSwitched, "Another account is signed in; nothing of the previous account was sent, and its replication stopped.", isTransient: false);
        }
    }
}
