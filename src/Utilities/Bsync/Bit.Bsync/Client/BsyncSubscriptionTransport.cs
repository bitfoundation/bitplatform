using System.Text.Json;

namespace Bit.Bsync;

/// <summary>
/// The transport of a collection that replicates by sync rules (C1): it pulls each subscription in turn, keeping each one's
/// checkpoint inside the replica's single checkpoint, and evicts a dropped subscription by pulling it as leaving. Against a
/// collection without rules, with no subscriptions, it passes requests through unchanged.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
/// <param name="inner">The server transport.</param>
/// <param name="subscriptions">The subscriptions.</param>
public sealed class BsyncSubscriptionTransport<TDocument>(IBsyncTransport<TDocument> inner, BsyncSubscriptions subscriptions) : IBsyncTransport<TDocument>
    where TDocument : class, IBsyncEntity
{
    private const string Prefix = "bsync-rules:";

    /// <inheritdoc />
    public async Task<BsyncPullResult<TDocument>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default)
    {
        var state = Decode(request.Since);
        var desired = subscriptions.Desired([.. state.Buckets.Where(b => !b.Leaving).Select(b => b.Subscription)]);
        if (desired.Count == 0 && state.Buckets.Count == 0)
        {
            return await inner.PullAsync(request, cancellationToken).ConfigureAwait(false);
        }

        // Reconcile: new subscriptions start from the beginning; dropped ones are pulled as leaving, from the beginning.
        foreach (var subscription in desired)
        {
            if (state.Buckets.Find(b => b.Subscription == subscription) is { } bucket)
            {
                if (bucket.Leaving)
                {
                    bucket.Leaving = false;
                    bucket.Checkpoint = null;
                    bucket.Done = false;
                }
            }
            else
            {
                state.Buckets.Add(new BsyncSubscriptionBucket { Subscription = subscription });
            }
        }

        foreach (var bucket in state.Buckets.Where(b => !b.Leaving && !desired.Contains(b.Subscription)))
        {
            bucket.Leaving = true;
            bucket.Checkpoint = null;
            bucket.Done = false;
        }

        if (state.Buckets.Count == 0)
        {
            subscriptions.Held([]);
            return new BsyncPullResult<TDocument>([], Encode(state), HasMore: false);
        }

        if (state.Buckets.All(b => b.Done))
        {
            // A new round: every subscription is pulled until it has nothing more.
            state.Buckets.ForEach(b => b.Done = false);
        }

        // Leaving subscriptions first, so evictions are not delayed behind downloads.
        var next = state.Buckets.Where(b => !b.Done).OrderByDescending(b => b.Leaving).First();
        var others = state.Buckets.Where(b => b != next && !b.Leaving).Select(b => b.Subscription).ToList();
        BsyncPullResult<TDocument> result;
        try
        {
            result = await inner.PullAsync(
                request with { Since = new BsyncCheckpoint(next.Checkpoint), Subscription = next.Subscription, Also = others, Leaving = next.Leaving },
                cancellationToken).ConfigureAwait(false);
        }
        catch (BsyncTransportException error) when (error.ErrorCode == BsyncErrorCodes.Forbidden)
        {
            // The caller may not hold this subscription (any more): stop asking for it. Documents it brought must go,
            // and only a resnapshot knows which, so a subscription that was held resets the replica.
            subscriptions.Refuse(next.Subscription);
            state.Buckets.Remove(next);
            if (next.Checkpoint is not null && !next.Leaving)
            {
                throw new BsyncResetRequiredException("A subscription is no longer allowed.", BsyncResetReasons.ScopeChanged);
            }

            subscriptions.Held([.. state.Buckets.Where(b => !b.Leaving).Select(b => b.Subscription)]);
            return new BsyncPullResult<TDocument>([], Encode(state), HasMore: state.Buckets.Any(b => !b.Done));
        }

        next.Checkpoint = result.Checkpoint.Value;
        if (!result.HasMore)
        {
            next.Done = true;
            if (next.Leaving)
            {
                state.Buckets.Remove(next);
            }
        }

        subscriptions.Held([.. state.Buckets.Where(b => !b.Leaving).Select(b => b.Subscription)]);
        return result with { Checkpoint = Encode(state), HasMore = state.Buckets.Any(b => !b.Done) };
    }

    /// <inheritdoc />
    public Task<BsyncPushResult<TDocument>> PushAsync(BsyncPushRequest<TDocument> request, CancellationToken cancellationToken = default) =>
        inner.PushAsync(request, cancellationToken);

    /// <inheritdoc />
    public IAsyncEnumerable<BsyncStreamEvent<TDocument>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) =>
        inner.StreamAsync(since, cancellationToken);

    private static BsyncSubscriptionState Decode(BsyncCheckpoint checkpoint) =>
        checkpoint.Value is { } value && value.StartsWith(Prefix, StringComparison.Ordinal)
            ? JsonSerializer.Deserialize(value[Prefix.Length..], BsyncSubscriptionJson.Default.BsyncSubscriptionState) ?? new BsyncSubscriptionState()
            : new BsyncSubscriptionState();

    private static BsyncCheckpoint Encode(BsyncSubscriptionState state) => new(Prefix + JsonSerializer.Serialize(state, BsyncSubscriptionJson.Default.BsyncSubscriptionState));
}
