using Microsoft.Extensions.Logging.Abstractions;

namespace Bit.Bsync;

/// <summary>
/// A query that keeps its results current (D5). It re-runs only when a change can affect it: a changed document it
/// shows, or a changed document that now matches its filter or index range (checked by reading just the changed
/// documents), or a change whose records are unknown. With <see cref="BsyncQuery{TDocument}.Skip"/> any change re-runs it:
/// a document skipped before the page that is deleted or stops matching shifts the page. A burst of changes while a
/// re-run is under way leads to one more. A change is judged against published results only: while a run (the first, a
/// <see cref="RefreshAsync"/> or a re-run) is in flight, it may have read a document before the change, so the change waits
/// for that run to publish and then re-runs the query if the published results show the document.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
/// <example>
/// <code>
/// await using var open = new BsyncLiveQuery&lt;Note&gt;(notes, new BsyncQuery&lt;Note&gt; { Where = n =&gt; !n.Done, Limit = 50 });
/// open.Changed += () =&gt; InvokeAsync(StateHasChanged);
/// await open.StartAsync();
/// // open.Results
/// </code>
/// </example>
public sealed class BsyncLiveQuery<TDocument> : IAsyncDisposable
    where TDocument : class, IBsyncEntity
{
    /// <summary>Above this many changed ids (64), a change re-runs the query instead of reading the changed documents.</summary>
    public static int MaxProbe { get; } = 64;

    private readonly IBsyncCollection<TDocument> _collection;
    private readonly BsyncQuery<TDocument> _query;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IDisposable? _subscription;
    private HashSet<string> _shown = new(StringComparer.Ordinal);
    private int _dirty;
    private int _running;
    private volatile bool _disposed;

    /// <summary>Creates the query; call <see cref="StartAsync"/> to run it and start listening.</summary>
    public BsyncLiveQuery(IBsyncCollection<TDocument> collection, BsyncQuery<TDocument>? query = null)
    {
        _collection = collection ?? throw new ArgumentNullException(nameof(collection));
        _query = query ?? new BsyncQuery<TDocument>();
    }

    /// <summary>The latest results (empty before <see cref="StartAsync"/> completes).</summary>
    public IReadOnlyList<TDocument> Results { get; private set; } = [];

    /// <summary>How many times the query ran (diagnostics and tests).</summary>
    public int Runs { get; private set; }

    /// <summary>The last failure of a background re-run, if any; the previous results stay.</summary>
    public Exception? Error { get; private set; }

    /// <summary>
    /// Raised after <see cref="Results"/> changed (or a re-run failed). May run on any thread. A handler that throws does
    /// not stop the other handlers or later re-runs. Not raised after <see cref="DisposeAsync"/>.
    /// </summary>
    public event Action? Changed;

    /// <summary>Runs the query and starts following changes.</summary>
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (Volatile.Read(ref _subscription) is null)
        {
            var subscription = _collection.Subscribe(OnChanged);
            // Two concurrent starts keep one subscription, and a dispose that raced this start still releases it.
            if (Interlocked.CompareExchange(ref _subscription, subscription, null) is not null)
            {
                subscription.Dispose();
            }
            else if (_disposed)
            {
                Interlocked.Exchange(ref _subscription, null)?.Dispose();
            }
        }

        await RefreshAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Runs the query now, whatever changed.</summary>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var results = await _collection.QueryAsync(_query, cancellationToken).ConfigureAwait(false);
            Results = results;
            _shown = results.Select(d => d.Id).ToHashSet(StringComparer.Ordinal);
            Runs++;
            Error = null;
        }
        finally
        {
            _gate.Release();
        }

        RaiseChanged();
    }

    private void RaiseChanged()
    {
        if (!_disposed)
        {
            BsyncHandlers.Raise(Changed, NullLogger.Instance, "live query", nameof(Changed));
        }
    }

    private void OnChanged(BsyncChange change)
    {
        if (_disposed)
        {
            return;
        }

        // Queued before it is flagged, so a drainer woken by the flag finds it (a drainer that already emptied the queue sees
        // the flag afterwards and drains again).
        Pending.Enqueue(change);
        Interlocked.Exchange(ref _dirty, 1);
        if (Interlocked.CompareExchange(ref _running, 1, 0) == 0)
        {
            _ = Task.Run(DrainAsync);
        }
    }

    private System.Collections.Concurrent.ConcurrentQueue<BsyncChange> Pending { get; } = new();

    // One re-evaluation at a time; changes that arrive meanwhile are evaluated together afterwards.
    private async Task DrainAsync()
    {
        var batch = new List<BsyncChange>();
        while (true)
        {
            try
            {
                Interlocked.Exchange(ref _dirty, 0);
                while (Pending.TryDequeue(out var more))
                {
                    batch.Add(more);
                }

                try
                {
                    if (!_disposed && batch.Count > 0 && await AffectsAsync(batch).ConfigureAwait(false))
                    {
                        await RefreshAsync().ConfigureAwait(false);
                    }
                }
                catch (Exception error) when (error is not OutOfMemoryException)
                {
                    Error = error;
                    RaiseChanged();
                }
            }
            finally
            {
                // Whatever happened, a later change must be able to start the next drain.
                batch.Clear();
                Interlocked.Exchange(ref _running, 0);
            }

            if (Volatile.Read(ref _dirty) == 0 || Interlocked.CompareExchange(ref _running, 1, 0) != 0)
            {
                return;
            }
        }
    }

    /// <summary>Whether one of <paramref name="changes"/> can change the results.</summary>
    private async Task<bool> AffectsAsync(List<BsyncChange> changes)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var change in changes)
        {
            if (change.IsUnknown)
            {
                return true;
            }

            ids.UnionWith(change.Ids);
        }

        if (ids.Count > MaxProbe)
        {
            return true;
        }

        if (_query.Skip > 0 && ids.Count > 0)
        {
            // A skipped document that was deleted or stopped matching shifts the page, and nothing tells it from one that
            // never matched.
            return true;
        }

        // Judged against published results: a run in flight may have read a changed document before this change, and
        // publishes it only afterwards. The gate waits for it, so the shown ids include what it read; a run that starts
        // after this evaluation reads the change itself.
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (ids.Overlaps(_shown))
            {
                return true;
            }

            // A document not shown matters only if it now matches the filter or index range (it may enter the page).
            foreach (var id in ids)
            {
                // A probe is not a read the user saw: it must not move a server-connected collection's write base.
                var probed = _collection is IBsyncProbeReader<TDocument> probe
                    ? await probe.ProbeAsync(id, CancellationToken.None).ConfigureAwait(false)
                    : await _collection.GetAsync(id).ConfigureAwait(false);
                if (probed is { } document && _query.Matches(document))
                {
                    return true;
                }
            }

            return false;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        _disposed = true;
        Interlocked.Exchange(ref _subscription, null)?.Dispose();
        return ValueTask.CompletedTask;
    }
}
