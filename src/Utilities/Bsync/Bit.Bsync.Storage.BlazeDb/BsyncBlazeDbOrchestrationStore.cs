using System.Globalization;
using Bit.BlazeDb;

namespace Bit.Bsync;

/// <summary>
/// Transactional account-scoped orchestration metadata (attachment cache entries, transfer jobs, workflow state, leases,
/// read models) in a Bit.BlazeDb database, in the <c>bsync_orchestration</c> table that
/// <see cref="BitBsyncStorageBlazeDb.AddBsyncOrchestrationTables"/> registers. Several accounts may share a database, and
/// so may Bsync's replica tables and the application's own. Every acknowledged write is flushed to storage first; a flush
/// that fails is taken back. Network calls never run in these transactions.
/// </summary>
/// <remarks>
/// The store does not own the database: dispose the database after the store. As with every BlazeDb database, one tab or
/// process holds it at a time; a read-only replica is refused (<c>blocked</c>).
/// </remarks>
public sealed class BsyncBlazeDbOrchestrationStore : IBsyncOrchestrationFeatureStore
{
    private const int MinimumVersion = 1;
    private const int MaximumVersion = 3;
    private const char Separator = '\u001f';

    private readonly BlazeDbDatabase _database;
    private readonly BlazeDbTable<string, BsyncBlazeDbOrchestrationRow> _rows;
    private readonly SemaphoreSlim _gate;
    private readonly string _account;
    private readonly TimeProvider _time;
    private bool _disposed;

    private BsyncBlazeDbOrchestrationStore(BlazeDbDatabase database, BlazeDbTable<string, BsyncBlazeDbOrchestrationRow> rows, string account, TimeProvider time)
    {
        _database = database;
        _rows = rows;
        _gate = BsyncBlazeDbGate.Of(database);
        _account = account;
        _time = time;
    }

    /// <summary>
    /// Opens the metadata of <paramref name="account"/> in <paramref name="database"/>, which must have been opened with
    /// <see cref="BitBsyncStorageBlazeDb.AddBsyncOrchestrationTables"/>, recording the table's version on first use.
    /// </summary>
    /// <exception cref="BsyncLocalStoreUnavailableException">
    /// The table was written by a newer version (<c>outdated</c>; nothing was changed), or the database is a read-only
    /// replica (<c>blocked</c>).
    /// </exception>
    public static async Task<BsyncBlazeDbOrchestrationStore> OpenAsync(
        BlazeDbDatabase database,
        BsyncAccountScope account,
        TimeProvider? timeProvider = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(account);
        if (database.IsReadOnly)
        {
            throw new BsyncLocalStoreUnavailableException("blocked", "The BlazeDb database is a read-only replica; orchestration metadata needs the writer's database.");
        }

        BlazeDbTable<string, BsyncBlazeDbOrchestrationRow> rows;
        try
        {
            rows = database.GetTable(BsyncBlazeDbOrchestrationRow.Table);
        }
        catch (BlazeDbException error)
        {
            throw new InvalidOperationException(
                "The BlazeDb database has no Bsync orchestration table. Register it where the database is opened: " +
                "new BlazeDbDatabaseOptions { ... }.AddBsyncOrchestrationTables().", error);
        }

        var store = new BsyncBlazeDbOrchestrationStore(database, rows, account.StorageKey, timeProvider ?? TimeProvider.System);
        await store.WriteAsync(
            changes =>
            {
                if (store.Version() is null)
                {
                    changes.Put(store.VersionRow(MinimumVersion));
                }

                return true;
            },
            cancellationToken).ConfigureAwait(false);
        return store;
    }

