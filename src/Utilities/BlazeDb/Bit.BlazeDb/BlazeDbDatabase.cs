namespace Bit.BlazeDb;

/// <summary>
/// A memory-first database instance. All live data resides in managed memory; reads never touch
/// storage. Writes are applied to memory synchronously and (when a storage backend is
/// configured) appended to a write-ahead log flushed in the background.
/// The engine assumes a single logical writer and no concurrent readers (Blazor WASM's
/// single-threaded model); mutations and snapshot serialization are briefly locked so the
/// background flusher stays consistent, but reads take no lock and must not overlap a write on
/// another thread. A multi-threaded host has to serialize all access itself.
/// </summary>
public sealed class BlazeDbDatabase : IAsyncDisposable
{
    private readonly Dictionary<string, IBlazeDbTableInternal> _tablesByName = new();
    private readonly Dictionary<BlazeDbTableDescriptor, IBlazeDbTableInternal> _tablesByDescriptor = new();
    private readonly List<IBlazeDbTableInternal> _tableList = [];
    private readonly IBlazeDbTxnOp[] _singleOpScratch = new IBlazeDbTxnOp[1];
    private readonly BlazeDbTable<string, BlazeDbMetaEntry> _meta;

    // Committed changes waiting to be handed to Changed subscribers once the write lock is released, kept
    // per thread: a commit is delivered on the thread that made it, and what its handlers throw surfaces
    // from that thread's write - never from another thread's, and never by making one thread wait for
    // another's handlers. The count spans every thread, so a write with nothing to deliver skips the
    // delivery path with one field read.
    private readonly ThreadLocal<PendingChanges> _pendingChanges = new(static () => new PendingChanges());
    private int _pendingChangeCount;
    private BlazeDbTransaction? _activeTransaction;
    private BlazeDbWalManager? _wal;
    private long _nextSeq;
    private volatile bool _disposed;
    private int _disposeState;
    // Completes once DisposeAsync has finished, its final flush included, so a cache that finds the
    // database disposed can wait for that flush before it opens the same storage again.
    private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal readonly object SyncRoot = new();

    private BlazeDbDatabase(BlazeDbDatabaseOptions options)
    {
        _meta = (BlazeDbTable<string, BlazeDbMetaEntry>)BlazeDbMetaTable.Descriptor.CreateTable(this);
        _tablesByName.Add(_meta.Name, _meta);
        _tablesByDescriptor.Add(BlazeDbMetaTable.Descriptor, _meta);
        _tableList.Add(_meta);
        foreach (var descriptor in options.Tables)
        {
            var table = descriptor.CreateTable(this);
            if (!_tablesByName.TryAdd(table.Name, table))
            {
                throw new BlazeDbException($"Duplicate table name '{table.Name}'.");
            }
            _tablesByDescriptor.Add(descriptor, table);
            _tableList.Add(table);
        }
    }

    /// <summary>
    /// Opens a database: creates tables, recovers persisted state (snapshot + WAL replay) when
    /// a storage backend is configured, starts the background flusher, and runs the migrations
    /// (<see cref="BlazeDbDatabaseOptions.AddMigration"/>) the database has not had yet.
    /// </summary>
    public static async ValueTask<BlazeDbDatabase> OpenAsync(BlazeDbDatabaseOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        var db = new BlazeDbDatabase(options) { IsReadOnly = options.ReadOnly };
        if (options.Storage is not null)
        {
            db._wal = await BlazeDbWalManager.OpenAsync(db, options, cancellationToken).ConfigureAwait(false);
            if (OperatingSystem.IsBrowser() && !db.IsReadOnly)
            {
                // A page that is hidden or unloaded right after a commit would otherwise lose it, the
                // flusher's next tick never coming; see BlazeDbPageLifecycle.
                BlazeDbPageLifecycle.Watch(db);
            }
        }
        if (!db.IsReadOnly && options.Migrations.Count > 0)
        {
            try
            {
                db.RunMigrations(options.Migrations);
            }
            catch
            {
                // What earlier migrations committed is flushed; the failed one left nothing behind.
                await db.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }
        return db;
    }

    /// <summary>
    /// Runs each migration whose version is above <see cref="UserVersion"/>, lowest first, every one in
    /// a transaction of its own that also records its version - so a migration either completes and is
    /// never run again, or fails and leaves the database at the version before it, to be retried on the
    /// next open.
    /// </summary>
    private void RunMigrations(IReadOnlyList<BlazeDbMigration> migrations)
    {
        foreach (var migration in migrations.OrderBy(m => m.Version))
        {
            if (migration.Version <= UserVersion)
            {
                continue;
            }
            RunInTransaction(() =>
            {
                migration.Migrate(this);
                SetUserVersion(migration.Version);
            });
        }
    }

    /// <summary>
    /// A number the application keeps with the data to say which shape it is in - 0 until something sets
    /// it. It is what <see cref="BlazeDbDatabaseOptions.AddMigration"/> compares against, the way SQLite's
    /// <c>user_version</c> or IndexedDB's version is used; the engine attaches no other meaning to it. It
    /// is stored in the database itself, so it travels with exports and is read back on every open.
    /// </summary>
    public long UserVersion =>
        _meta.TryGet(BlazeDbMetaTable.UserVersionKey, out var entry) ? entry.Value : 0;

    /// <summary>
    /// Records <paramref name="version"/> as the <see cref="UserVersion"/>. It is an ordinary write: inside
    /// a transaction it commits or rolls back with the transaction's other writes, which is how a
    /// migration and the version it reaches land together.
    /// </summary>
    public void SetUserVersion(long version)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(version);
        _meta.Upsert(new BlazeDbMetaEntry(BlazeDbMetaTable.UserVersionKey, version));
    }

