using System.Security.Cryptography;
using Bit.BlazeDb;

namespace Bit.Bsync;

/// <summary>
/// The BlazeDb databases of <see cref="BitBsyncStorageBlazeDb.UseBlazeDb"/>: one per account, opened when the first of the
/// account's replicas opens and closed (flushed, its writer lock released) when the last one closes, so another tab or
/// process can open it next. With <see cref="BsyncBlazeDbOptions.MultiTab"/> in the browser, every tab opens it: one as the
/// writer, the others as followers (<see cref="BsyncBlazeDbTabHub"/>).
/// </summary>
/// <param name="services">The container <see cref="BsyncBlazeDbOptions.EncryptionKey"/> gets.</param>
/// <param name="options">The options.</param>
/// <param name="collections">
/// The names of every collection the application keeps in these databases, or null when they are not known: then a database
/// is never deleted without reading that nothing else is left in it.
/// </param>
internal sealed class BsyncBlazeDbAccountDatabases(IServiceProvider services, BsyncBlazeDbOptions options, Func<IReadOnlyList<string>>? collections = null) : IAsyncDisposable
{
    private readonly IBsyncBlazeDbTabEnvironment? _tabs = !options.MultiTab
        ? null
        : options.TabEnvironment ?? (OperatingSystem.IsBrowser() && options.Backend != BsyncBlazeDbBackend.InMemory ? new BsyncBlazeDbBrowserTabEnvironment(options) : null);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, Opened> _opened = new(StringComparer.Ordinal);

    // The InMemory backend's databases outlive their opening, as files do, until they are deleted.
    private readonly Dictionary<string, BlazeDbInMemoryStorage> _memory = new(StringComparer.Ordinal);

    public BsyncBlazeDbOptions Options => options;

    /// <summary>Whether the tabs share the account's databases (multi-tab mode in the browser).</summary>
    public bool MultiTab => _tabs is not null;

    /// <summary>The account's tab hub while one of its replicas is open in multi-tab mode, otherwise null.</summary>
    public async Task<BsyncBlazeDbTabHub?> HubAsync(string account, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return _opened.TryGetValue(account, out var opened) ? opened.Hub : null;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Opens a replica's store, keeping the account's database open until the store is disposed.</summary>
    public async Task<IBsyncReplicaStore<TDocument>> OpenStoreAsync<TDocument>(string account, BsyncCollection<TDocument> collection, CancellationToken cancellationToken)
        where TDocument : class, IBsyncEntity
    {
        Opened opened;
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!_opened.TryGetValue(account, out opened!))
            {
                opened = await OpenAsync(account, cancellationToken).ConfigureAwait(false);
                _opened[account] = opened;
            }

            opened.Users++;
        }
        finally
        {
            _gate.Release();
        }

