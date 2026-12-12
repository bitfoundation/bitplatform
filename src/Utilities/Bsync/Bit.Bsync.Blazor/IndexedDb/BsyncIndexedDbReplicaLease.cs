using Microsoft.JSInterop;

namespace Bit.Bsync;

/// <summary>
/// Exclusive ownership of replication for one replica across browser tabs, using the Web Locks API. Only
/// the holder should run the sync loop; other tabs keep reading and writing locally (the store's
/// optimistic commits keep them safe) and observe the owner's changes on their next read.
/// </summary>
/// <remarks>
/// The browser releases the lock when the holder disposes the lease or its tab closes or crashes, so a
/// stale owner cannot keep it. Ownership is an efficiency measure; correctness does not depend on it.
/// </remarks>
public sealed class BsyncIndexedDbReplicaLease : IAsyncDisposable
{
    private readonly IJSObjectReference _module;
    private readonly int _id;
    private int _released;

    private BsyncIndexedDbReplicaLease(IJSObjectReference module, int id)
    {
        _module = module;
        _id = id;
    }

    /// <summary>Tries to take the lease named <paramref name="name"/>; returns <see langword="null"/> if another tab holds it.</summary>
    /// <remarks>
    /// Cancellation never abandons the browser's answer (A7): a lock granted after cancellation was requested is released
    /// before <see cref="OperationCanceledException"/> is thrown, so another tab can still take the lease.
    /// </remarks>
    /// <exception cref="BsyncLocalStoreUnavailableException">Web Locks are unavailable or refused the request.</exception>
    public static async Task<BsyncIndexedDbReplicaLease?> TryAcquireAsync(IJSRuntime js, string name, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(js);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var module = await BsyncIndexedDbLocalStore<Placeholder>.ImportAsync(js, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var id = await BsyncIndexedDbLocalStore<Placeholder>.Call(() => module.InvokeAsync<int>("tryAcquireLease", CancellationToken.None, name)).ConfigureAwait(false);
        var lease = id == 0 ? null : new BsyncIndexedDbReplicaLease(module, id);
        if (lease is not null && cancellationToken.IsCancellationRequested)
        {
            await lease.DisposeAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }

        return lease;
    }

    /// <summary>Releases the lease so another tab can take it.</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _released, 1) == 0)
        {
            try
            {
                await _module.InvokeVoidAsync("releaseLease", _id).ConfigureAwait(false);
            }
            catch (JSDisconnectedException)
            {
                // The tab is closing; the browser releases the lock.
            }
        }
    }

    private sealed class Placeholder : IBsyncEntity
    {
        public string Id { get; set; } = string.Empty;

        public BsyncHlcTimestamp UpdatedAt { get; set; }

        public bool Deleted { get; set; }
    }
}
