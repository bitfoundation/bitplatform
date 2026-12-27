using Microsoft.JSInterop;

namespace Bit.Bsync;

/// <summary>
/// The stores and locks behind one account's attachments, and how the files are kept: plain, encrypted, or on the way from
/// one to the other (<see cref="StateKey"/>). Every opener holds the account's files shared; encrypting them, changing their
/// key and deleting them need them alone, across tabs.
/// </summary>
internal sealed class BsyncBrowserAttachmentFiles : IAsyncDisposable
{
    private const string StateKey = "attachments-encryption";

    // "1|{Ready}|{key id}", "1|{Sealing}|{key id}" while plain files are being encrypted, "1|{Changing}|{old id}|{new id}".
    private const string Ready = "ready";
    private const string Sealing = "sealing";
    private const string Changing = "changing";

    // How long an opening waits for another tab: to finish encrypting the files, or to close the plain ones.
    private static readonly TimeSpan OpenTimeout = TimeSpan.FromSeconds(5);

    private readonly IJSRuntime _js;
    private readonly BsyncAccountScope _account;
    private readonly BsyncBrowserAccountResourceLock _lifetimes;
    private IAsyncDisposable? _held;
    private BsyncBrowserAttachmentKey? _key;
    private BsyncBrowserBlobEncryption? _encryption;

    private BsyncBrowserAttachmentFiles(IJSRuntime js, BsyncAccountScope account, BsyncIndexedDbOrchestrationStore metadata, BsyncBrowserBlobCacheLock locks, BsyncBrowserAccountResourceLock lifetimes)
    {
        (_js, _account, Metadata, Locks, _lifetimes) = (js, account, metadata, locks, lifetimes);
    }

    public BsyncIndexedDbOrchestrationStore Metadata { get; }

    public BsyncBrowserBlobCacheLock Locks { get; }

    private string PlainStore => $"bsync-blobs-{_account.StorageKey}";

    private string EncryptedStore => "encrypted-" + PlainStore;

    // Not the account's own lifetime lock: an application may hold that one alone while it deletes the attachments.
    private BsyncAccountScope Lifetime => new("Bsync.Attachments", _account.StorageKey, "files");