    /// <inheritdoc />
    public Task RequireFeatureVersionAsync(int version, CancellationToken cancellationToken = default)
    {
        if (version is < MinimumVersion or > MaximumVersion)
        {
            throw new BsyncLocalStoreUnavailableException("outdated", "Unsupported feature version; nothing was changed.");
        }

        return WriteAsync(
            changes =>
            {
                if (version > Version())
                {
                    changes.Put(VersionRow(version));
                }

                return true;
            },
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<BsyncOrchestrationRecord?> ReadAsync(string key, CancellationToken cancellationToken = default)
    {
        BsyncOrchestrationValidation.Key(key);
        return ReadAsync(() => _rows.Get(RowKey(_account, key)) is { } row ? Record(row) : null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncOrchestrationRecord>> ReadPageAsync(string prefix, string? afterKey, int limit, CancellationToken cancellationToken = default)
    {
        BsyncOrchestrationValidation.Page(prefix, afterKey, limit);
        return ReadAsync<IReadOnlyList<BsyncOrchestrationRecord>>(
            () =>
            {
                // Ordinal keyset pagination: start at the prefix, or just after afterKey when that sorts later.
                var from = afterKey is not null && string.CompareOrdinal(afterKey, prefix) >= 0
                    ? BlazeDbBound<(string, string)>.Exclusive((_account, afterKey))
                    : BlazeDbBound<(string, string)>.At((_account, prefix));
                return _rows.Range(BsyncBlazeDbOrchestrationRow.Indexes.ByName, from, BlazeDbBound<(string, string)>.Exclusive(AfterAccount(_account)))
                    .TakeWhile(row => row.Name.StartsWith(prefix, StringComparison.Ordinal))
                    .Take(limit)
                    .Select(Record)
                    .ToArray();
            },
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<bool> TryWriteAsync(IReadOnlyList<BsyncOrchestrationMutation> mutations, BsyncOrchestrationFence? fence = null, CancellationToken cancellationToken = default)
    {
        BsyncOrchestrationValidation.Batch(mutations, fence);
        return WriteAsync(
            changes =>
            {
                // The checks and the changes run in one in-memory transaction inside the database's turn, so nothing
                // interleaves between them: either every revision and the fence match and all changes apply, or none do.
                if (fence is not null
                    && (_rows.Get(RowKey(_account, fence.Key)) is not { } lease
                        || !string.Equals(lease.Payload, fence.Token, StringComparison.Ordinal)
                        || lease.ExpiresAt is not { } expiry
                        || expiry <= _time.GetUtcNow().ToUnixTimeMilliseconds()))
                {
                    return false;
                }

                foreach (var mutation in mutations)
                {
                    if (!string.Equals(_rows.Get(RowKey(_account, mutation.Key))?.Revision, mutation.ExpectedRevision, StringComparison.Ordinal))
                    {
                        return false;
                    }
                }

                foreach (var mutation in mutations)
                {
                    var key = RowKey(_account, mutation.Key);
                    if (mutation.Payload is null)
                    {
                        changes.Delete(key);
                    }
                    else
                    {
                        changes.Put(new BsyncBlazeDbOrchestrationRow
                        {
                            Key = key,
                            Account = _account,
                            Name = mutation.Key,
                            Revision = Guid.NewGuid().ToString("N"),
                            Payload = mutation.Payload,
                            ExpiresAt = mutation.ExpiresAtUnixMilliseconds,
                        });
                    }
                }

                return true;
            },
            cancellationToken);
    }

    /// <inheritdoc />
    public Task DeleteAllAsync(CancellationToken cancellationToken = default) =>
        WriteAsync(
            changes =>
            {
                var keys = _rows.Range(BsyncBlazeDbOrchestrationRow.Indexes.ByName, BlazeDbBound<(string, string)>.At((_account, "")), BlazeDbBound<(string, string)>.Exclusive(AfterAccount(_account)))
                    .Select(row => row.Key)
                    .ToList();
                foreach (var key in keys)
                {
                    changes.Delete(key);
                }

                return true;
            },
            cancellationToken);

    /// <summary>Marks the store closed; the database stays open (the application owns it).</summary>
    public ValueTask DisposeAsync()
    {
        _disposed = true;
        return ValueTask.CompletedTask;
    }

    private static string RowKey(string account, string name) => account + Separator + name;

    /// <summary>The first (account, name) after every name of <paramref name="account"/>: no account holds U+0000.</summary>
    private static (string, string) AfterAccount(string account) => (account + '\0', "");

    private static BsyncOrchestrationRecord Record(BsyncBlazeDbOrchestrationRow row) => new(row.Name, row.Revision, row.Payload, row.ExpiresAt);

    /// <summary>The table's version, checked on every operation: a newer one is refused without changing anything.</summary>
    private int? Version()
    {
        if (_rows.Get(RowKey("", "version")) is not { } row)
        {
            return null;
        }

        if (!int.TryParse(row.Payload, NumberStyles.None, CultureInfo.InvariantCulture, out var version) || version is < MinimumVersion or > MaximumVersion)
        {
            throw new BsyncLocalStoreUnavailableException("outdated", $"The BlazeDb orchestration table was written by a newer Bsync (version '{row.Payload}'); nothing was changed.");
        }

        return version;
    }

    private BsyncBlazeDbOrchestrationRow VersionRow(int version) => new()
    {
        Key = RowKey("", "version"),
        Account = "",
        Name = "version",
        Revision = Guid.NewGuid().ToString("N"),
        Payload = version.ToString(CultureInfo.InvariantCulture),
    };

    private async Task<T> ReadAsync<T>(Func<T> read, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _ = Version();
            return read();
        }
        catch (ObjectDisposedException error) when (error.ObjectName != GetType().FullName)
        {
            throw Closed(error);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Runs <paramref name="write"/> as one transaction in the database's turn and waits until it is on storage. A failed
    /// flush is answered with a second transaction that puts every touched row back.
    /// </summary>
    private async Task<bool> WriteAsync(Func<Changes, bool> write, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var changes = new Changes(_rows);
            bool written;
            try
            {
                written = _database.RunInTransaction(() =>
                {
                    _ = Version();
                    return write(changes);
                });
            }
            catch (Exception error) when (Translate(error, committed: false) is { } translated)
            {
                throw translated;
            }

            if (!written || changes.IsEmpty)
            {
                return written;
            }

            try
            {
                // The commit is made: only the flush is left, and it is not abandoned half-way.
                await _database.FlushAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception error)
            {
                try
                {
                    _database.RunInTransaction(changes.Revert);
                }
                catch (Exception revertError)
                {
                    throw new BsyncLocalStoreUnavailableException(
                        "error",
                        "The BlazeDb database could not flush orchestration metadata, nor take it back: it stays in memory and reaches storage when a flush succeeds.",
                        new AggregateException(error, revertError));
                }

                throw Translate(error, committed: true)
                    ?? new BsyncLocalStoreUnavailableException("error", "The BlazeDb database could not flush orchestration metadata to storage; it was taken back.", error);
            }

            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    private Exception? Translate(Exception error, bool committed) => error switch
    {
        BsyncLocalStoreUnavailableException => null,
        BlazeDbStorageQuotaExceededException => new BsyncLocalStoreUnavailableException(
            "quota",
            committed
                ? "The storage quota is exhausted: orchestration metadata could not be flushed and was taken back."
                : "The storage quota is exhausted; nothing was committed.",
            error),
        BlazeDbDatabaseLockedException => new BsyncLocalStoreUnavailableException(
            "blocked",
            "This tab or process no longer holds the BlazeDb database's writer lock (another one took it over); nothing was committed.",
            error),
        ObjectDisposedException disposed when disposed.ObjectName != GetType().FullName => Closed(error),
        _ => null,
    };

    private static BsyncLocalStoreUnavailableException Closed(Exception error) =>
        new("closed", "The BlazeDb database the orchestration metadata lives in was closed.", error);

    /// <summary>The rows one write touched and what they held before, so a failed flush can put them back.</summary>
    private sealed class Changes(BlazeDbTable<string, BsyncBlazeDbOrchestrationRow> rows)
    {
        private readonly Dictionary<string, BsyncBlazeDbOrchestrationRow?> _before = new(StringComparer.Ordinal);

        public bool IsEmpty => _before.Count == 0;

        public void Put(BsyncBlazeDbOrchestrationRow row)
        {
            _before.TryAdd(row.Key, rows.Get(row.Key));
            rows.Upsert(row);
        }

        public void Delete(string key)
        {
            if (rows.TryGet(key, out var old))
            {
                _before.TryAdd(key, old);
                rows.Delete(key);
            }
        }

        public void Revert()
        {
            foreach (var (key, old) in _before)
            {
                if (old is null)
                {
                    rows.Delete(key);
                }
                else
                {
                    rows.Upsert(old);
                }
            }
        }
    }
}
