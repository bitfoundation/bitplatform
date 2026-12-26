using Microsoft.Extensions.Logging;
using Npgsql;

namespace Bit.Bsync;

/// <summary>
/// Carries commit hints between the server processes of one PostgreSQL database for an authority that is not this package's
/// own, over <c>LISTEN</c>/<c>NOTIFY</c>. One connection listens for all collections, from the first subscription on.
/// </summary>
internal sealed class BsyncPostgreSqlCommitRelay(NpgsqlDataSource source, string channel, ILogger? logger) : IBsyncCommitRelay, IAsyncDisposable
{
    private readonly string _instance = Guid.NewGuid().ToString("N");
    private readonly CancellationTokenSource _stopping = new();
    private readonly Lock _gate = new();
    private readonly List<Subscription> _subscriptions = [];
    private HashSet<string>? _pending;
    private Task _notifying = Task.CompletedTask;
    private Task _listening = Task.CompletedTask;
    private bool _started;
    private bool _disposed;

    /// <inheritdoc />
    public void Publish(string collection, string scope)
    {
        var payload = BsyncPostgreSqlCommitChannel.Payload(_instance, collection, scope);
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            if (_pending is not null)
            {
                _pending.Add(payload);
                return;
            }

            _pending = new HashSet<string>(StringComparer.Ordinal) { payload };
            _notifying = Task.Run(FlushAsync);
        }
    }

    /// <inheritdoc />
    public IDisposable Subscribe(string collection, Action<string> committed)
    {
        ArgumentNullException.ThrowIfNull(collection);
        ArgumentNullException.ThrowIfNull(committed);
        var subscription = new Subscription(this, collection, committed);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _subscriptions.Add(subscription);
            if (!_started)
            {
                _started = true;
                _listening = Task.Run(() => BsyncPostgreSqlCommitChannel.ListenAsync(source, channel, Receive, $"channel {channel}", logger, _stopping.Token));
            }
        }

        return subscription;
    }

    /// <summary>Stops listening and sends the pending notifications.</summary>
    public async ValueTask DisposeAsync()
    {
        Task notifying;
        Task listening;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            (notifying, listening) = (_notifying, _listening);
        }

        await _stopping.CancelAsync().ConfigureAwait(false);
        await listening.ConfigureAwait(false);
        await notifying.ConfigureAwait(false);
        _stopping.Dispose();
    }

    private void Receive(string payload)
    {
        if (BsyncPostgreSqlCommitChannel.Read(payload, _instance) is not { } commit)
        {
            return;
        }

        Subscription[] subscriptions;
        lock (_gate)
        {
            subscriptions = [.. _subscriptions.Where(subscription => subscription.Collection == commit.Collection)];
        }

        foreach (var subscription in subscriptions)
        {
            try
            {
                subscription.Committed(commit.Scope);
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                logger?.LogWarning(error, "A Bsync commit subscriber failed.");
            }
        }
    }

    private async Task FlushAsync()
    {
        await Task.Delay(BsyncPostgreSqlCommitChannel.NotifyDelay).ConfigureAwait(false);
        string[] payloads;
        lock (_gate)
        {
            payloads = [.. _pending!];
            _pending = null;
        }

        try
        {
            await BsyncPostgreSqlCommitChannel.NotifyAsync(source, channel, payloads).ConfigureAwait(false);
        }
        catch (Exception error) when (error is NpgsqlException or IOException or TimeoutException or InvalidOperationException)
        {
            // Hints are best effort (I13): the other servers' poll finds the commits.
            logger?.LogWarning(error, "Bsync could not announce commits to other instances on channel {Channel}.", channel);
        }
    }

    private sealed class Subscription(BsyncPostgreSqlCommitRelay relay, string collection, Action<string> committed) : IDisposable
    {
        public string Collection => collection;

        public Action<string> Committed => committed;

        public void Dispose()
        {
            lock (relay._gate)
            {
                relay._subscriptions.Remove(this);
            }
        }
    }
}
