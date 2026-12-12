using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace Bit.Bsync;

/// <summary>
/// The hint streams of one commit notifier, keyed by scope (P3). The hub subscribes to the notifier once, so a commit
/// wakes only the streams of its own scope, instead of every stream running its own handler on every commit, and opening
/// or closing a stream costs O(1) instead of copying the notifier's whole handler list.
/// </summary>
internal sealed class BsyncHintHub
{
    private static readonly ConditionalWeakTable<IBsyncCommitNotifier, BsyncHintHub> Hubs = new();

    private readonly ConcurrentDictionary<string, Bucket> _scopes = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();
    private long _next;

    private BsyncHintHub()
    {
    }

    /// <summary>The hub of <paramref name="notifier"/>, created (and subscribed to it) on first use.</summary>
    public static BsyncHintHub For(IBsyncCommitNotifier notifier) => Hubs.GetValue(notifier, static source =>
    {
        var hub = new BsyncHintHub();
        source.Committed += hub.OnCommitted;
        return hub;
    });

    /// <summary>The number of scopes with at least one open stream (for tests).</summary>
    internal int ScopeCount => _scopes.Count;

    /// <summary>
    /// Calls <paramref name="signal"/> after every commit in <paramref name="scope"/> until the result is disposed. With a
    /// <paramref name="principal"/>, a commit that names its principals wakes the stream only when it names this one.
    /// </summary>
    public IDisposable Subscribe(string scope, string? principal, Action signal)
    {
        var id = Interlocked.Increment(ref _next);
        lock (_gate)
        {
            var bucket = _scopes.GetOrAdd(scope, static _ => new Bucket());
            (principal is null ? bucket.Everyone : bucket.ByPrincipal.GetOrAdd(principal, static _ => new ConcurrentDictionary<long, Action>()))[id] = signal;
            bucket.Count++;
        }

        return new Subscription(this, scope, principal, id);
    }

    private void OnCommitted(BsyncAuthorityCommit commit)
    {
        if (!_scopes.TryGetValue(commit.Scope, out var bucket))
        {
            return;
        }

        foreach (var signal in bucket.Everyone.Values)
        {
            signal();
        }

        if (commit.Principals is { } principals)
        {
            // P3: only the streams of principals that could read a changed document, so the rest of the tenant neither
            // pulls in vain nor learns when others' documents change.
            foreach (var principal in principals)
            {
                if (bucket.ByPrincipal.TryGetValue(principal, out var streams))
                {
                    foreach (var signal in streams.Values)
                    {
                        signal();
                    }
                }
            }

            return;
        }

        foreach (var streams in bucket.ByPrincipal.Values)
        {
            foreach (var signal in streams.Values)
            {
                signal();
            }
        }
    }

    private void Unsubscribe(string scope, string? principal, long id)
    {
        lock (_gate)
        {
            if (!_scopes.TryGetValue(scope, out var bucket))
            {
                return;
            }

            bool removed;
            if (principal is null)
            {
                removed = bucket.Everyone.TryRemove(id, out _);
            }
            else
            {
                removed = bucket.ByPrincipal.TryGetValue(principal, out var streams) && streams.TryRemove(id, out _);
                if (removed && streams!.IsEmpty)
                {
                    bucket.ByPrincipal.TryRemove(principal, out _);
                }
            }

            if (removed && --bucket.Count == 0)
            {
                _scopes.TryRemove(scope, out _);
            }
        }
    }

    /// <summary>The streams of one scope: those without a principal, and those of each principal.</summary>
    private sealed class Bucket
    {
        public ConcurrentDictionary<long, Action> Everyone { get; } = new();

        public ConcurrentDictionary<string, ConcurrentDictionary<long, Action>> ByPrincipal { get; } = new(StringComparer.Ordinal);

        /// <summary>Open streams in this scope; changed under the hub's lock.</summary>
        public int Count { get; set; }
    }

    private sealed class Subscription(BsyncHintHub hub, string scope, string? principal, long id) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                hub.Unsubscribe(scope, principal, id);
            }
        }
    }
}
