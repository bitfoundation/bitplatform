using System.Text.Json;

namespace Bit.Bsync;

public sealed partial class BsyncCoordinator
{
    private readonly SemaphoreSlim _accountLifecycle = new(1, 1);
    private BsyncAccountScope? _account;
    private IAsyncDisposable? _accountAccess;

    /// <summary>Account opened through the coordinator's lifecycle API, or null. Legacy per-session opens are not included.</summary>
    public BsyncAccountScope? Account => _account;

    /// <summary>
    /// Stops the previous account, opens every replica locally with networking disabled, and optionally enables replication.
    /// Sessions receive account.StorageKey as their account string. Bind transports to this identity; never mutate credentials
    /// on a shared client until SuspendAccountAsync has completed. A pending deletion is resumed before any replica opens.
    /// </summary>
    public async Task<BsyncAccountOpenResult> OpenAccountAsync(BsyncAccountScope account, bool enableReplication = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);
        await _accountLifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await StopAccountCoreAsync().ConfigureAwait(false);
            try
            {
                _accountAccess = await AcquireAccountAccessAsync(account, exclusive: false, cancellationToken).ConfigureAwait(false);
                if (_options.AccountCatalog is { } catalog && await catalog.ReadAsync(DeletionKey(account), cancellationToken).ConfigureAwait(false) is { } deletion)
                {
                    var journal = JsonSerializer.Deserialize(deletion.Payload, BsyncAccountLifecycleJson.Default.BsyncAccountDeletionJournal)!;
                    if (journal.Version == 1 && journal.Resources.SequenceEqual(journal.Completed))
                    {
                        if (!await catalog.TryWriteAsync([new(deletion.Key, deletion.Revision, null)], cancellationToken: cancellationToken).ConfigureAwait(false))
                            throw new InvalidOperationException("Account deletion changed concurrently; retry open.");
                    }
                    else
                    {
                        if (_accountAccess is { } access) { await access.DisposeAsync().ConfigureAwait(false); _accountAccess = null; }
                        await using var exclusive = await AcquireAccountAccessAsync(account, exclusive: true, cancellationToken).ConfigureAwait(false);
                        await CompleteDeletionAsync(account, cancellationToken).ConfigureAwait(false);
                        return new(BsyncAccountOpenState.Stopped, account, new(0, 0, 0));
                    }
                }
                foreach (var member in Snapshot())
                {
                    await member.Session.SetReplicationEnabledAsync(false, cancellationToken).ConfigureAwait(false);
                    await member.Session.OpenAsync(account.StorageKey, cancellationToken).ConfigureAwait(false);
                }
                _account = account;
                var work = await PendingWorkCoreAsync(cancellationToken).ConfigureAwait(false);
                if (enableReplication)
                {
                    try { await EnableAccountCoreAsync(cancellationToken).ConfigureAwait(false); }
                    catch (BsyncAccountCredentialsUnavailableException) { return new(BsyncAccountOpenState.CredentialsRequired, account, work); }
                }
                return new(BsyncAccountOpenState.Opened, account, work);
            }
            catch (BsyncAccountResourcesInUseException)
            {
                await StopAccountCoreAsync().ConfigureAwait(false);
                return new(BsyncAccountOpenState.InUse, account, null);
            }
            catch (BsyncReplicaKeyUnavailableException error)
            {
                // The collections keep saying why, so a page bound to the status can offer to unlock the key.
                await StopAccountCoreAsync(keepFailures: true).ConfigureAwait(false);
                return new(error.Locked ? BsyncAccountOpenState.Locked : BsyncAccountOpenState.KeyUnavailable, account, null);
            }
            catch (BsyncLocalStoreUnavailableException)
            {
                await StopAccountCoreAsync(keepFailures: true).ConfigureAwait(false);
                return new(BsyncAccountOpenState.StorageUnavailable, account, null);
            }
            catch (BsyncReplicaMigrationPendingException)
            {
                await StopAccountCoreAsync().ConfigureAwait(false);
                return new(BsyncAccountOpenState.Migrating, account, null);
            }
            catch { await StopAccountCoreAsync().ConfigureAwait(false); throw; }
        }
        finally { _accountLifecycle.Release(); }
    }

    /// <summary>Cancels and joins network and registered resource work while preserving local replicas and pending work.</summary>
    public async Task SuspendAccountAsync(CancellationToken cancellationToken = default)
    {
        await _accountLifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try { await SuspendAccountCoreAsync().ConfigureAwait(false); }
        finally { _accountLifecycle.Release(); }
    }

    /// <summary>Enables replication after the host credential check. Unavailable credentials throw BsyncAccountCredentialsUnavailableException and preserve local access.</summary>
    public async Task ResumeAccountAsync(CancellationToken cancellationToken = default)
    {
        await _accountLifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_account is null) throw new InvalidOperationException("No account is open.");
            await EnableAccountCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally { _accountLifecycle.Release(); }
    }

    /// <summary>Stops work and closes the replicas without discarding data. Idempotent.</summary>
    public async Task CloseAccountAsync(CancellationToken cancellationToken = default)
    {
        await _accountLifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try { await StopAccountCoreAsync().ConfigureAwait(false); }
        finally { _accountLifecycle.Release(); }
    }

    /// <summary>Reads current local pending work. Hosts should suspend first when they need a settled network state.</summary>
    public async Task<BsyncAccountPendingWork> GetPendingWorkAsync(CancellationToken cancellationToken = default)
    {
        await _accountLifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try { return await PendingWorkCoreAsync(cancellationToken).ConfigureAwait(false); }
        finally { _accountLifecycle.Release(); }
    }

    /// <summary>
    /// Deletes an account using a durable journal in AccountCatalog. Open the account before starting deletion so pending
    /// work can be checked. Interrupted deletion can be retried without reopening. Returns false when PreservePending refuses.
    /// Hosts must quiesce UI writes before deletion/export. Resource names are journaled; changing them mid-deletion is refused.
    /// Without AccountResourceLock, replication is suspended while pending work is checked; a refused deletion (or a failed
    /// export) enables it again for the collections that replicated before, so the pending work can still upload.
    /// With AccountResourceLock configured, deletion closes this account first, refuses other open lifetimes, then reopens
    /// locally under exclusive access to recheck pending work. Even a refused deletion leaves that account closed.
    /// Only the account being deleted is stopped: a deletion retried while another account is open leaves that one open.
    /// </summary>
    public async Task<bool> DeleteAccountAsync(BsyncAccountScope account, BsyncAccountDeletionPolicy policy = BsyncAccountDeletionPolicy.PreservePending,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);
        if (!Enum.IsDefined(policy)) throw new ArgumentOutOfRangeException(nameof(policy));
        var catalog = _options.AccountCatalog ?? throw new InvalidOperationException("Account deletion requires a durable AccountCatalog outside the deleted resources.");
        await _accountLifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_options.AccountResourceLock is not null)
                return await DeleteWithResourceLockAsync(account, policy, cancellationToken).ConfigureAwait(false);
            if (await catalog.ReadAsync(DeletionKey(account), cancellationToken).ConfigureAwait(false) is null)
            {
                if (_account != account) throw new InvalidOperationException("Open the account before starting deletion to inspect pending work.");
                if (Snapshot().Any(m => !m.Session.CanDeleteReplica)) throw new InvalidOperationException("Every collection must provide DeleteReplica.");
                var resources = ResourceNames();
                var replicating = Snapshot().Where(m => m.Session.ReplicationEnabled).ToList();
                await SuspendAccountCoreAsync().ConfigureAwait(false);
                var deleting = false;
                try
                {
                    var pending = await PendingWorkCoreAsync(cancellationToken).ConfigureAwait(false);
                    if (pending.HasWork && policy == BsyncAccountDeletionPolicy.PreservePending) return false;
                    if (policy == BsyncAccountDeletionPolicy.ExportPending)
                    {
                        var export = _options.ExportAccountWork ?? throw new InvalidOperationException("Configure a durable ExportAccountWork callback.");
                        await export(account, cancellationToken).ConfigureAwait(false);
                    }
                    deleting = true; // from here another owner may be deleting too: replication stays suspended
                }
                finally
                {
                    // Refused before anything was journaled: the pending work must still be able to upload.
                    if (!deleting)
                        foreach (var member in replicating) await member.Session.SetReplicationEnabledAsync(true, CancellationToken.None).ConfigureAwait(false);
                }
                var journal = new BsyncAccountDeletionJournal(1, resources, []);
                if (!await catalog.TryWriteAsync([new(DeletionKey(account), null, JsonSerializer.Serialize(journal, BsyncAccountLifecycleJson.Default.BsyncAccountDeletionJournal))],
                    cancellationToken: cancellationToken).ConfigureAwait(false)) throw new InvalidOperationException("Another owner started account deletion; retry.");
            }
            await StopDeletedAccountAsync(account).ConfigureAwait(false);
            await CompleteDeletionAsync(account, cancellationToken).ConfigureAwait(false);
            return true;
        }
        finally { _accountLifecycle.Release(); }
    }

    private static string DeletionKey(BsyncAccountScope account) => "deleting/" + account.StorageKey;

    // Stops the account being deleted, never another one: a retried deletion may run while a different account is open.
    private async Task StopDeletedAccountAsync(BsyncAccountScope account)
    {
        if (_account == account)
        {
            await StopAccountCoreAsync().ConfigureAwait(false);
            return;
        }

        // A session may still hold the deleted account's replica outside the coordinator's lifecycle.
        foreach (var member in Snapshot()) await member.Session.CloseAsync(account.StorageKey).ConfigureAwait(false);
    }

    private async ValueTask<IAsyncDisposable?> AcquireAccountAccessAsync(BsyncAccountScope account, bool exclusive, CancellationToken token)
    {
        if (_options.AccountResourceLock is not { } provider) return null;
        return await provider.TryAcquireAsync(account, exclusive, token).ConfigureAwait(false) ?? throw new BsyncAccountResourcesInUseException();
    }

    private async Task<bool> DeleteWithResourceLockAsync(BsyncAccountScope account, BsyncAccountDeletionPolicy policy, CancellationToken token)
    {
        var wasOpen = _account == account;
        await StopDeletedAccountAsync(account).ConfigureAwait(false);
        await using var exclusive = await AcquireAccountAccessAsync(account, exclusive: true, token).ConfigureAwait(false);
        try
        {
            var catalog = _options.AccountCatalog!;
            if (await catalog.ReadAsync(DeletionKey(account), token).ConfigureAwait(false) is null)
            {
                if (!wasOpen) throw new InvalidOperationException("Open the account before starting deletion to inspect pending work.");
                if (Snapshot().Any(m => !m.Session.CanDeleteReplica)) throw new InvalidOperationException("Every collection must provide DeleteReplica.");
                var resources = ResourceNames();
                // Another shared owner could have written during the close/exclusive-acquire gap. Re-read the real
                // replicas under exclusive ownership rather than trusting the earlier status or pending count.
                foreach (var member in Snapshot())
                {
                    await member.Session.SetReplicationEnabledAsync(false, token).ConfigureAwait(false);
                    await member.Session.OpenAsync(account.StorageKey, token).ConfigureAwait(false);
                }
                _account = account;
                var pending = await PendingWorkCoreAsync(token).ConfigureAwait(false);
                if (pending.HasWork && policy == BsyncAccountDeletionPolicy.PreservePending) return false;
                if (policy == BsyncAccountDeletionPolicy.ExportPending)
                {
                    var export = _options.ExportAccountWork ?? throw new InvalidOperationException("Configure a durable ExportAccountWork callback.");
                    await export(account, token).ConfigureAwait(false);
                }
                var journal = new BsyncAccountDeletionJournal(1, resources, []);
                if (!await catalog.TryWriteAsync([new(DeletionKey(account), null, JsonSerializer.Serialize(journal, BsyncAccountLifecycleJson.Default.BsyncAccountDeletionJournal))],
                    cancellationToken: token).ConfigureAwait(false)) throw new InvalidOperationException("Account deletion changed concurrently; retry.");
            }
            await StopDeletedAccountAsync(account).ConfigureAwait(false);
            await CompleteDeletionAsync(account, token).ConfigureAwait(false);
            return true;
        }
        finally
        {
            // Closes the replicas this deletion reopened; another open account stays open.
            if (_account == account) await StopAccountCoreAsync().ConfigureAwait(false);
        }
    }

    private string[] ResourceNames()
    {
        var names = Snapshot().Select(m => "collection/" + m.Coordination.Name)
            .Concat(_options.AccountResources.Select(r => "resource/" + r.Name)).ToArray();
        if (names.Distinct(StringComparer.Ordinal).Count() != names.Length) throw new InvalidOperationException("Account resource names must be unique.");
        return names;
    }

    private async Task CompleteDeletionAsync(BsyncAccountScope account, CancellationToken token)
    {
        var catalog = _options.AccountCatalog!;
        var record = await catalog.ReadAsync(DeletionKey(account), token).ConfigureAwait(false);
        if (record is null) return;
        var journal = JsonSerializer.Deserialize(record.Payload, BsyncAccountLifecycleJson.Default.BsyncAccountDeletionJournal)!;
        if (journal.Version != 1 || !journal.Resources.SequenceEqual(ResourceNames()))
            throw new InvalidOperationException("Deletion schema/resource registration changed; retain the journal and restore the registered resources.");
        // Collections already completed are named too: their replicas are gone, so nothing else keeps a shared database.
        var together = journal.Resources.Except(journal.Completed, StringComparer.Ordinal).Any(IsCollection)
            ? await DeleteTogetherAsync(account.StorageKey, Snapshot(), token).ConfigureAwait(false)
            : [];
        foreach (var name in journal.Resources.Except(journal.Completed, StringComparer.Ordinal))
        {
            if (IsCollection(name))
            {
                var member = Snapshot().Single(m => "collection/" + m.Coordination.Name == name);
                if (!together.Contains(member)) await member.Session.DeleteReplicaAsync(account.StorageKey, token).ConfigureAwait(false);
            }
            else
            {
                var resource = _options.AccountResources.Single(r => "resource/" + r.Name == name);
                await resource.StopAsync(account, token).ConfigureAwait(false);
                await resource.DeleteAsync(account, token).ConfigureAwait(false);
            }
            journal = journal with { Completed = [.. journal.Completed, name] };
            if (!await catalog.TryWriteAsync([new(record.Key, record.Revision, JsonSerializer.Serialize(journal, BsyncAccountLifecycleJson.Default.BsyncAccountDeletionJournal))],
                cancellationToken: token).ConfigureAwait(false)) throw new InvalidOperationException("Deletion journal changed concurrently; retry.");
            record = (await catalog.ReadAsync(record.Key, token).ConfigureAwait(false))!;
        }
        // Keep a completed tombstone until explicit open, so repeated deletes remain idempotent after process restart.
    }

    private static bool IsCollection(string resource) => resource.StartsWith("collection/", StringComparison.Ordinal);

    private async Task<BsyncAccountPendingWork> PendingWorkCoreAsync(CancellationToken token)
    {
        // Counted in the open account's replicas: a session that holds another account's replica refuses (I24).
        var summaries = await Task.WhenAll(Snapshot().Select(m => m.Session.PendingWorkAsync(_account?.StorageKey, token))).ConfigureAwait(false);
        long resourcePending = 0; var unknown = 0;
        if (_account is { } account)
        {
            foreach (var resource in _options.AccountResources)
            {
                if (resource.InspectPendingAsync is not { } inspect) { unknown++; continue; }
                var work = await inspect(account, token).ConfigureAwait(false);
                if (work.Pending < 0) throw new InvalidOperationException("A resource reported an invalid pending-work count.");
                resourcePending = checked(resourcePending + work.Pending);
                if (!work.Known) unknown++;
            }
        }
        return new(summaries.Sum(s => s.Pending), summaries.Sum(s => s.Conflicts), summaries.Sum(s => s.Rejected))
        { ResourcePending = resourcePending, UnknownResources = unknown };
    }

    private async Task EnableAccountCoreAsync(CancellationToken token)
    {
        if (_account is null) throw new InvalidOperationException("No account is open.");
        // Quiesce any previous network work before the host examines/replaces credentials for this exact account.
        await SuspendAccountCoreAsync().ConfigureAwait(false);
        if (_options.CheckNetworkCredentialsAsync is { } credentials && !await credentials(_account, token).ConfigureAwait(false))
            throw new BsyncAccountCredentialsUnavailableException();
        foreach (var member in Snapshot()) await member.Session.SetReplicationEnabledAsync(true, token).ConfigureAwait(false);
    }

    private async Task SuspendAccountCoreAsync()
    {
        foreach (var member in Snapshot()) await member.Session.SetReplicationEnabledAsync(false, CancellationToken.None).ConfigureAwait(false);
        await StopHintsAsync().ConfigureAwait(false);
        if (_account is { } account)
            foreach (var resource in _options.AccountResources) await resource.StopAsync(account, CancellationToken.None).ConfigureAwait(false);
    }

    /// <param name="keepFailures">Whether a collection whose replica did not open goes on reporting that as its status.</param>
    private async Task StopAccountCoreAsync(bool keepFailures = false)
    {
        await SuspendAccountCoreAsync().ConfigureAwait(false);
        foreach (var member in Snapshot())
            await (keepFailures ? member.Session.CloseReplicaAsync() : member.Session.StopAsync()).ConfigureAwait(false);
        await ForgetAccountAsync().ConfigureAwait(false);
    }

    private async Task ForgetAccountAsync()
    {
        _account = null;
        if (_accountAccess is { } access) { await access.DisposeAsync().ConfigureAwait(false); _accountAccess = null; }
    }
}