    /// <summary>
    /// Writes the whole database - every table's rows, those of unregistered tables and the
    /// <see cref="UserVersion"/> included - to <paramref name="destination"/> as one self-checking file, for a
    /// backup to download or a copy to move elsewhere. <see cref="ImportAsync"/> turns the file back into a
    /// database on any storage backend. The rows are captured at once, under the write lock, so the file is
    /// one consistent state; writing it out happens afterwards, without holding anything.
    /// <para>
    /// The file is a snapshot in the engine's own format, guarded by a checksum: an export that is cut
    /// short or altered is refused on import rather than read in part. It is not encrypted - wrap the
    /// stream, or keep the file somewhere the data may live, if it is sensitive.
    /// </para>
    /// </summary>
    /// <exception cref="InvalidOperationException">A transaction is open: its writes are not yet committed, so there is no consistent state to capture.</exception>
    /// <exception cref="BlazeDbException">An earlier rollback could not undo a write, so memory may hold one the log never recorded (see <see cref="CheckpointAsync"/>, which refuses for the same reason).</exception>
    public async ValueTask ExportAsync(Stream destination, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);
        CheckDisposed();
        ReadOnlyMemory<byte> snapshot = default;
        lock (SyncRoot)
        {
            if (_activeTransaction is not null)
            {
                throw new InvalidOperationException(
                    "Cannot export while a transaction is active: its writes are not committed yet. Export once it ends.");
            }
            if (StorageUndoFailure is { } cause)
            {
                // An export is a snapshot like a checkpoint's, and an import makes it durable just the same.
                throw new BlazeDbException(
                    "Cannot export: an earlier rollback could not undo a write, so memory may hold one the log never " +
                    "recorded. Reopen the database from storage and export that.", cause);
            }
            if (_wal is null || IsReadOnly)
            {
                // Without storage, memory is the only copy there is. A replica's memory is the generation it last
                // loaded, while the files on storage are the writer's and move on without it, so it exports what it
                // has - and nothing can be changed in place on a replica that the log would not have held.
                snapshot = BlazeDbWalManager.BuildSnapshot(_tableList, lsn: 0, sizeHint: 64 * 1024);
            }
        }
        if (_wal is not null && !IsReadOnly)
        {
            // With storage, the export is what the log committed, as a checkpoint's snapshot is - not memory, which can
            // hold edits made in place and never saved (see BlazeDbWalManager.BuildCommittedSnapshotAsync).
            snapshot = await _wal.ExportAsync(cancellationToken).ConfigureAwait(false);
        }
        await destination.WriteAsync(snapshot, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a database on <paramref name="destination"/> from a file <see cref="ExportAsync"/> wrote;
    /// open it afterwards with <see cref="OpenAsync"/> as usual. The file's checksum is verified before
    /// anything is written. The destination must not hold a database already - remove one first with
    /// <see cref="DeleteAsync"/> - so an import never overwrites data by accident.
    /// </summary>
    /// <exception cref="BlazeDbCorruptDatabaseException">The file is not an export, or was truncated or altered.</exception>
    /// <exception cref="InvalidOperationException">The destination already holds a database.</exception>
    public static async ValueTask ImportAsync(Stream source, IBlazeDbStorage destination, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        // The file is verified in place and handed to the storage as it is, so it is held in memory once:
        // where it already is, for a memory stream, or in one buffer sized up front when the length is known.
        if (source is MemoryStream memory && memory.TryGetBuffer(out var segment))
        {
            var start = (int)Math.Min(memory.Position, segment.Count);
            await BlazeDbWalManager.ImportAsync(destination, segment.AsMemory(start, segment.Count - start), cancellationToken).ConfigureAwait(false);
            return;
        }
        using var buffer = source.CanSeek ? new MemoryStream(checked((int)Math.Max(0, source.Length - source.Position))) : new MemoryStream();
        await source.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        await BlazeDbWalManager.ImportAsync(destination, buffer.GetBuffer().AsMemory(0, (int)buffer.Length), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Removes a database from a storage backend. Every file when the backend can list them (see
    /// <see cref="IBlazeDbEnumerableStorage"/>), otherwise the manifest together with the snapshot
    /// and log it names. No database may be open on the backend while this runs.
    /// </summary>
    public static ValueTask DeleteAsync(IBlazeDbStorage storage, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(storage);
        return BlazeDbWalManager.DeleteAsync(storage, cancellationToken);
    }

    /// <summary>True when this instance is a read-only replica and refuses all mutations.</summary>
    public bool IsReadOnly { get; private init; }

    /// <summary>
    /// Brings the in-memory state up to what is on storage, picking up everything another tab has flushed.
    /// Intended for read-only replicas; the writer's own memory is already the newest copy.
    /// <para>
    /// While the writer has only appended to its log since the replica last loaded - no checkpoint in between -
    /// only the new log records are replayed onto the rows the replica holds, so the cost follows what changed
    /// rather than the size of the database: rows no record touched keep their objects. After a checkpoint, or
    /// whenever the log cannot be proven to continue the one the replica loaded, the state is rebuilt from storage
    /// (snapshot plus log replay), as on open. Either way the reload is all or nothing for a storage or checksum
    /// failure, and it only moves forward. Subscribers hear of it as a reset (<see cref="BlazeDbChangedEventArgs.IsReset"/>);
    /// re-query after reloading.
    /// </para>
    /// <para>
    /// Rows a replica hands out are the replica's own. One changed in place without a write is not repaired until a
    /// log record touches it or a checkpoint makes the next reload a full one - do not edit them.
    /// </para>
    /// </summary>
    /// <exception cref="InvalidOperationException">The database is the writer, or a transaction - a speculative one - is open.</exception>
    public async ValueTask ReloadAsync(CancellationToken cancellationToken = default)
    {
        CheckDisposed();
        if (!IsReadOnly)
        {
            // The writer's memory is the newest state there is; rebuilding it from storage would
            // silently drop every commit the flusher has not written yet.
            throw new InvalidOperationException(
                "ReloadAsync is for read-only replicas. This database holds the writer's state, " +
                "which is already newer than anything on storage.");
        }
        if (_wal is null)
        {
            return;
        }
        if (_activeTransaction is not null)
        {
            throw new InvalidOperationException("Cannot reload while a transaction is active.");
        }
        await _wal.ReloadAsync(cancellationToken).ConfigureAwait(false);
        lock (SyncRoot)
        {
            QueueChanges(new BlazeDbChangeCollector(isReset: true, reportsDatabase: true));
        }
        DeliverChanges();
    }

    /// <summary>
    /// Starts a speculative transaction on a read-only replica: writes made while it is open are applied to memory, rows
    /// and index entries alike, so the code inside reads them back - and are always rolled back. Nothing is ever journaled
    /// or written to storage, no change notification is raised, and once it ends (rolled back, disposed, or the database
    /// disposed) the replica holds exactly what it held before; <see cref="BlazeDbTransaction.Commit"/> rolls it back and throws.
    /// <para>
    /// It lets a replica tab work out what a write would change - to send it to the tab holding the writer lock, say -
    /// without copying the database. It is ambient and unisolated: while it is open, every write on this instance joins
    /// it and every read sees its writes, so keep other readers of the replica out until it ends. Savepoints and
    /// <see cref="RunInTransaction(Action)"/> work inside it; <see cref="ReloadAsync"/> and <see cref="ExportAsync"/> are
    /// refused while it is open.
    /// </para>
    /// </summary>
    /// <exception cref="InvalidOperationException">The database is not a read-only replica, or one is already open.</exception>
    /// <exception cref="BlazeDbException">An earlier rollback could not undo a write; <see cref="ReloadAsync"/> rebuilds memory from storage and ends that.</exception>
    public BlazeDbTransaction BeginSpeculativeTransaction()
    {
        lock (SyncRoot)
        {
            CheckDisposed();
            if (!IsReadOnly)
            {
                throw new InvalidOperationException(
                    "Speculative transactions are for read-only replicas. On the writer, every write on the database " +
                    "would join one and be rolled back with it; use BeginTransaction and roll it back instead.");
            }
            if (_activeTransaction is not null)
            {
                throw new InvalidOperationException("A transaction is already active; nested transactions are not supported.");
            }
            CheckUndoFailure();
            ActiveTransactionOwner = null;
            return _activeTransaction = new BlazeDbTransaction(this, speculative: true);
        }
    }

    /// <summary>Whether storage holds a checkpoint newer than the state this database was loaded from; see <see cref="BlazeDbWalManager.HasNewerGenerationAsync"/>.</summary>
    internal ValueTask<bool> HasNewerGenerationAsync(CancellationToken cancellationToken = default)
    {
        CheckDisposed();
        return _wal?.HasNewerGenerationAsync(cancellationToken) ?? ValueTask.FromResult(false);
    }

    public BlazeDbTable<TKey, TRow> GetTable<TKey, TRow>(BlazeDbTableDescriptor<TKey, TRow> descriptor)
        where TKey : notnull
    {
        if (_tablesByDescriptor.TryGetValue(descriptor, out var table))
        {
            return (BlazeDbTable<TKey, TRow>)table;
        }
        throw new BlazeDbException($"Table '{descriptor.Name}' was not registered in BlazeDbDatabaseOptions.");
    }

    /// <summary>
    /// Adds <paramref name="descriptor"/> if it is not already present. Used by the EF Core provider
    /// when a second context type shares an already-open store and brings extra entity types. If
    /// recovery carried rows for a table of this name that no descriptor claimed at the time (see
    /// <see cref="BlazeDbOpaqueTable"/>), they are decoded into the new table here.
    /// </summary>
    internal void EnsureTable(BlazeDbTableDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        CheckDisposed();
        lock (SyncRoot)
        {
            if (_tablesByDescriptor.ContainsKey(descriptor))
            {
                return;
            }

            var table = descriptor.CreateTable(this);
            if (_tablesByName.TryGetValue(table.Name, out var existing))
            {
                if (existing is not BlazeDbOpaqueTable opaque)
                {
                    throw new BlazeDbException($"Duplicate table name '{table.Name}'.");
                }
                foreach (var (key, row) in opaque.Rows)
                {
                    table.ReplaySet(key, row);
                }
                _tablesByName[table.Name] = table;
                _tableList[_tableList.IndexOf(opaque)] = table;
            }
            else
            {
                _tablesByName.Add(table.Name, table);
                _tableList.Add(table);
            }
            _tablesByDescriptor.Add(descriptor, table);
        }
    }

    /// <summary>
    /// Starts an explicit transaction. Only one can be active at a time (single-writer model);
    /// while active, every table write on this database becomes part of it. A second call while one
    /// is open throws: to compose atomic units inside a transaction, use <see cref="RunInTransaction"/>
    /// or a savepoint (<see cref="BlazeDbTransaction.CreateSavepoint"/>).
    /// </summary>
    public BlazeDbTransaction BeginTransaction() => BeginTransaction(owner: null);

    /// <summary>
    /// Runs <paramref name="action"/> as one atomic unit: every write it makes is kept, or - when it
    /// throws - none is, and the exception propagates. With no transaction open, the unit commits as one
    /// transaction and one log record. Inside an open transaction it joins it behind a savepoint, so a
    /// failure takes back only the unit's own writes and the transaction stays open; nested calls nest
    /// the same way.
    /// <para>
    /// The action runs synchronously under the database's write lock, so no other thread's write can
    /// land in the middle of it. Do not block inside it on work that needs to write to this database.
    /// There is deliberately no asynchronous overload: an <c>await</c> inside a transaction lets other
    /// code run - another event handler on WebAssembly - and its writes would join the transaction.
    /// </para>
    /// </summary>
    public void RunInTransaction(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        RunInTransaction(action, static action =>
        {
            action();
            return true;
        });
    }

    /// <summary>
    /// <see cref="RunInTransaction(Action)"/> for a unit that produces a result, which is returned once
    /// its writes have committed.
    /// </summary>
    public TResult RunInTransaction<TResult>(Func<TResult> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return RunInTransaction(action, static action => action());
    }

    private TResult RunInTransaction<TState, TResult>(TState state, Func<TState, TResult> body)
    {
        var result = RunInTransactionCore(state, body);
        DeliverChanges();
        return result;
    }

    /// <summary>
    /// Runs <paramref name="body"/> as one atomic unit under the write lock - behind a unit mark in the open
    /// transaction, or as a transaction of its own that it commits - and leaves delivering what it committed
    /// to the caller, once the lock is released. When the body throws, its exception is the one that
    /// propagates even if undoing its writes fails as well; the database records that failure (see
    /// <see cref="_undoFailure"/>), so reporting it instead would only hide what went wrong first.
    /// <para>
    /// With a <paramref name="joiner"/>, an open transaction somebody else opened is refused rather than
    /// joined. The EF Core provider passes its transaction manager - the owner it opens its own transactions
    /// with (see <see cref="BeginTransaction(object?)"/>) - so a save cannot slip into another context's
    /// transaction. The check and the join happen under one lock, as do a unit's start and end, so another
    /// thread's unit cannot interleave with this one.
    /// </para>
    /// </summary>
    internal TResult RunInTransactionCore<TState, TResult>(TState state, Func<TState, TResult> body, object? joiner = null)
    {
        lock (SyncRoot)
        {
            EnsureWritable();
            if (_activeTransaction is { } outer)
            {
                if (joiner is not null && ActiveTransactionOwner is { } owner && !ReferenceEquals(owner, joiner))
                {
                    throw new InvalidOperationException(
                        "Another DbContext on the same BlazeDb store has a transaction open. A save cannot join " +
                        "it: the engine allows one transaction at a time, so commit or dispose that one first.");
                }
                var unit = outer.BeginUnit();
                TResult unitResult;
                try
                {
                    unitResult = body(state);
                }
                catch
                {
                    // The outer transaction may have been ended inside the body; then there is
                    // nothing left of it to roll back to.
                    if (ReferenceEquals(_activeTransaction, outer))
                    {
                        outer.RollbackUnitAfterFailure(unit);
                    }
                    throw;
                }
                if (ReferenceEquals(_activeTransaction, outer))
                {
                    outer.EndUnit(unit);
                }
                return unitResult;
            }

            var transaction = BeginTransaction(owner: null);
            TResult result;
            try
            {
                result = body(state);
            }
            catch
            {
                transaction.RollbackAfterFailure();
                throw;
            }
            transaction.Commit();
            return result;
        }
    }

    /// <summary>
    /// Checks every table's rows against its indexes and returns what disagrees - nothing, on a healthy
    /// database. The engine keeps them in step itself, so an issue means a row object was changed in
    /// place after it was written (its key, or a property an index covers), which leaves lookups
    /// returning rows that no longer match them. It also reports a rollback that could not undo a write
    /// (see <see cref="_undoFailure"/>), with a null <see cref="BlazeDbIntegrityIssue.Index"/>. It reads
    /// every row and every index entry, so it is a diagnostic for tests and support tools rather than
    /// something to run on every render.
    /// </summary>
    public IReadOnlyList<BlazeDbIntegrityIssue> VerifyIntegrity()
    {
        CheckDisposed();
        var issues = new List<BlazeDbIntegrityIssue>();
        lock (SyncRoot)
        {
            if (_undoFailure is { } failure)
            {
                // Not a disagreement between rows and indexes, but the other way memory can be wrong after a row
                // was changed in place - and on a database without storage, which goes on taking writes, the
                // one place it is reported once the rollback that failed has thrown.
                issues.Add(new BlazeDbIntegrityIssue(failure.Table, null,
                    $"A rollback could not undo a write to this table ({failure.Cause.GetType().Name}: {failure.Cause.Message}), " +
                    "so it may still hold a write that was rolled back."));
            }
            foreach (var table in _tableList)
            {
                table.VerifyIntegrity(issues);
            }
        }
        return issues;
    }

    /// <summary>
    /// Starts a transaction and records who it belongs to. The EF Core provider passes its own
    /// transaction manager, so a save made by a different context on the same store can tell that the
    /// open transaction is not one it may join and commit into.
    /// </summary>
    internal BlazeDbTransaction BeginTransaction(object? owner)
    {
        // Under the lock so a transaction cannot open around a write another thread is part-way
        // through, which would pull that write into it - and roll it back with it - nor open once
        // DisposeAsync has closed the database.
        lock (SyncRoot)
        {
            EnsureWritable();
            if (_activeTransaction is not null)
            {
                throw new InvalidOperationException("A transaction is already active; nested transactions are not supported.");
            }
            ActiveTransactionOwner = owner;
            return _activeTransaction = new BlazeDbTransaction(this);
        }
    }

    /// <summary>
    /// Forces all buffered WAL commits to storage now (hard durability point). Without an
    /// explicit flush, durability lags commits by at most <see cref="BlazeDbDatabaseOptions.FlushInterval"/>.
    /// </summary>
    public ValueTask FlushAsync(CancellationToken cancellationToken = default)
    {
        CheckDisposed();
        return _wal?.FlushAsync(cancellationToken) ?? default;
    }

    /// <summary>
    /// The error the most recent background flush or checkpoint failed with, or null when the last
    /// one succeeded (or no storage is configured). Committed data is safe in memory and the flusher
    /// keeps retrying; this exists so an application can show that durability is lagging - for
    /// example after a quota refusal - without waiting for an explicit <see cref="FlushAsync"/>.
    /// </summary>
    public Exception? LastBackgroundError => _wal?.LastBackgroundError;

    /// <summary>
    /// How much of the origin's storage allowance is in use, or null when the backend cannot
    /// report it (everything except the browser backends). Useful for showing headroom in a UI
    /// before the engine has to refuse a flush.
    /// </summary>
    public ValueTask<BlazeDbStorageQuota?> GetStorageQuotaAsync(CancellationToken cancellationToken = default)
    {
        CheckDisposed();
        return _wal?.GetQuotaAsync(cancellationToken) ?? default;
    }

    /// <summary>Writes a full snapshot and truncates the WAL (compaction).</summary>
    public async ValueTask CheckpointAsync(CancellationToken cancellationToken = default)
    {
        CheckDisposed();
        if (_wal is not null)
        {
            await _wal.CheckpointAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Closes the database: a transaction still open is rolled back - it can no longer be committed,
    /// and memory should describe what storage will hold - and everything committed is flushed before
    /// the background flusher stops. The database does not own its storage; dispose that afterwards.
    /// Calling it again does nothing.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposeState, 1) != 0)
        {
            return;
        }
        try
        {
            await CloseAsync().ConfigureAwait(false);
        }
        finally
        {
            _closed.TrySetResult();
        }
    }

    private async ValueTask CloseAsync()
    {
        Exception? revertFailure = null;
        lock (SyncRoot)
        {
            // Every write checks this under the same lock, so none can land in the log after the final
            // flush below has taken what is there.
            _disposed = true;
            if (_activeTransaction is { } open)
            {
                BlazeDbDiagnostics.Rollbacks.Add(1);
                try
                {
                    RevertOps(open.Ops);
                }
                catch (Exception ex)
                {
                    // Reported once the log is closed: whatever the undo left behind was never
                    // journaled, and stopping the flusher must not depend on it.
                    revertFailure = ex;
                }
                finally
                {
                    open.MarkCompleted();
                    _activeTransaction = null;
                    ActiveTransactionOwner = null;
                }
            }
        }
        if (_wal is not null)
        {
            await _wal.DisposeAsync().ConfigureAwait(false);
        }
        if (revertFailure is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(revertFailure);
        }
    }

    // ---- Internals used by tables, transactions and the WAL manager ----

    /// <summary>Whether <see cref="DisposeAsync"/> has been called, whether or not it has finished.</summary>
    internal bool IsDisposed => Volatile.Read(ref _disposeState) != 0;

    /// <summary>Completes once <see cref="DisposeAsync"/> has finished, its final flush included.</summary>
    internal Task Closed => _closed.Task;

    /// <summary>Whether the database keeps its rows in a storage backend, rather than in memory alone.</summary>
    internal bool IsPersistent => _wal is not null;

    internal bool HasActiveTransaction => _activeTransaction is not null;

    /// <summary>The open transaction every write currently joins, or null.</summary>
    internal BlazeDbTransaction? ActiveTransaction => _activeTransaction;

    /// <summary>What was passed to <see cref="BeginTransaction(object?)"/>, or null for one the application opened itself.</summary>
    internal object? ActiveTransactionOwner { get; private set; }

    internal List<IBlazeDbTableInternal> TableList => _tableList;

    /// <summary>
    /// The table persisted data refers to. A name no descriptor claims is not an error: the rows are
    /// carried as raw bytes (<see cref="BlazeDbOpaqueTable"/>) so a database opened with part of its
    /// model - or after a table type was removed - still opens, and every checkpoint writes those rows
    /// back out. Called under <see cref="SyncRoot"/> by recovery and replay.
    /// </summary>
    internal IBlazeDbTableInternal GetTableByName(string name)
    {
        if (!_tablesByName.TryGetValue(name, out var table))
        {
            table = new BlazeDbOpaqueTable(name);
            _tablesByName.Add(name, table);
            _tableList.Add(table);
        }
        return table;
    }

    /// <summary>
    /// Names of tables the persisted data holds rows for but no registered descriptor describes.
    /// Their rows are preserved across checkpoints but cannot be queried until a descriptor for
    /// them is registered on a later open.
    /// </summary>
    public IReadOnlyList<string> UnregisteredTables
    {
        get
        {
            lock (SyncRoot)
            {
                return _tableList.OfType<BlazeDbOpaqueTable>().Select(t => t.Name).ToArray();
            }
        }
    }

    internal long NextSeq() => ++_nextSeq;

    /// <summary>Clears every table, for a replica about to rebuild from a newer snapshot.</summary>
    internal void ResetTables()
    {
        lock (SyncRoot)
        {
            foreach (var table in _tableList)
            {
                table.Clear();
            }
            _nextSeq = 0;
        }
    }

    /// <summary>
    /// The pre-flight checks every write makes, exposed so a table can run them before it touches
    /// its own state on the paths that have to adjust the row map ahead of the write itself.
    /// </summary>
    internal void EnsureWritable()
    {
        CheckDisposed();
        CheckWritable();
    }

    internal void ApplyWrite(IBlazeDbTxnOp op)
    {
        lock (SyncRoot)
        {
            // Checked under the lock DisposeAsync closes the database under, so a write racing it either
            // lands before the final flush or is refused - never journaled after it and lost.
            EnsureWritable();
            op.Apply();
            if (_activeTransaction is not null)
            {
                _activeTransaction.Record(op);
                return;
            }
            BlazeDbChangeCollector? changes;
            _singleOpScratch[0] = op;
            try
            {
                // Gathered before the write is journaled, as for a transaction (see CommitTransaction).
                changes = CollectChanges(_singleOpScratch);
                _wal?.AppendCommit(_singleOpScratch);
            }
            catch
            {
                // Memory must never run ahead of what the log will replay: an autocommit
                // write that could not be journaled is undone rather than left in place.
                RevertKeepingCause(_singleOpScratch);
                throw;
            }
            finally
            {
                _singleOpScratch[0] = null!;
            }
            BlazeDbDiagnostics.Commits.Add(1);
            if (changes is not null)
            {
                QueueChanges(changes);
            }
        }
    }

    // The checks that a transaction is still the active one run under the lock, together with the
    // work they guard: disposing the database rolls back the transaction it finds open, and a commit
    // or rollback racing it on another thread must find it gone rather than undo its writes twice.

    internal void CommitTransaction(BlazeDbTransaction transaction)
    {
        lock (SyncRoot)
        {
            VerifyActive(transaction);
            if (transaction.IsSpeculative)
            {
                BlazeDbDiagnostics.Rollbacks.Add(1);
                try
                {
                    RevertKeepingCause(transaction.Ops);
                }
                finally
                {
                    _activeTransaction = null;
                    ActiveTransactionOwner = null;
                }
                throw new InvalidOperationException(
                    "A speculative transaction never commits: its writes are only ever applied to memory. It has been rolled back.");
            }
            if (transaction.UndoFailure is { } cause)
            {
                // Rolling part of it back failed, so it still holds writes that were meant to be gone. Committing
                // would journal them and report them to subscribers; it is rolled back instead.
                BlazeDbDiagnostics.Rollbacks.Add(1);
                RevertKeepingCause(transaction.Ops);
                _activeTransaction = null;
                ActiveTransactionOwner = null;
                throw new BlazeDbException(
                    "The transaction cannot commit: rolling part of it back - a failed RunInTransaction unit, an EF Core " +
                    "save or a savepoint - could not undo a write, so it may still hold writes that were meant to be gone. " +
                    "It has been rolled back instead. See the inner exception for the failure.", cause);
            }
            BlazeDbChangeCollector? changes = null;
            try
            {
                if (transaction.Ops.Count > 0)
                {
                    // The notification is built before the batch is journaled: once the log holds it, the
                    // commit has happened and nothing - not even running out of memory building what to
                    // tell subscribers - may undo it in memory while the next open replays it.
                    changes = CollectChanges(transaction.Ops);
                    _wal?.AppendCommit(transaction.Ops);
                }
            }
            catch
            {
                // Memory must never run ahead of what the log will replay, exactly as for an
                // autocommit write: a batch that could not be journaled is undone here and now,
                // and the transaction ends, rather than staying applied until someone disposes it.
                BlazeDbDiagnostics.Rollbacks.Add(1);
                RevertKeepingCause(transaction.Ops);
                throw;
            }
            finally
            {
                _activeTransaction = null;
                ActiveTransactionOwner = null;
            }
            if (transaction.Ops.Count > 0)
            {
                BlazeDbDiagnostics.Commits.Add(1);
            }
            if (changes is not null)
            {
                QueueChanges(changes);
            }
        }
    }

    internal void RollbackTransaction(BlazeDbTransaction transaction)
    {
        lock (SyncRoot)
        {
            VerifyActive(transaction);
            BlazeDbDiagnostics.Rollbacks.Add(1);
            try
            {
                RevertOps(transaction.Ops);
            }
            finally
            {
                // Even if undoing a write threw, the transaction is over: left registered, it would
                // swallow every later write on the database into a batch nobody can commit.
                _activeTransaction = null;
                ActiveTransactionOwner = null;
            }
        }
    }

    internal void RollbackTransactionTo(BlazeDbTransaction transaction, int savepoint)
    {
        lock (SyncRoot)
        {
            VerifyActive(transaction);
            var ops = transaction.Ops;
            if ((uint)savepoint > (uint)ops.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(savepoint));
            }
            // One write at a time, forgetting each as soon as it is undone: if undoing one throws, the
            // transaction still lists exactly the writes memory still holds, so the rollback that is now
            // its only way out undoes what is there and nothing twice.
            for (var i = ops.Count - 1; i >= savepoint; i--)
            {
                try
                {
                    Revert(ops[i]);
                }
                catch (Exception ex)
                {
                    // What is left was meant to be undone - a failed unit's writes, say, whose own exception
                    // may be all the caller sees - so the transaction can no longer commit (see CommitTransaction).
                    transaction.MarkUndoFailed(ex);
                    throw;
                }
                transaction.Truncate(i);
            }
        }
    }

    // ---- Change notifications ----

    /// <summary>
    /// Raised after each commit with the net change to every row it touched, across all tables. The
    /// rules are those of <see cref="BlazeDbTable{TKey, TRow}.Changed"/>, which is raised first, table by
    /// table. Rows and keys arrive as objects: this is the event for code that follows the whole
    /// database - an audit log, a sync outbox, a "saved" indicator - rather than one table.
    /// </summary>
    public event EventHandler<BlazeDbChangedEventArgs>? Changed
    {
        // Under the write lock, so who is listening cannot change while a commit decides what to collect.
        add
        {
            lock (SyncRoot)
            {
                _changed += value;
            }
        }
        remove
        {
            lock (SyncRoot)
            {
                _changed -= value;
            }
        }
    }

    private EventHandler<BlazeDbChangedEventArgs>? _changed;

    internal bool HasChangedSubscribers => _changed is not null;

    internal void RaiseChanged(BlazeDbChangedEventArgs args, ref List<Exception>? errors) =>
        BlazeDbChangeCollector.Raise(_changed, this, args, ref errors);

    /// <summary>
    /// The changes a commit makes, for whoever is listening as it commits, or null when nobody is. Called
    /// under <see cref="SyncRoot"/>, which subscribing takes too, so the subscribers are fixed for the whole
    /// commit: a table's rows are collected all or none, and the database-wide event is raised only for a
    /// commit that was collected whole - never for one that gathered just the rows of the tables somebody
    /// happened to watch, because a database subscriber arrived between the commit and its delivery.
    /// </summary>
    private BlazeDbChangeCollector? CollectChanges(IReadOnlyList<IBlazeDbTxnOp> ops)
    {
        var all = _changed is not null;
        BlazeDbChangeCollector? collector = null;
        foreach (var op in ops)
        {
            if ((all && !op.IsEngineTable) || op.IsObserved)
            {
                op.CollectChange(collector ??= new BlazeDbChangeCollector(isReset: false, reportsDatabase: all));
            }
        }
        return collector;
    }

    /// <summary>Queues a commit's changes for this thread to deliver. Called under <see cref="SyncRoot"/>.</summary>
    private void QueueChanges(BlazeDbChangeCollector collector)
    {
        _pendingChanges.Value!.Items.Enqueue(collector);
        Interlocked.Increment(ref _pendingChangeCount);
    }

    /// <summary>
    /// Hands the changes this thread committed to their subscribers, in the order it committed them. Every
    /// public write calls it once its lock is released; one that still holds the lock - a write inside
    /// <see cref="RunInTransaction"/> - or that is itself running inside a handler leaves the queue to the
    /// outer call, so handlers never run under the write lock and one commit's notification reaches every
    /// subscriber before the next one starts. Commits made on other threads are theirs to deliver: on a
    /// multi-threaded host, handlers for commits made on different threads can run at the same time, each on
    /// the thread that committed. The exceptions handlers threw are rethrown together once everything was
    /// delivered: the commits they concern have happened, and say so.
    /// </summary>
    internal void DeliverChanges()
    {
        if (Volatile.Read(ref _pendingChangeCount) == 0 || Monitor.IsEntered(SyncRoot))
        {
            return;
        }
        var pending = _pendingChanges.Value!;
        if (pending.Delivering)
        {
            return;
        }
        List<Exception>? errors = null;
        pending.Delivering = true;
        try
        {
            while (pending.Items.TryDequeue(out var next))
            {
                Interlocked.Decrement(ref _pendingChangeCount);
                IBlazeDbTableInternal[] tables = [];
                if (next.IsReset)
                {
                    lock (SyncRoot)
                    {
                        tables = _tableList.ToArray();
                    }
                }
                next.Deliver(this, tables, ref errors);
            }
        }
        finally
        {
            pending.Delivering = false;
        }
        if (errors is not null)
        {
            throw new BlazeDbChangeHandlerException(errors.Count == 1 ? errors[0] : new AggregateException(errors));
        }
    }

    /// <summary>One thread's commits whose changes are not delivered yet, and whether it is delivering them now.</summary>
    private sealed class PendingChanges
    {
        public readonly Queue<BlazeDbChangeCollector> Items = new();
        public bool Delivering;
    }

    /// <summary>
    /// Set when undoing a write failed - only an index whose selector or comparer throws can do that - with
    /// the table it failed in: memory may then still hold a write that was rolled back. With storage, that
    /// is a write the log never recorded, and a checkpoint or an export would make it durable, so from then
    /// on the database refuses writes, checkpoints and exports and says why; reads go on, and reopening
    /// rebuilds memory from storage, which never saw the write. Without storage, memory is the only copy
    /// there is: refusing would protect nothing and leave no way back, so the database carries on and
    /// <see cref="VerifyIntegrity"/> reports the failure.
    /// </summary>
    private volatile UndoFailureRecord? _undoFailure;

    private sealed record UndoFailureRecord(Exception Cause, string Table);

    /// <summary>Why memory may hold a write storage never saw, after an undo failed; null on a database without storage. Checkpoints refuse then.</summary>
    internal Exception? StorageUndoFailure => _wal is null ? null : _undoFailure?.Cause;

    /// <summary>Whether an undo failed since memory was last loaded from storage, so memory may not match it.</summary>
    internal bool HasUndoFailure => _undoFailure is not null;

    /// <summary>Forgets an undo failure once memory has been rebuilt from storage, which never saw the write. Called under <see cref="SyncRoot"/>.</summary>
    internal void ClearUndoFailure() => _undoFailure = null;

    /// <summary>Undoes one write; if that fails, records it (see <see cref="_undoFailure"/>) and rethrows. Called under <see cref="SyncRoot"/>.</summary>
    private void Revert(IBlazeDbTxnOp op)
    {
        try
        {
            op.Revert();
        }
        catch (Exception ex)
        {
            _undoFailure ??= new UndoFailureRecord(ex, op.TableName);
            throw;
        }
    }

    /// <summary>
    /// Undoes <paramref name="ops"/>, newest first. One that fails does not stop the rest: the transaction
    /// is ending, so nothing would ever retry them, and every write undone brings memory closer to the state
    /// before it - an earlier write to the same row may even restore that row outright. The first failure is
    /// rethrown once all have been tried.
    /// </summary>
    private void RevertOps(IReadOnlyList<IBlazeDbTxnOp> ops)
    {
        Exception? failure = null;
        for (var i = ops.Count - 1; i >= 0; i--)
        {
            try
            {
                Revert(ops[i]);
            }
            catch (Exception ex)
            {
                failure ??= ex;
            }
        }
        if (failure is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
        }
    }

    /// <summary>
    /// Undoes <paramref name="ops"/> for a write that is failing, keeping that failure the exception that
    /// propagates: if the undo fails too, <see cref="Revert"/> has recorded it, and reporting it instead
    /// would hide the cause.
    /// </summary>
    private void RevertKeepingCause(IReadOnlyList<IBlazeDbTxnOp> ops)
    {
        try
        {
            RevertOps(ops);
        }
        catch
        {
            // Recorded; the write's own failure is the one to report.
        }
    }

    private void VerifyActive(BlazeDbTransaction transaction)
    {
        if (!ReferenceEquals(_activeTransaction, transaction))
        {
            throw new InvalidOperationException("BlazeDbTransaction is not the active transaction of this database.");
        }
    }

    private void CheckDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    private void CheckWritable()
    {
        // A replica takes writes only into a speculative transaction, which never commits them.
        if (IsReadOnly && _activeTransaction is not { IsSpeculative: true })
        {
            throw new InvalidOperationException(
                "This database was opened as a read-only replica. Writes belong to the tab holding " +
                "the writer lock; call ReloadAsync to pick up its changes.");
        }
        CheckUndoFailure();
    }

    private void CheckUndoFailure()
    {
        if (StorageUndoFailure is { } cause)
        {
            throw new BlazeDbException(
                "An earlier rollback could not undo a write - an index selector or comparer threw - so memory may " +
                "hold a write the log never recorded. Writes are refused until the database is reopened from " +
                "storage. See the inner exception for the original failure.", cause);
        }
    }
}
