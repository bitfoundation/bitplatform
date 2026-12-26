using System.Runtime.ExceptionServices;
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
/// The names of the collections the application registers for these databases now. An account's database may hold others,
/// which an earlier version registered: <see cref="BsyncBlazeDbCollectionRoster"/> tells.
/// </param>
internal sealed class BsyncBlazeDbAccountDatabases(IServiceProvider services, BsyncBlazeDbOptions options, Func<IReadOnlyList<string>> collections) : IAsyncDisposable
{
    private readonly IBsyncBlazeDbTabEnvironment? _tabs = !options.MultiTab
        ? null
        : options.TabEnvironment ?? (OperatingSystem.IsBrowser() && options.Backend != BsyncBlazeDbBackend.InMemory ? new BsyncBlazeDbBrowserTabEnvironment(options) : null);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, Opened> _opened = new(StringComparer.Ordinal);

    // The InMemory backend's databases outlive their opening, as files do, until they are deleted.
    private readonly Dictionary<string, BlazeDbInMemoryStorage> _memory = new(StringComparer.Ordinal);

    // Per account, the collections asked to be deleted while its database could not be opened (DeleteReplicaAsync).
    private readonly Dictionary<string, HashSet<string>> _unread = new(StringComparer.Ordinal);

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
                if (opened.TabKey is { } received)
                {
                    try
                    {
                        options.EncryptionKeyReceived?.Invoke(services, account, [.. received]);
                    }
                    catch
                    {
                        await CloseAsync(opened).ConfigureAwait(false);
                        throw;
                    }
                }

                _opened[account] = opened;
                _unread.Remove(account); // it is in use again, so what was asked before no longer counts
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
    /// none of the account's replicas is open. A database that cannot be opened (its key is locked or gone, or it is damaged)
    /// is deleted unread by the call for the last collection it may hold (<see cref="BsyncBlazeDbCollectionRoster"/>); the
    /// calls before that one throw, and so does every call when it may hold one that is never asked for.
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

            if (!await ExistsAsync(account, cancellationToken).ConfigureAwait(false))
            {
                return;
            }

            var (opened, unreadable) = await TryOpenAsync(account, cancellationToken).ConfigureAwait(false);
            if (opened is not null)
            {
                await DeleteCollectionsAsync(account, opened, [collection], cancellationToken).ConfigureAwait(false);
                return;
            }

            if (!_unread.TryGetValue(account, out var asked))
            {
                _unread[account] = asked = new HashSet<string>(StringComparer.Ordinal);
            }