    public static async Task<BsyncBrowserAttachmentFiles> OpenAsync(IJSRuntime js, BsyncAccountScope account, CancellationToken cancellationToken)
    {
        var metadata = await BsyncIndexedDbOrchestrationStore.OpenAsync(js, account, cancellationToken).ConfigureAwait(false);
        BsyncBrowserBlobCacheLock? locks = null;
        try
        {
            locks = await BsyncBrowserBlobCacheLock.OpenAsync(js, account, cancellationToken).ConfigureAwait(false);
            return new BsyncBrowserAttachmentFiles(js, account, metadata, locks, await BsyncBrowserAccountResourceLock.OpenAsync(js, cancellationToken).ConfigureAwait(false));
        }
        catch
        {
            if (locks is not null)
            {
                await locks.DisposeAsync().ConfigureAwait(false);
            }

            await metadata.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>The store of an account whose files are not encrypted.</summary>
    public async Task<IBsyncBlobCache> OpenPlainAsync(CancellationToken cancellationToken)
    {
        await HoldAsync(exclusive: false, cancellationToken).ConfigureAwait(false);
        if (await StateAsync(cancellationToken).ConfigureAwait(false) is not null)
        {
            throw new BsyncLocalStoreUnavailableException("key", "The account's attachments are encrypted; open them with OpenEncryptedAsync and their key.");
        }

        return await BsyncBrowserBlobStore.OpenAsync(_js, PlainStore, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The store of an account whose files are encrypted with a key derived from <paramref name="encryptionKey"/>, encrypting plain ones first.</summary>
    public async Task<IBsyncBlobCache> OpenEncryptedAsync(byte[] encryptionKey, CancellationToken cancellationToken)
    {
        var key = _key = new BsyncBrowserAttachmentKey(encryptionKey);
        var started = TimeProvider.System.GetTimestamp();
        while (true)
        {
            await HoldAsync(exclusive: false, cancellationToken).ConfigureAwait(false);
            if (await StateAsync(cancellationToken).ConfigureAwait(false) is not (null or [Sealing, ..]))
            {
                break;
            }

            // The files must not change while they move, and no other tab may read them half moved. A tab that opens at the
            // same moment may have been first and holds the finished files shared from then on: so look again each time.
            await ReleaseAsync().ConfigureAwait(false);
            if (await TryHoldAsync(exclusive: true, cancellationToken).ConfigureAwait(false))
            {
                await SealAsync(key, cancellationToken).ConfigureAwait(false);
                await ReleaseAsync().ConfigureAwait(false);
                continue;
            }

            if (TimeProvider.System.GetElapsedTime(started) > OpenTimeout)
            {
                throw Blocked(exclusive: true);
            }

            await Task.Delay(Random.Shared.Next(20, 80), cancellationToken).ConfigureAwait(false);
        }

        RequireKey(await StateAsync(cancellationToken).ConfigureAwait(false), key.Id);
        var cache = await CacheAsync(key, key.Id, cancellationToken).ConfigureAwait(false);
        await cache.ReconcileAbandonedAsync(cancellationToken).ConfigureAwait(false);
        return cache;
    }

    /// <summary>Encrypts every file with <paramref name="newKey"/> instead of <paramref name="currentKey"/>, continuing an interrupted change.</summary>
    public async Task RotateAsync(byte[] currentKey, byte[] newKey, CancellationToken cancellationToken)
    {
        await HoldAsync(exclusive: true, cancellationToken).ConfigureAwait(false);
        var key = _key = new BsyncBrowserAttachmentKey(newKey);
        var current = key.Add(currentKey);
        switch (await StateAsync(cancellationToken).ConfigureAwait(false))
        {
            case null:
            case [Ready, var id] when id == key.Id:
                return;
            case [Ready or Sealing, var id] when id == current:
                break;
            case [Changing, var from, var to] when from == current && to == key.Id:
                break;
            case [Changing, ..]:
                throw Interrupted();
            default:
                throw WrongKey();
        }

        // Plain files left by an interrupted encryption are encrypted with the new key along with the others. They were
        // checked before it began.
        await WriteStateAsync([Changing, current, key.Id], cancellationToken).ConfigureAwait(false);
        var cache = await CacheAsync(key, key.Id, cancellationToken).ConfigureAwait(false);
        await MovePlainAsync(cache, cancellationToken).ConfigureAwait(false);
        foreach (var hash in await cache.ListRecordedAsync(cancellationToken).ConfigureAwait(false))
        {
            if (!await FitsAsync(cache, hash, () => cache.RotateReadableAsync(hash, cancellationToken), cancellationToken).ConfigureAwait(false))
            {
                await cache.DeleteAsync(hash, cancellationToken).ConfigureAwait(false);
                await cache.DiscardPartialAsync(hash, cancellationToken).ConfigureAwait(false);
                await cache.ReconcileAbandonedAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        await WriteStateAsync([Ready, key.Id], cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Deletes the files, plain and encrypted, and everything recorded about them. Needs no key.</summary>
    public async Task DeleteAsync(CancellationToken cancellationToken)
    {
        await HoldAsync(exclusive: true, cancellationToken).ConfigureAwait(false);
        await BsyncBrowserBlobStore.DeleteAllAsync(_js, PlainStore, cancellationToken).ConfigureAwait(false);
        await BsyncBrowserBlobStore.DeleteAllAsync(_js, EncryptedStore, cancellationToken).ConfigureAwait(false);
        foreach (var prefix in (string[])[.. BsyncEncryptedBlobCache.MetadataPrefixes, .. BsyncManagedBlobCache.MetadataPrefixes, .. BsyncBlobTransferManager.MetadataPrefixes, StateKey])
        {
            while (await Metadata.ReadPageAsync(prefix, null, 500, cancellationToken).ConfigureAwait(false) is { Count: > 0 } page)
            {
                if (!await Metadata.TryWriteAsync([.. page.Select(record => new BsyncOrchestrationMutation(record.Key, record.Revision, null))], cancellationToken: cancellationToken).ConfigureAwait(false))
                {
                    throw new BsyncLocalStoreUnavailableException("blocked", "The account's attachments changed while they were being deleted; stop their transfers and try again.");
                }
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await ReleaseAsync().ConfigureAwait(false);
        _key?.Dispose();
        if (_encryption is not null)
        {
            await _encryption.DisposeAsync().ConfigureAwait(false);
        }

        await _lifetimes.DisposeAsync().ConfigureAwait(false);
        await Metadata.DisposeAsync().ConfigureAwait(false);
        await Locks.DisposeAsync().ConfigureAwait(false);
    }

    private static BsyncLocalStoreUnavailableException WrongKey() => new("key", "The account's attachments are encrypted with another key.");

    private static BsyncLocalStoreUnavailableException Interrupted() => new("key", "A key change of the account's attachments was interrupted; call RotateKeyAsync again with the same two keys.");

    private static void RequireKey(string[]? state, string id)
    {
        if (state is [Changing, ..])
        {
            throw Interrupted();
        }

        if (state is not [Ready, var current] || current != id)
        {
            throw WrongKey();
        }
    }

    private async Task SealAsync(BsyncBrowserAttachmentKey key, CancellationToken cancellationToken)
    {
        switch (await StateAsync(cancellationToken).ConfigureAwait(false))
        {
            case null:
                await CheckPlainAsync(cancellationToken).ConfigureAwait(false);
                await WriteStateAsync([Sealing, key.Id], cancellationToken).ConfigureAwait(false);
                break;
            case [Sealing, var id] when id == key.Id:
                break;
            case [Sealing, ..]:
                throw WrongKey();
            default:
                return; // another tab was first, or a key change was interrupted: the caller looks again
        }

        await MovePlainAsync(await CacheAsync(key, key.Id, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
        await WriteStateAsync([Ready, key.Id], cancellationToken).ConfigureAwait(false);
    }

    private async Task<BsyncEncryptedBlobCache> CacheAsync(BsyncBrowserAttachmentKey key, string id, CancellationToken cancellationToken)
    {
        _encryption ??= await BsyncBrowserBlobEncryption.OpenAsync(_js, cancellationToken).ConfigureAwait(false);
        var store = await BsyncBrowserBlobStore.OpenAsync(_js, EncryptedStore, cancellationToken).ConfigureAwait(false);
        return new BsyncEncryptedBlobCache(store, Metadata, Locks, key, new BsyncLocalKeyReference(_account, id, 1), _encryption);
    }

    /// <summary>Refuses, before anything changes, to encrypt a file that is too large and exists nowhere else yet.</summary>
    private async Task CheckPlainAsync(CancellationToken cancellationToken)
    {
        var plain = await BsyncBrowserBlobStore.OpenAsync(_js, PlainStore, cancellationToken).ConfigureAwait(false);
        foreach (var hash in await TooLargeAsync(plain, cancellationToken).ConfigureAwait(false))
        {
            if (await IsOnlyCopyAsync(plain, hash, cancellationToken).ConfigureAwait(false))
            {
                throw new BsyncBlobCapacityException();
            }
        }
    }

    /// <summary>
    /// Encrypts the plain files, deleting each once its encrypted copy is stored, so an interrupted or refused move goes on
    /// where it stopped and needs room for one file only. Unfinished downloads, damaged files and those there is no room for
    /// are downloaded again when needed; one that is too large to be kept encrypted is only on the server from then on.
    /// The plain store stays behind, empty and retired: a build from before there were encrypted attachments looks at neither
    /// the lock nor the state, and would keep new files there that nobody encrypts or finds.
    /// </summary>
    private async Task MovePlainAsync(BsyncEncryptedBlobCache cache, CancellationToken cancellationToken)
    {
        // What an earlier attempt could not finish takes the room this one needs.
        await cache.ReconcileAbandonedAsync(cancellationToken).ConfigureAwait(false);
        var plain = await BsyncBrowserBlobStore.RetireAsync(_js, PlainStore, cancellationToken).ConfigureAwait(false);
        try
        {
            foreach (var hash in await TooLargeAsync(plain, cancellationToken).ConfigureAwait(false))
            {
                await plain.DeleteAsync(hash, cancellationToken).ConfigureAwait(false);
            }

            foreach (var hash in await plain.ListAsync(cancellationToken).ConfigureAwait(false))
            {
                var fits = await FitsAsync(plain, hash, () => cache.TryMigrateAsync(plain, hash, cancellationToken), cancellationToken).ConfigureAwait(false);
                await plain.DeleteAsync(hash, cancellationToken).ConfigureAwait(false);
                if (!fits)
                {
                    await cache.ReconcileAbandonedAsync(cancellationToken).ConfigureAwait(false);
                }
            }

            await plain.ClearRetiredAsync().ConfigureAwait(false);
        }
        finally
        {
            await plain.ReleaseRetiredAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Runs <paramref name="write"/>, which stores a file again. False when there is no room for that and the server has the
    /// file; with a file that is nowhere else, a full device is the caller's to solve.
    /// </summary>
    private async Task<bool> FitsAsync(IBsyncBlobCache store, string hash, Func<Task> write, CancellationToken cancellationToken)
    {
        try
        {
            await write().ConfigureAwait(false);
            return true;
        }
        catch (BsyncLocalStoreUnavailableException error) when (error.Reason == "quota")
        {
            if (await IsOnlyCopyAsync(store, hash, cancellationToken).ConfigureAwait(false))
            {
                throw;
            }

            return false;
        }
    }

    /// <summary>
    /// Whether the file may exist on this device only: a document this device has not synced names it, the application pinned
    /// it, or its upload has not finished. Every other pin (a finished upload, a download kept offline, a package, a reader
    /// whose tab was closed) is of a file the server has.
    /// </summary>
    private async Task<bool> IsOnlyCopyAsync(IBsyncBlobCache store, string hash, CancellationToken cancellationToken)
    {
        var entries = new BsyncManagedBlobCache(store, Metadata, Locks, long.MaxValue, long.MaxValue);
        foreach (var owner in (await entries.GetEntryAsync(hash, cancellationToken).ConfigureAwait(false)).Owners)
        {
            if (owner.StartsWith(BsyncAttachments.OwnerPrefix, StringComparison.Ordinal) || owner.StartsWith("app/", StringComparison.Ordinal)
                || await BsyncBlobTransferManager.IsUnfinishedUploadAsync(Metadata, owner, cancellationToken).ConfigureAwait(false))
            {
                return true;
            }
        }

        return false;
    }

    private static async Task<List<string>> TooLargeAsync(BsyncBrowserBlobStore plain, CancellationToken cancellationToken)
    {
        List<string> found = [];
        foreach (var hash in await plain.ListAsync(cancellationToken).ConfigureAwait(false))
        {
            if (await plain.SizeAsync(hash, cancellationToken).ConfigureAwait(false) > BsyncBrowserAttachments.MaximumEncryptedFileBytes)
            {
                found.Add(hash);
            }
        }

        return found;
    }

    private async Task<string[]?> StateAsync(CancellationToken cancellationToken)
    {
        if (await Metadata.ReadAsync(StateKey, cancellationToken).ConfigureAwait(false) is not { } record)
        {
            return null;
        }

        return record.Payload.Split('|') is ["1", .. var state]
            ? state
            : throw new BsyncLocalStoreUnavailableException("outdated", "A newer version of the application encrypted the account's attachments; reload this one.");
    }

    private async Task WriteStateAsync(string[] state, CancellationToken cancellationToken)
    {
        var record = await Metadata.ReadAsync(StateKey, cancellationToken).ConfigureAwait(false);
        if (!await Metadata.TryWriteAsync([new(StateKey, record?.Revision, string.Join('|', ["1", .. state]))], cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            throw new IOException("The state of the attachments' encryption changed outside its lock.");
        }
    }

    private async Task HoldAsync(bool exclusive, CancellationToken cancellationToken)
    {
        var started = TimeProvider.System.GetTimestamp();
        while (!await TryHoldAsync(exclusive, cancellationToken).ConfigureAwait(false))
        {
            if (TimeProvider.System.GetElapsedTime(started) > OpenTimeout)
            {
                throw Blocked(exclusive);
            }

            await Task.Delay(50, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<bool> TryHoldAsync(bool exclusive, CancellationToken cancellationToken) =>
        (_held = await _lifetimes.TryAcquireAsync(Lifetime, exclusive, cancellationToken).ConfigureAwait(false)) is not null;

    private static BsyncLocalStoreUnavailableException Blocked(bool exclusive) => new("blocked", exclusive
        ? "The account's attachments are open, here or in another tab; dispose them there first."
        : "Another tab is encrypting or deleting the account's attachments; try again in a moment.");

    private async Task ReleaseAsync()
    {
        if (_held is { } held)
        {
            _held = null;
            await held.DisposeAsync().ConfigureAwait(false);
        }
    }
}
