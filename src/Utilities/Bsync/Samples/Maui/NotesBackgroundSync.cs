using Bit.Bsync.Samples.Core;
using Microsoft.Extensions.Logging;

namespace Bit.Bsync.Samples.Maui;

/// <summary>
/// Background sync of the notes replica, wired into the app's own startup (docs/guide.md, "Background sync in an existing
/// MAUI app"). The platform bootstrap calls <see cref="Start"/> on every process launch, including a launch the OS makes
/// only to run background work: Android <c>MainApplication.OnCreate</c>, iOS and Mac Catalyst
/// <c>AppDelegate.FinishedLaunching</c>, and the Windows <c>App</c> (no OS scheduler there: the work waits for the next
/// foreground reconciliation).
/// <para>
/// The durable catalog (<c>background.db</c> next to the replicas) lists the accounts the foreground opened. A background
/// run resolves an account only from it, refuses one that is being deleted, takes the account's resource lock and opens a
/// fresh session of its own (never the UI's), and never registers an account or creates a key.
/// </para>
/// </summary>
/// <param name="directory">The data folder that holds the replicas.</param>
/// <param name="sessionOptions">The notes session options; every background run builds a fresh session from them.</param>
/// <param name="logging">Logs the background sessions (category <c>Bsync.SyncSession</c>), as the UI's session is.</param>
public sealed class NotesBackgroundSync(string directory, Func<BsyncSessionOptions<Note>> sessionOptions, ILoggerFactory? logging = null)
{
    private const string ApplicationName = "com.bsync.samples.notes", EnvironmentName = "sample";
    private static readonly BsyncAccountScope CatalogScope = new(ApplicationName, EnvironmentName, "catalog");
    private IBsyncBackgroundWorkScheduler _scheduler = new ForegroundOnly();
    private Func<BsyncAccountScope, CancellationToken, Task>? _cancel;

    /// <summary>
    /// The priority of the requests made when the app leaves the foreground. With 1 or more and
    /// <c>BsyncWorkManagerScheduler.ForegroundNotification</c> set, Android runs them as long-running work in a
    /// <c>dataSync</c> foreground service.
    /// </summary>
    public static int Priority { get; set; }

    /// <summary>The local account boundary of a session account name. Its <c>StorageKey</c> names the OS work.</summary>
    public static BsyncAccountScope Scope(string account) => new(ApplicationName, EnvironmentName, account);

    private string CatalogPath => Path.Combine(directory, "background.db");
    private BsyncFileAccountResourceLock Locks => new(Path.Combine(directory, "account-locks"));
    private static string Registered(BsyncAccountScope scope) => "registered/" + scope.StorageKey;
    private static string Deleting(BsyncAccountScope scope) => "deleting/" + scope.StorageKey;
    private static BsyncOrchestrationMutation[] Write(string key, string? revision, string? payload) => [new(key, revision, payload)];
    private Task<BsyncSqliteOrchestrationStore> CatalogAsync(CancellationToken cancellationToken) =>
        BsyncSqliteOrchestrationStore.OpenAsync(CatalogPath, CatalogScope, cancellationToken: cancellationToken);

    /// <summary>
    /// Configures <see cref="BsyncBackgroundSyncRuntime.Current"/>. Call it from the platform bootstrap on every launch,
    /// before the OS can deliver background work. <paramref name="cancel"/> cancels an account's OS work on deletion.
    /// </summary>
    public void Start(IBsyncBackgroundWorkScheduler? scheduler, Func<BsyncAccountScope, CancellationToken, Task>? cancel = null)
    {
        _scheduler = scheduler ?? new ForegroundOnly();
        _cancel = cancel;
        Directory.CreateDirectory(directory);
        BsyncBackgroundSyncRuntime.Current = new(OpenAsync, PendingAccountsAsync);
        Log($"background runtime configured ({_scheduler.GetType().Name})");
    }

