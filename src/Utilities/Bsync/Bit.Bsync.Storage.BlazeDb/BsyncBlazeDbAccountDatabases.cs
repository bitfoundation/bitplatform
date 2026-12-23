using System.Security.Cryptography;
using Bit.BlazeDb;

namespace Bit.Bsync;

/// <summary>
/// The BlazeDb databases of <see cref="BitBsyncStorageBlazeDb.UseBlazeDb"/>: one per account, opened when the first of the
/// account's replicas opens and closed (flushed, its writer lock released) when the last one closes, so another tab or
/// process can open it next. With <see cref="BsyncBlazeDbOptions.MultiTab"/> in the browser, every tab opens it: one as the
/// writer, the others as followers (<see cref="BsyncBlazeDbTabHub"/>).
/// </summary>
internal sealed class BsyncBlazeDbAccountDatabases(IServiceProvider services, BsyncBlazeDbOptions options) : IAsyncDisposable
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

            var opened = await OpenAsync(account, cancellationToken).ConfigureAwait(false);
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
        }
        finally
        {
            _gate.Release();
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
        BsyncBlazeDbBackend.InMemory => _memory.ContainsKey(account),
        _ when OperatingSystem.IsBrowser() => true,
        _ => System.IO.Directory.Exists(FolderOf(account)),
    };

    private async Task<Opened> OpenAsync(string account, CancellationToken cancellationToken)
    {
        var key = options.EncryptionKey is null ? null : await options.EncryptionKey(services, account, cancellationToken).ConfigureAwait(false);
        if (key is not null && key.Length != 32)
        {
            throw new ArgumentException("The encryption key must be 32 bytes.");
        }

        if (_tabs is not null)
        {
            var hub = await BsyncBlazeDbTabHub.OpenAsync(
                _tabs,
                account,
                options.LockTimeout,
                (inner, ct) => WrapAsync(inner, key),
                (storage, readOnly, ct) => OpenDatabaseAsync(storage, readOnly, key, ct),
                cancellationToken).ConfigureAwait(false);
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
            return await BlazeDbDatabase.OpenAsync(
                new BlazeDbDatabaseOptions { Storage = storage, FlushInterval = options.FlushInterval, ReadOnly = readOnly }.AddBsyncReplicaTables(),
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            if (error is BlazeDbCorruptDatabaseException or CryptographicException)
            {
                throw new BsyncLocalStoreUnavailableException(
                    "error",
                    key is null
                        ? "The account's BlazeDb replica cannot be read: it is damaged, or it was written encrypted and no key was given."
                        : "The account's BlazeDb replica cannot be read with this key: it is damaged, plain, or written with another key.",
                    error);
            }

            throw;
        }
    }

    /// <summary>The account's storage, waiting up to <see cref="BsyncBlazeDbOptions.LockTimeout"/> for another writer to let go.</summary>
    private async Task<IBlazeDbStorage> CreateStorageAsync(string account, byte[]? key, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + options.LockTimeout;
        while (true)
        {
            try
            {
                var inner = await CreateInnerStorageAsync(account, cancellationToken).ConfigureAwait(false);
                if (key is null)
                {
                    return inner;
                }

                try
                {
                    return await WrapAsync(inner, key).ConfigureAwait(false);
                }
                catch
                {
                    (inner as IDisposable)?.Dispose();
                    throw;
                }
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

    /// <summary>Wraps the account's storage in BlazeDb's encryption when the account has a key.</summary>
    private static async Task<IBlazeDbStorage> WrapAsync(IBlazeDbStorage inner, byte[]? key)
    {
        if (key is null)
        {
            return inner;
        }

        IBlazeDbAeadCipher cipher = OperatingSystem.IsBrowser()
            ? await BlazeDbWebCryptoCipher.CreateAsync(key).ConfigureAwait(false)
            : new BlazeDbAesGcmCipher(key);
        return new BlazeDbEncryptedStorage(inner, cipher, ownsCipher: true, ownsInner: true);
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
