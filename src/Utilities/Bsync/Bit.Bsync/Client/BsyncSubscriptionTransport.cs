using System.Text.Json;

namespace Bit.Bsync;

/// <summary>
/// The transport of a collection that replicates by sync rules (C1): it pulls each subscription in turn, keeping each one's
/// checkpoint inside the replica's single checkpoint, and evicts a dropped subscription by pulling it as leaving. Against a
/// collection without rules, with no subscriptions, it passes requests through unchanged.
/// </summary>
/// <remarks>
/// When the server resets the replica, the reset starts every subscription the replica holds over from the start rather
/// than from an empty checkpoint, so the subscriptions survive it (and an application restart before it completes).
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
/// <param name="inner">The server transport.</param>
/// <param name="subscriptions">The subscriptions.</param>
public sealed class BsyncSubscriptionTransport<TDocument>(IBsyncTransport<TDocument> inner, BsyncSubscriptions subscriptions) : IBsyncTransport<TDocument>
    where TDocument : class, IBsyncEntity
{
    private const string Prefix = "bsync-rules:";

    /// <summary>The account whose replica this transport serves; its subscriptions are kept apart from other accounts'.</summary>
    internal string? Account { get; init; }

    /// <inheritdoc />
    public async Task<BsyncPullResult<TDocument>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default)
    {
        var state = Decode(request.Since);
        List<BsyncSubscription> held = [.. state.Buckets.Where(b => !b.Leaving).Select(b => b.Subscription)];
        // What the stored checkpoint holds is known from the first pull of a replica on (also after a restart), so additions
        // are checked against it from then on; additions beyond the cap made before are refused (BsyncSubscriptions.Refused).
        subscriptions.Held(Account, held);
        var desired = subscriptions.Desired(Account, held);
        if (desired.Count > BsyncSubscriptions.MaxSubscriptions)
        {
            // Reached only by a replica stored by an older version that holds more itself: the server would refuse the pull,
            // so say why instead.
            throw new InvalidOperationException($"The replica would hold {desired.Count} subscriptions; a collection's replica holds at most {BsyncSubscriptions.MaxSubscriptions}. Unsubscribe some first.");
        }

        if (desired.Count == 0 && state.Buckets.Count == 0)
        {
            // An emptied state of this transport is not a checkpoint the server issued: pull unsubscribed, from the start.
            return await inner.PullAsync(IsOwn(request.Since) ? request with { Since = BsyncCheckpoint.Start } : request, cancellationToken).ConfigureAwait(false);
        }

        // Reconcile: new subscriptions start from the beginning; dropped ones are pulled as leaving. A leaving pull keeps the
        // subscription's checkpoint, so the server can tell whether the replica missed deletes it can no longer name.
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
            bucket.Done = false;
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
            // The caller may not hold this subscription (any more): stop asking for it. Documents it brought must go, and
            // only a resnapshot knows which, so a subscription that brought any (held, or being left after it was held)
            // resets the replica.
            subscriptions.Refuse(Account, next.Subscription);
            state.Buckets.Remove(next);
            if (next.Checkpoint is not null)
            {
                throw Restart(new BsyncResetRequiredException("A subscription is no longer allowed.", BsyncResetReasons.ScopeChanged), state);
            }

            subscriptions.Held(Account, [.. state.Buckets.Where(b => !b.Leaving).Select(b => b.Subscription)]);
            return new BsyncPullResult<TDocument>([], Encode(state), HasMore: state.Buckets.Any(b => !b.Done));
        }
        catch (BsyncResetRequiredException required)
        {
            throw Restart(required, state);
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

        subscriptions.Held(Account, [.. state.Buckets.Where(b => !b.Leaving).Select(b => b.Subscription)]);
        return result with { Checkpoint = Encode(state), HasMore = state.Buckets.Any(b => !b.Done) };
    }

    // The checkpoint a reset starts over from: every subscription the replica keeps, each from the start. Subscriptions
    // being left are dropped, since the snapshot after the reset no longer brings their documents.
    private BsyncResetRequiredException Restart(BsyncResetRequiredException required, BsyncSubscriptionState state)
    {
        var kept = state.Buckets.Where(b => !b.Leaving).Select(b => new BsyncSubscriptionBucket { Subscription = b.Subscription }).ToList();
        required.Restart = kept.Count == 0 ? BsyncCheckpoint.Start : Encode(new BsyncSubscriptionState { Buckets = kept });
        subscriptions.Held(Account, [.. kept.Select(b => b.Subscription)]);
        return required;
    }

    /// <inheritdoc />
    public Task<BsyncPushResult<TDocument>> PushAsync(BsyncPushRequest<TDocument> request, CancellationToken cancellationToken = default) =>
        inner.PushAsync(request, cancellationToken);

    /// <inheritdoc />
    public IAsyncEnumerable<BsyncStreamEvent<TDocument>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) =>
        inner.StreamAsync(since, cancellationToken);

    private static bool IsOwn(BsyncCheckpoint checkpoint) => checkpoint.Value?.StartsWith(Prefix, StringComparison.Ordinal) == true;

    private static BsyncSubscriptionState Decode(BsyncCheckpoint checkpoint) =>
        IsOwn(checkpoint) && checkpoint.Value is { } value
            ? JsonSerializer.Deserialize(value[Prefix.Length..], BsyncSubscriptionJson.Default.BsyncSubscriptionState) ?? new BsyncSubscriptionState()
            : new BsyncSubscriptionState();

    private static BsyncCheckpoint Encode(BsyncSubscriptionState state) => new(Prefix + JsonSerializer.Serialize(state, BsyncSubscriptionJson.Default.BsyncSubscriptionState));
}