    /// <summary>Records an account the foreground opened, so background runs may resolve it. Foreground only.</summary>
    public async Task RegisterAsync(string account, CancellationToken cancellationToken = default)
    {
        var scope = Scope(account);
        await using var catalog = await CatalogAsync(cancellationToken).ConfigureAwait(false);
        var existing = await catalog.ReadAsync(Registered(scope), cancellationToken).ConfigureAwait(false);
        // An interrupted deletion keeps the account fenced until DeleteAccountAsync runs again.
        if (existing?.Payload == account || await catalog.ReadAsync(Deleting(scope), cancellationToken).ConfigureAwait(false) is not null) return;
        await catalog.TryWriteAsync(Write(Registered(scope), existing?.Revision, account), cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Called when the app leaves the foreground: unsynced writes are already committed to the replica, so this persists a
    /// background request (the dispatcher writes it before it calls the OS scheduler) and asks the OS to run it.
    /// </summary>
    public async Task RequestPendingAsync(BsyncSession<Note> session)
    {
        try
        {
            if (session.Account is not { } account || session.Status.Pending == 0) return;
            var scope = Scope(account);
            await using var catalog = await CatalogAsync(CancellationToken.None).ConfigureAwait(false);
            if (await catalog.ReadAsync(Registered(scope)).ConfigureAwait(false) is null
                || await catalog.ReadAsync(Deleting(scope)).ConfigureAwait(false) is not null) return;
            var outcome = await new BsyncBackgroundWorkDispatcher(catalog)
                .RequestAsync(new(scope, Priority, new(RequiresNetwork: true)), _scheduler).ConfigureAwait(false);
            Log($"requested background sync: {session.Status.Pending} pending, priority {Priority}, {outcome}");
        }
        catch (Exception error)
        {
            // Durable writes stay in the replica; the next launch or resume reconciles them.
            Log($"background request failed: {error.GetType().Name}: {error.Message}");
        }
    }

    /// <summary>Foreground fallback on launch and every resume: OS delivery of background work is never guaranteed.</summary>
    public async Task ReconcileAsync()
    {
        try
        {
            if (BsyncBackgroundSyncRuntime.Current is { } runtime)
                Log($"foreground reconcile: {(await runtime.ReconcileAsync(TimeSpan.FromSeconds(25), CancellationToken.None).ConfigureAwait(false) ? "complete" : "work remains")}");
        }
        catch (Exception error)
        {
            Log($"foreground reconcile failed: {error.GetType().Name}: {error.Message}");
        }
    }

    /// <summary>
    /// Deletes this device's data of <paramref name="account"/>: fences background runs first (also across a crash), cancels
    /// the OS work, waits for a run in progress, deletes the replica, then forgets the account. Unsynced writes are lost.
    /// </summary>
    public async Task DeleteAccountAsync(BsyncSession<Note> session, string account, CancellationToken cancellationToken = default)
    {
        var scope = Scope(account);
        await using var catalog = await CatalogAsync(cancellationToken).ConfigureAwait(false);
        if (await catalog.ReadAsync(Deleting(scope), cancellationToken).ConfigureAwait(false) is null
            && !await catalog.TryWriteAsync(Write(Deleting(scope), null, "1"), cancellationToken: cancellationToken).ConfigureAwait(false))
            throw new IOException("The account's deletion changed meanwhile; retry.");
        if (_cancel is not null) await _cancel(scope, cancellationToken).ConfigureAwait(false);
        // A run in progress (OS work or a foreground reconciliation) holds the lock shared until its budget ends; the fence
        // keeps new runs out meanwhile.
        IAsyncDisposable? exclusive = null;
        for (var attempt = 0; (exclusive = await Locks.TryAcquireAsync(scope, exclusive: true, cancellationToken).ConfigureAwait(false)) is null; attempt++)
        {
            if (attempt == 120) throw new BsyncAccountResourcesInUseException();
            await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken).ConfigureAwait(false);
        }

        await using (exclusive)
        {
            await session.DeleteReplicaAsync(account, cancellationToken).ConfigureAwait(false);
        }

        foreach (var key in new[] { Registered(scope), Deleting(scope) })
        {
            if (await catalog.ReadAsync(key, cancellationToken).ConfigureAwait(false) is { } record)
                await catalog.TryWriteAsync(Write(key, record.Revision, null), cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        Log("account deleted: OS work canceled, replica deleted");
        // The UI may already have reopened the account (a new, empty replica): register that one again.
        if (session.Account == account) await RegisterAsync(account, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<string>> PendingAccountsAsync(CancellationToken cancellationToken)
    {
        await using var catalog = await CatalogAsync(cancellationToken).ConfigureAwait(false);
        var accounts = await catalog.ReadPageAsync("registered/", null, 101, cancellationToken).ConfigureAwait(false);
        if (accounts.Count > 100) throw new InvalidDataException("The sample supports at most 100 accounts.");
        return accounts.Select(r => r.Key["registered/".Length..]).ToArray();
    }

    private async Task<IBsyncBackgroundAccountScope?> OpenAsync(string storageKey, CancellationToken cancellationToken)
    {
        Log($"opening account {storageKey[..8]} for a background run");
        var catalog = await CatalogAsync(cancellationToken).ConfigureAwait(false);
        IAsyncDisposable? access = null;
        BsyncSession<Note>? session = null;
        try
        {
            // Only an account the foreground registered, never arbitrary callback data; a deleting account stays closed.
            if (await catalog.ReadAsync("registered/" + storageKey, cancellationToken).ConfigureAwait(false) is not { Payload: var account }
                || Scope(account) is not { } scope || scope.StorageKey != storageKey
                || await catalog.ReadAsync(Deleting(scope), cancellationToken).ConfigureAwait(false) is not null
                || (access = await Locks.TryAcquireAsync(scope, exclusive: false, cancellationToken).ConfigureAwait(false)) is null)
            {
                Log("account unavailable (not registered, being deleted or in use): deferred");
                await catalog.DisposeAsync().ConfigureAwait(false);
                return null;
            }

            var dispatcher = new BsyncBackgroundWorkDispatcher(catalog);
            session = new BsyncSession<Note>(sessionOptions() with { StartReplication = false, Logger = logging?.CreateLogger("Bsync.SyncSession") });
            var engine = await session.GetEngineAsync(account, cancellationToken).ConfigureAwait(false);
            // Writes committed before a crash, with no request yet, are found here (relaunch, resume, any OS run).
            if (await engine.CountDirtyAsync(cancellationToken).ConfigureAwait(false) > 0
                && (await dispatcher.GetAsync(scope, cancellationToken).ConfigureAwait(false))?.Pending != true)
                await dispatcher.RequestAsync(new(scope, 0, new(RequiresNetwork: true)), new ForegroundOnly(), cancellationToken).ConfigureAwait(false);
            return new AccountScope(scope, account, dispatcher, session, catalog, access);
        }
        catch
        {
            if (session is not null) await session.DisposeAsync().ConfigureAwait(false);
            await catalog.DisposeAsync().ConfigureAwait(false);
            if (access is not null) await access.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    internal static void Log(string message)
    {
#if ANDROID
        Android.Util.Log.Info("BsyncNotes", message);
#else
        System.Diagnostics.Debug.WriteLine("BsyncNotes: " + message);
#endif
    }

    private sealed class AccountScope(BsyncAccountScope scope, string account, BsyncBackgroundWorkDispatcher dispatcher, BsyncSession<Note> session,
        BsyncSqliteOrchestrationStore catalog, IAsyncDisposable access) : IBsyncBackgroundAccountScope
    {
        public BsyncAccountScope Account => scope;
        public BsyncBackgroundWorkDispatcher Dispatcher => dispatcher;

        public async Task<BsyncBackgroundWorkOutcome> ExecuteAsync(CancellationToken cancellationToken)
        {
            Log($"background run started (last outcome {(await dispatcher.GetAsync(scope, cancellationToken).ConfigureAwait(false))?.LastOutcome})");
            try
            {
                // The session was opened without network work (only the pending check ran); a run starts it here.
                await session.SetReplicationEnabledAsync(true, cancellationToken).ConfigureAwait(false);
                // The dispatcher's token ends the run at the OS budget; the budget here only bounds a single call.
                var result = await MauiSync.RunInBackgroundAsync(session, account, TimeSpan.FromMinutes(10), cancellationToken).ConfigureAwait(false);
                Log($"background run: pushed {result.Pushed}, pulled {result.Pulled}, remaining work {result.HasRemainingWork}");
                return result.HasRemainingWork ? BsyncBackgroundWorkOutcome.RemainingWork : BsyncBackgroundWorkOutcome.Completed;
            }
            catch (OperationCanceledException)
            {
                Log("background run stopped: its budget ran out or the OS stopped it; the request stays pending");
                throw;
            }
            catch (Exception error)
            {
                Log($"background run failed: {error.GetType().Name}: {error.Message}");
                throw;
            }
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                await session.DisposeAsync().ConfigureAwait(false);
                await catalog.DisposeAsync().ConfigureAwait(false);
            }
            finally
            {
                await access.DisposeAsync().ConfigureAwait(false);
                Log("background run closed");
            }
        }
    }

    // Windows has no OS scheduler here: the request stays pending for the next foreground reconciliation.
    private sealed class ForegroundOnly : IBsyncBackgroundWorkScheduler
    {
        public BsyncBackgroundCapabilities Capabilities { get; } = new(false, false, false);

        public Task<BsyncBackgroundWorkOutcome> ScheduleAsync(BsyncBackgroundWorkRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(BsyncBackgroundWorkOutcome.Unsupported);
    }
}