        try
        {
            if (opened.Hub is { } hub)
            {
                var shared = await BsyncBlazeDbTabStore<TDocument>.OpenAsync(hub, collection, cancellationToken).ConfigureAwait(false);
                shared.Released = () => ReleaseAsync(account, opened);
                return shared;
            }

            var store = await BsyncBlazeDbLocalStore<TDocument>.OpenAsync(
                new BsyncBlazeDbLocalStoreOptions { Database = opened.Database, Collection = collection.Name, Durability = options.Durability },
                collection.DocumentType,
                collection.Indexes,
                cancellationToken).ConfigureAwait(false);
            store.Released = () => ReleaseAsync(account, opened);
            return store;
        }
        catch
        {
            await ReleaseAsync(account, opened).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// Deletes an account's replica of a collection: its rows, and the database itself once no collection has any left and
    /// none of the account's replicas is open.
    /// </summary>
    public async Task DeleteReplicaAsync(string account, string collection, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_opened.TryGetValue(account, out var open))
            {
                // Another collection of the account is open: only this one's rows go.
                await EnsureWriterAsync(open, cancellationToken).ConfigureAwait(false);
                await BitBsyncStorageBlazeDb.DeleteReplicaAsync(open.Database, collection, cancellationToken).ConfigureAwait(false);
                open.Hub?.AnnounceChanged(collection);
                return;
            }

            if (!Exists(account))
            {
                return;
            }

            Opened opened;
            try
            {
                opened = await OpenAsync(account, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception error) when (IsUnreadable(error) && HoldsOnly([collection]))
            {
                // Its key is locked or gone, or it is damaged: nothing but this collection is in it, so it goes unread.
                await DeleteDatabaseAsync(account, cancellationToken).ConfigureAwait(false);
                return;
            }

            var empty = false;
            try
            {
                await EnsureWriterAsync(opened, cancellationToken).ConfigureAwait(false);
                await BitBsyncStorageBlazeDb.DeleteReplicaAsync(opened.Database, collection, cancellationToken).ConfigureAwait(false);
                empty = !BsyncBlazeDbTables.Of(opened.Database).HoldsReplicas();
                if (!empty)
                {
                    opened.Hub?.AnnounceChanged(collection);
                }
            }
            finally
            {
                var storage = opened.Storage;
                if (opened.Hub is { } hub)
                {
                    // Closes the writer's database; its storage stays open for the deletion below.
                    await hub.Database.DisposeAsync().ConfigureAwait(false);
                }
                else
                {
                    await opened.Database.DisposeAsync().ConfigureAwait(false);
                }

                if (empty)
                {
                    await BlazeDbDatabase.DeleteAsync(storage, CancellationToken.None).ConfigureAwait(false);
                }

                if (opened.Hub is { } closing)
                {
                    await closing.DisposeAsync().ConfigureAwait(false);
                }
                else
                {
                    (storage as IDisposable)?.Dispose();
                }
            }

            if (empty)
            {
                RemoveRemains(account);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Deletes an encrypted account's whole database without its key, when <paramref name="deleting"/> names every collection
    /// it may hold. Returns the collections deleted; none when the database must be read, or needs no key.
    /// </summary>
    public async Task<IReadOnlyCollection<string>> DeleteReplicasAsync(string account, IReadOnlyCollection<string> deleting, CancellationToken cancellationToken)
    {
        if (options.EncryptionKey is null || !HoldsOnly(deleting))
        {
            return [];
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_opened.ContainsKey(account))
            {
                // Opened again meanwhile, so the key is at hand: each collection's rows are deleted there.
                return [];
            }

            if (Exists(account))
            {
                await DeleteDatabaseAsync(account, cancellationToken).ConfigureAwait(false);
            }

            return collections!();
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Changes the key of an account's encrypted database (<see cref="BitBsyncStorageBlazeDb.RotateBlazeDbKeyAsync"/>).</summary>
    public async Task RotateKeyAsync(string account, byte[] currentKey, byte[] newKey, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_opened.ContainsKey(account))
            {
                throw new BsyncLocalStoreUnavailableException("blocked", "The account's BlazeDb replica is open; close every collection's session (StopAsync) before changing its key.");
            }

            if (!Exists(account))
            {
                return;
            }

            var inner = await CreateWriterStorageAsync(account, cancellationToken).ConfigureAwait(false);
            IBlazeDbStorage? current = null;
            try
            {
                await BsyncBlazeDbEncryption.RecoverAsync(inner).ConfigureAwait(false);
                if (await BsyncBlazeDbEncryption.IsPlainAsync(inner, cancellationToken).ConfigureAwait(false))
                {
                    throw new BsyncLocalStoreUnavailableException("key", "The account's BlazeDb replica is not encrypted; open it with a key to encrypt it.");
                }

                try
                {
                    await BsyncBlazeDbEncryption.VerifyAsync(inner, currentKey, cancellationToken).ConfigureAwait(false);
                }
                catch (BsyncLocalStoreUnavailableException error) when (error.Reason == "key")
                {
                    // A change that was interrupted once it was decided is complete by now, and has nothing left to do.
                    await BsyncBlazeDbEncryption.VerifyAsync(inner, newKey, cancellationToken).ConfigureAwait(false);
                    return;
                }

                if (await inner.ReadAsync("manifest.blz", cancellationToken).ConfigureAwait(false) is null)
                {
                    return; // nothing was ever written
                }

                current = await BsyncBlazeDbEncryption.SealAsync(inner, currentKey).ConfigureAwait(false);
                await (await OpenDatabaseAsync(current, readOnly: false, currentKey, cancellationToken).ConfigureAwait(false)).DisposeAsync().ConfigureAwait(false);
                await BsyncBlazeDbEncryption.ChangeKeyAsync(inner, current, newKey, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                // The sealed storage owns the inner one.
                ((current ?? inner) as IDisposable)?.Dispose();
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private static bool IsUnreadable(Exception error) =>
        error is BsyncReplicaKeyUnavailableException or BsyncLocalStoreUnavailableException { Reason: "key" or "error" };

    /// <summary>Whether <paramref name="names"/> has every collection the application keeps in an account's database.</summary>
    private bool HoldsOnly(IReadOnlyCollection<string> names) =>
        collections?.Invoke() is { Count: > 0 } known && known.All(name => names.Contains(name, StringComparer.Ordinal));

    /// <summary>Deletes every file of the account's database without reading any. The caller holds the gate and nothing is open.</summary>
    private async Task DeleteDatabaseAsync(string account, CancellationToken cancellationToken)
    {
        var storage = await CreateWriterStorageAsync(account, cancellationToken).ConfigureAwait(false);
        try
        {
            await BlazeDbDatabase.DeleteAsync(storage, CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            (storage as IDisposable)?.Dispose();
        }

        RemoveRemains(account);
    }

    /// <summary>Forgets a database whose files are deleted.</summary>
    private void RemoveRemains(string account)
    {
        _memory.Remove(account);
        if (options.Backend != BsyncBlazeDbBackend.InMemory && !OperatingSystem.IsBrowser())
        {
            // BlazeDb removes its files; the folder keeps only its released writer.lock.
            try
            {
                System.IO.Directory.Delete(FolderOf(account), recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }

    private async ValueTask ReleaseAsync(string account, Opened opened)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (--opened.Users > 0)
            {
                return;
            }

            _opened.Remove(account);
            await CloseAsync(opened).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Multi-tab mode: deleting needs the writer's database; a follower takes it over if the writer tab is gone.</summary>
    private static async Task EnsureWriterAsync(Opened opened, CancellationToken cancellationToken)
    {
        if (opened.Hub is { } hub && !await hub.TryBecomeWriterAsync(cancellationToken).ConfigureAwait(false))
        {
            throw new BsyncLocalStoreUnavailableException(
                "blocked",
                "Another tab holds this account's BlazeDb replica; it can be deleted there, or here once that tab is closed.");
        }
    }

    private static async Task CloseAsync(Opened opened)
    {
        if (opened.Hub is { } hub)
        {
            await hub.DisposeAsync().ConfigureAwait(false);
            return;
        }

        try
        {
            // Flushes what is still pending, then releases the writer lock with the storage.
            await opened.Database.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            (opened.Storage as IDisposable)?.Dispose();
        }
    }

    /// <summary>Whether there may be anything to delete: the InMemory backend and the files know; the browser is asked by opening.</summary>
    private bool Exists(string account) => options.Backend switch
    {
        _ when _tabs is not null => true,
        BsyncBlazeDbBackend.InMemory => _memory.ContainsKey(account),
        _ when OperatingSystem.IsBrowser() => true,
        _ => System.IO.Directory.Exists(FolderOf(account)),
    };

    private async Task<Opened> OpenAsync(string account, CancellationToken cancellationToken)
    {
        if (_tabs is not null && options.ShareEncryptionKey && options.EncryptionKey is not null
            && await BsyncBlazeDbTabHub.AskForKeyAsync(_tabs, account, options.LockTimeout, cancellationToken).ConfigureAwait(false) is { } shared)
        {
            try
            {
                return await OpenAsync(account, shared, cancellationToken).ConfigureAwait(false);
            }
            catch (BsyncLocalStoreUnavailableException error) when (error.Reason == "key")
            {
                // A tab that still has the key from before a change answered: ask the application.
            }
        }

        var key = options.EncryptionKey is null ? null : await options.EncryptionKey(services, account, cancellationToken).ConfigureAwait(false);
        if (key is not null && key.Length != 32)
        {
            throw new ArgumentException("The encryption key must be 32 bytes.");
        }

        return await OpenAsync(account, key, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Opened> OpenAsync(string account, byte[]? key, CancellationToken cancellationToken)
    {
        if (_tabs is not null)
        {
            var hub = await BsyncBlazeDbTabHub.OpenAsync(
                _tabs,
                account,
                options.LockTimeout,
                (inner, readOnly, ct) => WrapAsync(inner, readOnly, key, ct),
                (storage, readOnly, ct) => OpenDatabaseAsync(storage, readOnly, key, ct),
                cancellationToken,
                options.ShareEncryptionKey ? key : null).ConfigureAwait(false);
            return new Opened(hub);
        }

        var opened = await CreateStorageAsync(account, key, cancellationToken).ConfigureAwait(false);
        try
        {
            return new Opened(await OpenDatabaseAsync(opened, readOnly: false, key, cancellationToken).ConfigureAwait(false), opened);
        }
        catch
        {
            (opened as IDisposable)?.Dispose();
            throw;
        }
    }

    /// <summary>Opens the account's database on <paramref name="storage"/>, reporting a database it cannot read as <c>error</c>.</summary>
    private async Task<BlazeDbDatabase> OpenDatabaseAsync(IBlazeDbStorage storage, bool readOnly, byte[]? key, CancellationToken cancellationToken)
    {
        try
        {
            var database = await BlazeDbDatabase.OpenAsync(
                new BlazeDbDatabaseOptions { Storage = storage, FlushInterval = options.FlushInterval, ReadOnly = readOnly }.AddBsyncReplicaTables(),
                cancellationToken).ConfigureAwait(false);
            try
            {
                // The key opened the database, or created it: from now on a wrong one is told from damage.
                if (key is not null && !readOnly && !await BsyncBlazeDbEncryption.OpensAsync(storage, BsyncBlazeDbEncryption.CheckFile, cancellationToken).ConfigureAwait(false))
                {
                    await BsyncBlazeDbEncryption.WriteCheckAsync(storage, cancellationToken).ConfigureAwait(false);
                }

                return database;
            }
            catch
            {
                await database.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }
        catch (Exception error)
        {
            if (error is BlazeDbCorruptDatabaseException or CryptographicException)
            {
                throw new BsyncLocalStoreUnavailableException(
                    "error",
                    "The account's BlazeDb replica cannot be read: it is damaged, or an earlier version of Bsync, which recorded no way to check a key, wrote it with another one.",
                    error);
            }

            throw;
        }
    }

    /// <summary>The account's storage for writing, encrypted when the account has a key.</summary>
    private async Task<IBlazeDbStorage> CreateStorageAsync(string account, byte[]? key, CancellationToken cancellationToken)
    {
        var inner = await CreateWriterStorageAsync(account, cancellationToken).ConfigureAwait(false);
        try
        {
            return await WrapAsync(inner, readOnly: false, key, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            (inner as IDisposable)?.Dispose();
            throw;
        }
    }

    /// <summary>
    /// The account's storage as the backend keeps it, with its writer lock, waiting up to
    /// <see cref="BsyncBlazeDbOptions.LockTimeout"/> for another writer to let go.
    /// </summary>
    private async Task<IBlazeDbStorage> CreateWriterStorageAsync(string account, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + options.LockTimeout;
        while (true)
        {
            try
            {
                return _tabs is null
                    ? await CreateInnerStorageAsync(account, cancellationToken).ConfigureAwait(false)
                    : await _tabs.CreateWriterStorageAsync(account, cancellationToken).ConfigureAwait(false);
            }
            catch (BlazeDbDatabaseLockedException error)
            {
                if (DateTime.UtcNow >= deadline)
                {
                    throw new BsyncLocalStoreUnavailableException(
                        "blocked",
                        "Another tab or process has this account's BlazeDb replica open; BlazeDb lets one writer hold a database at a time. Close it, or open the replica there.",
                        error);
                }

                await Task.Delay(100, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Wraps the account's storage in BlazeDb's encryption when the account has a key, after checking the key. The writer
    /// first completes an interrupted key change, and encrypts a plain database in place when the account has a key now.
    /// </summary>
    private async Task<IBlazeDbStorage> WrapAsync(IBlazeDbStorage inner, bool readOnly, byte[]? key, CancellationToken cancellationToken)
    {
        if (!readOnly)
        {
            await BsyncBlazeDbEncryption.RecoverAsync(inner).ConfigureAwait(false);
        }
        else if (await BsyncBlazeDbEncryption.IsChangingAsync(inner, cancellationToken).ConfigureAwait(false))
        {
            throw new BsyncLocalStoreUnavailableException("blocked", "Another tab is changing the key of this account's BlazeDb replica; try again in a moment.");
        }

        var verified = await BsyncBlazeDbEncryption.VerifyAsync(inner, key, cancellationToken).ConfigureAwait(false);
        if (key is null)
        {
            return inner;
        }

        // With a check the database was encrypted once: a plain one in its place was not written by the application.
        if (!verified && await BsyncBlazeDbEncryption.IsPlainAsync(inner, cancellationToken).ConfigureAwait(false))
        {
            if (readOnly)
            {
                throw new BsyncLocalStoreUnavailableException("blocked", "Another tab has this account's BlazeDb replica open without encryption; close it so the replica can be encrypted.");
            }

            await (await OpenDatabaseAsync(inner, readOnly: false, null, cancellationToken).ConfigureAwait(false)).DisposeAsync().ConfigureAwait(false);
            await BsyncBlazeDbEncryption.ChangeKeyAsync(inner, inner, key, cancellationToken).ConfigureAwait(false);
        }

        return await BsyncBlazeDbEncryption.SealAsync(inner, key).ConfigureAwait(false);
    }

    private async Task<IBlazeDbStorage> CreateInnerStorageAsync(string account, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var name = BitBsyncStorageBlazeDb.DatabaseName(account);
        if (options.Backend == BsyncBlazeDbBackend.InMemory)
        {
            if (!_memory.TryGetValue(account, out var memory))
            {
                _memory[account] = memory = new BlazeDbInMemoryStorage();
            }

            return memory;
        }

        if (OperatingSystem.IsBrowser())
        {
            return options.Backend switch
            {
                BsyncBlazeDbBackend.Opfs => await BlazeDbOpfsStorage.CreateAsync(name).ConfigureAwait(false),
                BsyncBlazeDbBackend.IndexedDb => await BlazeDbIndexedDbStorage.CreateAsync(name).ConfigureAwait(false),
                BsyncBlazeDbBackend.Default => await BlazeDbIndexedDbStorage.IsOpfsAvailableAsync().ConfigureAwait(false)
                    ? await BlazeDbOpfsStorage.CreateAsync(name).ConfigureAwait(false)
                    : await BlazeDbIndexedDbStorage.CreateAsync(name).ConfigureAwait(false),
                _ => throw new PlatformNotSupportedException("The File backend needs a file system; in the browser use Opfs or IndexedDb."),
            };
        }

        return options.Backend is BsyncBlazeDbBackend.Default or BsyncBlazeDbBackend.File
            ? new BlazeDbFileStorage(FolderOf(account))
            : throw new PlatformNotSupportedException($"The {options.Backend} backend runs in the browser only; use File (or Default) here.");
    }

    private string FolderOf(string account) =>
        Path.Combine(
            options.Directory ?? throw new InvalidOperationException("UseBlazeDb keeps replicas in files outside the browser: set BsyncBlazeDbOptions.Directory."),
            BitBsyncStorageBlazeDb.DatabaseName(account));

    /// <summary>Closes every database still open (the service provider is being disposed).</summary>
    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            foreach (var opened in _opened.Values)
            {
                await CloseAsync(opened).ConfigureAwait(false);
            }

            _opened.Clear();
        }
        finally
        {
            _gate.Release();
        }
    }

    private sealed class Opened
    {
        private readonly BlazeDbDatabase? _database;
        private readonly IBlazeDbStorage? _storage;

        public Opened(BlazeDbDatabase database, IBlazeDbStorage storage)
        {
            _database = database;
            _storage = storage;
        }

        public Opened(BsyncBlazeDbTabHub hub) => Hub = hub;

        /// <summary>Multi-tab mode: the tab's side of the shared database.</summary>
        public BsyncBlazeDbTabHub? Hub { get; }

        public BlazeDbDatabase Database => Hub?.Database ?? _database!;

        public IBlazeDbStorage Storage => Hub?.Storage ?? _storage!;

        public int Users { get; set; }
    }
}