            asked.Add(collection);
            if (!await TryDeleteUnreadAsync(account, asked, cancellationToken).ConfigureAwait(false))
            {
                unreadable!.Throw();
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Deletes the collections' rows from a database opened for that, and the database once nothing is left in it, and
    /// closes it. The caller holds the gate.
    /// </summary>
    private async Task DeleteCollectionsAsync(string account, Opened opened, IReadOnlyCollection<string> names, CancellationToken cancellationToken)
    {
        var empty = false;
        try
        {
            await EnsureWriterAsync(opened, cancellationToken).ConfigureAwait(false);
            foreach (var name in names)
            {
                await BitBsyncStorageBlazeDb.DeleteReplicaAsync(opened.Database, name, cancellationToken).ConfigureAwait(false);
            }

            empty = !BsyncBlazeDbTables.Of(opened.Database).HoldsReplicas();
            if (!empty)
            {
                opened.Hub?.AnnounceChanged([.. names]);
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

    /// <summary>
    /// Deletes an encrypted account's collections at once when <paramref name="deleting"/> names every one the application
    /// registers: with the key at hand their rows, so a collection this version of the application does not know keeps its
    /// own, and otherwise the whole database unread. Returns the collections deleted; none when the database may hold another
    /// one (<see cref="BsyncBlazeDbCollectionRoster"/>), or needs no key.
    /// </summary>
    public async Task<IReadOnlyCollection<string>> DeleteReplicasAsync(string account, IReadOnlyCollection<string> deleting, CancellationToken cancellationToken)
    {
        var names = collections();
        if (options.EncryptionKey is null || names.Count == 0 || names.Except(deleting, StringComparer.Ordinal).Any())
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

            if (await ExistsAsync(account, cancellationToken).ConfigureAwait(false))
            {
                if ((await TryOpenAsync(account, cancellationToken).ConfigureAwait(false)).Database is { } opened)
                {
                    await DeleteCollectionsAsync(account, opened, names, cancellationToken).ConfigureAwait(false);
                }
                else if (!await TryDeleteUnreadAsync(account, deleting, cancellationToken).ConfigureAwait(false))
                {
                    return [];
                }
            }

            return names;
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

            if (!MayExist(account))
            {
                return;
            }

            // Multi-tab mode: a tab that has the replica open without being its writer would be left with the old key.
            await using var alone = _tabs is null ? null : await HoldAloneAsync(_tabs, account, cancellationToken).ConfigureAwait(false);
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
            catch (BlazeDbStorageQuotaExceededException error)
            {
                throw Quota(error);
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

    /// <summary>Waits up to <see cref="BsyncBlazeDbOptions.LockTimeout"/> until no tab has the account's database open, and keeps it so.</summary>
    private async Task<IAsyncDisposable> HoldAloneAsync(IBsyncBlazeDbTabEnvironment tabs, string account, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + options.LockTimeout;
        while (true)
        {
            if (await tabs.TryHoldAsync(account, exclusive: true, cancellationToken).ConfigureAwait(false) is { } held)
            {
                return held;
            }

            if (DateTime.UtcNow >= deadline)
            {
                throw new BsyncLocalStoreUnavailableException("blocked", "Another tab has the account's BlazeDb replica open; close it there before changing its key.");
            }

            await Task.Delay(100, cancellationToken).ConfigureAwait(false);
        }
    }

    // A full device is one of them: what must be written before the database opens (its encryption) does not fit, and
    // deleting it is what makes room.
    private static bool IsUnreadable(Exception error) =>
        error is BsyncReplicaKeyUnavailableException or BsyncLocalStoreUnavailableException { Reason: "key" or "error" or "quota" };

    private static BsyncLocalStoreUnavailableException Quota(BlazeDbStorageQuotaExceededException error) =>
        new("quota", "The storage quota is exhausted, so the account's BlazeDb replica could not be encrypted or opened; nothing was lost. Free some space and try again.", error);

    /// <summary>
    /// Opens the account's database to delete from it, or returns why it cannot be read: it is damaged, or its key is locked,
    /// gone or, whatever the application's callback failed with, not to be had now.
    /// </summary>
    private async Task<(Opened? Database, ExceptionDispatchInfo? Unreadable)> TryOpenAsync(string account, CancellationToken cancellationToken)
    {
        var keyFailed = false;
        try
        {
            return (await OpenAsync(account, cancellationToken, () => keyFailed = true).ConfigureAwait(false), null);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested && (keyFailed || IsUnreadable(error)))
        {
            return (null, ExceptionDispatchInfo.Capture(error));
        }
    }

    /// <summary>
    /// Deletes every file of the account's database without reading its rows, if it holds no collection but
    /// <paramref name="names"/>. Returns false, and deletes nothing, when it may hold another or that is not known. The caller
    /// holds the gate and nothing is open.
    /// </summary>
    private async Task<bool> TryDeleteUnreadAsync(string account, IReadOnlyCollection<string> names, CancellationToken cancellationToken)
    {
        var storage = await CreateWriterStorageAsync(account, cancellationToken).ConfigureAwait(false);
        try
        {
            if (await BsyncBlazeDbCollectionRoster.ReadAsync(storage, cancellationToken).ConfigureAwait(false) is not { } held || !held.IsSubsetOf(names))
            {
                return false;
            }

            // The roster goes last, so a deletion that is interrupted can be repeated.
            if (storage is IBlazeDbEnumerableStorage files)
            {
                foreach (var name in await files.ListAsync(CancellationToken.None).ConfigureAwait(false))
                {
                    if (name != BsyncBlazeDbCollectionRoster.FileName)
                    {
                        await storage.DeleteAsync(name, CancellationToken.None).ConfigureAwait(false);
                    }
                }
            }

            await BlazeDbDatabase.DeleteAsync(storage, CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            (storage as IDisposable)?.Dispose();
        }

        RemoveRemains(account);
        return true;
    }

    /// <summary>Forgets a database whose files are deleted.</summary>
    private void RemoveRemains(string account)
    {
        _memory.Remove(account);
        _unread.Remove(account);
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

    /// <summary>Whether the account may have a database: the InMemory backend and the files know; the browser is asked by opening.</summary>
    private bool MayExist(string account) => options.Backend switch
    {
        _ when _tabs is not null => true,
        BsyncBlazeDbBackend.InMemory => _memory.ContainsKey(account),
        _ when OperatingSystem.IsBrowser() => true,
        _ => System.IO.Directory.Exists(FolderOf(account)),
    };

    /// <summary>
    /// Whether there is anything to delete, without needing a key: a deletion that runs once the database is gone (the
    /// application's own one, which calls the storage's) must not ask for one, nor create the database again.
    /// </summary>
    private async Task<bool> ExistsAsync(string account, CancellationToken cancellationToken)
    {
        if (!MayExist(account) || (_tabs is null && !OperatingSystem.IsBrowser()))
        {
            return MayExist(account);
        }

        IBlazeDbStorage storage;
        try
        {
            storage = _tabs is null
                ? await CreateWriterStorageAsync(account, cancellationToken).ConfigureAwait(false)
                : await _tabs.CreateWriterStorageAsync(account, cancellationToken).ConfigureAwait(false);
        }
        catch (BlazeDbDatabaseLockedException)
        {
            return true; // another tab has it open
        }

        try
        {
            return storage is not IBlazeDbEnumerableStorage files || (await files.ListAsync(cancellationToken).ConfigureAwait(false)).Count > 0;
        }
        catch (NotSupportedException)
        {
            return true;
        }
        finally
        {
            (storage as IDisposable)?.Dispose();
        }
    }

    /// <param name="account">The account.</param>
    /// <param name="cancellationToken">Cancels the opening.</param>
    /// <param name="keyFailed">Called when the application's <see cref="BsyncBlazeDbOptions.EncryptionKey"/> threw, before its exception is rethrown.</param>
    private async Task<Opened> OpenAsync(string account, CancellationToken cancellationToken, Action? keyFailed = null)
    {
        if (_tabs is not null && options.ShareEncryptionKey && options.EncryptionKey is not null
            && await BsyncBlazeDbTabHub.AskForKeyAsync(_tabs, account, options.LockTimeout, cancellationToken).ConfigureAwait(false) is { } shared)
        {
            try
            {
                return await OpenAsync(account, shared, fromTab: true, cancellationToken).ConfigureAwait(false);
            }
            catch (BsyncLocalStoreUnavailableException error) when (error.Reason == "key")
            {
                // A tab that still has the key from before a change, or of a database deleted since, answered: ask the application.
            }
        }

        byte[]? key = null;
        if (options.EncryptionKey is { } ask)
        {
            try
            {
                key = await ask(services, account, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                keyFailed?.Invoke();
                throw;
            }
        }

        if (key is not null && key.Length != 32)
        {
            throw new ArgumentException("The encryption key must be 32 bytes.");
        }

        return await OpenAsync(account, key, fromTab: false, cancellationToken).ConfigureAwait(false);
    }

    /// <param name="account">The account.</param>
    /// <param name="key">The database's key, or null for none.</param>
    /// <param name="fromTab">
    /// Whether another tab gave the key: it must open the database there is. Only the application's own key ever encrypts a
    /// new or a plain one.
    /// </param>
    /// <param name="cancellationToken">Cancels the opening.</param>
    private async Task<Opened> OpenAsync(string account, byte[]? key, bool fromTab, CancellationToken cancellationToken)
    {
        if (_tabs is not null)
        {
            // A follower that takes the writer lock over must find its database too: another tab may have deleted it, and
            // creating it again here would put it under this tab's key.
            var existing = fromTab;
            IBlazeDbStorage? raw = null;
            BsyncBlazeDbCollectionRoster? roster = null;
            var hub = await BsyncBlazeDbTabHub.OpenAsync(
                _tabs,
                account,
                options.LockTimeout,
                (inner, readOnly, ct) =>
                {
                    raw = inner;
                    return WrapAsync(inner, readOnly, key, existing, ct);
                },
                async (storage, readOnly, ct) =>
                {
                    var database = await OpenDatabaseAsync(storage, readOnly, key, ct).ConfigureAwait(false);
                    roster = readOnly ? null : await RecordCollectionsAsync(database, raw!, ct).ConfigureAwait(false);
                    return database;
                },
                cancellationToken,
                options.ShareEncryptionKey,
                options.ShareEncryptionKey ? key : null,
                names => roster?.AddAsync(names, CancellationToken.None) ?? Task.CompletedTask).ConfigureAwait(false);
            existing = true;
            return new Opened(hub) { TabKey = fromTab ? key : null };
        }

        var inner = await CreateWriterStorageAsync(account, cancellationToken).ConfigureAwait(false);
        var storage = inner;
        try
        {
            storage = await WrapAsync(inner, readOnly: false, key, existing: false, cancellationToken).ConfigureAwait(false);
            var database = await OpenDatabaseAsync(storage, readOnly: false, key, cancellationToken).ConfigureAwait(false);
            await RecordCollectionsAsync(database, inner, cancellationToken).ConfigureAwait(false);
            return new Opened(database, storage);
        }
        catch
        {
            // The sealed storage owns the inner one.
            (storage as IDisposable)?.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Records, before a collection gets its first row, which ones the database a writer opened may hold: those with a replica
    /// in it, and the registered ones. Closes the database when that fails.
    /// </summary>
    private async Task<BsyncBlazeDbCollectionRoster> RecordCollectionsAsync(BlazeDbDatabase database, IBlazeDbStorage inner, CancellationToken cancellationToken)
    {
        try
        {
            return await BsyncBlazeDbCollectionRoster.CreateAsync(inner, BsyncBlazeDbTables.Of(database).Collections().Concat(collections()), cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await database.DisposeAsync().ConfigureAwait(false);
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
                    try
                    {
                        await BsyncBlazeDbEncryption.WriteCheckAsync(storage, cancellationToken).ConfigureAwait(false);
                    }
                    catch (Exception error) when (error is not (OperationCanceledException or OutOfMemoryException))
                    {
                        // A full device: the database is readable without its check, which the next writer writes.
                    }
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

            if (error is BlazeDbStorageQuotaExceededException full)
            {
                throw Quota(full);
            }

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
    /// first completes an interrupted key change, and encrypts a plain database in place when the account has a key now. With
    /// <paramref name="existing"/> the key must open the database there is: none, or a plain one, fails with <c>key</c>.
    /// </summary>
    private async Task<IBlazeDbStorage> WrapAsync(IBlazeDbStorage inner, bool readOnly, byte[]? key, bool existing, CancellationToken cancellationToken)
    {
        try
        {
            return await WrapCoreAsync(inner, readOnly, key, existing, cancellationToken).ConfigureAwait(false);
        }
        catch (BlazeDbStorageQuotaExceededException error)
        {
            throw Quota(error);
        }
    }

    private async Task<IBlazeDbStorage> WrapCoreAsync(IBlazeDbStorage inner, bool readOnly, byte[]? key, bool existing, CancellationToken cancellationToken)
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

        if (existing && !verified && !await BsyncBlazeDbEncryption.OpensManifestAsync(inner, key, cancellationToken).ConfigureAwait(false))
        {
            throw new BsyncLocalStoreUnavailableException("key", "The account's BlazeDb replica was deleted, or is encrypted with another key.");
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

        /// <summary>The key, when another tab gave it.</summary>
        public byte[]? TabKey { get; init; }

        public int Users { get; set; }
    }
}
