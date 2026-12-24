
namespace Bit.Bsync;

/// <summary>
/// Validated composition for lifecycle coordination and foreground/headless resource scopes. Catalog and locks must
/// live outside deletable resources. Register every participant; lower-level APIs cannot detect unregistered users.
/// Resource factories must use only the supplied account and must close partially opened resources before throwing.
/// </summary>
public sealed class BsyncAccountComposition
{
    private readonly IBsyncOrchestrationStore _catalog;
    private readonly IBsyncAccountResourceLock _locks;
    private readonly List<Registration> _resources = [];
    private bool _sealed;

    /// <summary>Requires durable deletion state and non-expiring physical lifetime ownership.</summary>
    public BsyncAccountComposition(IBsyncOrchestrationStore catalog, IBsyncAccountResourceLock locks)
    { _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog)); _locks = locks ?? throw new ArgumentNullException(nameof(locks)); }

    /// <summary>
    /// Registers a stable named resource and optional fresh-scope factory. Key resources are deleted after all data
    /// resources. Pending inspection may return unknown, which conservatively blocks default deletion.
    /// Factories are opened in registration order and joined in reverse order. Registration ends on first use.
    /// </summary>
    public BsyncAccountComposition Register(BsyncAccountResource resource, Func<BsyncAccountScope, CancellationToken, Task<IAsyncDisposable>>? openAsync = null, bool keyResource = false)
    {
        if (_sealed) throw new InvalidOperationException("Account composition is already in use.");
        ArgumentNullException.ThrowIfNull(resource);
        BsyncOrchestrationValidation.Key(resource.Name);
        if (resource.Name.Length > 128) throw new ArgumentException("Resource name exceeds 128 characters.", nameof(resource));
        ArgumentNullException.ThrowIfNull(resource.StopAsync); ArgumentNullException.ThrowIfNull(resource.DeleteAsync);
        if (_resources.Any(r => r.Resource.Name == resource.Name)) throw new ArgumentException("Duplicate account resource name.", nameof(resource));
        _resources.Add(new(resource, openAsync, keyResource));
        return this;
    }

    /// <summary>Creates the existing coordinator with mandatory ownership and validated, data-before-key deletion order.</summary>
    public BsyncCoordinator CreateCoordinator(Func<BsyncAccountScope, CancellationToken, Task<bool>>? credentials = null,
        Func<BsyncAccountScope, CancellationToken, Task>? export = null, TimeProvider? timeProvider = null)
    {
        _sealed = true;
        return new(new BsyncCoordinatorOptions
        {
            AccountCatalog = _catalog,
            AccountResourceLock = _locks,
            AccountResources = _resources.OrderBy(r => r.KeyResource).Select(r => r.Resource).ToArray(),
            CheckNetworkCredentialsAsync = credentials,
            ExportAccountWork = export,
            TimeProvider = timeProvider ?? TimeProvider.System,
        });
    }

    /// <summary>
    /// Opens a fresh shared physical lifetime, refuses deletion tombstones, then opens registered factories.
    /// Dispose the scope only after all callers/readers stop; it joins resources before releasing ownership.
    /// It never clears a deletion tombstone or provisions a removed account. Explicit coordinator open handles that policy.
    /// </summary>
    public Task<BsyncAccountWorkScope> OpenWorkAsync(BsyncAccountScope account, CancellationToken cancellationToken = default) => OpenScopeAsync(account, false, cancellationToken);

    /// <summary>
    /// Opens resources under exclusive account ownership for bounded maintenance. Refuses every live work scope,
    /// another maintainer and deletion. All participants must use this composition's physical lock namespace.
    /// </summary>
    public Task<BsyncAccountWorkScope> OpenMaintenanceAsync(BsyncAccountScope account, CancellationToken cancellationToken = default) => OpenScopeAsync(account, true, cancellationToken);

    private async Task<BsyncAccountWorkScope> OpenScopeAsync(BsyncAccountScope account, bool exclusive, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account); _sealed = true;
        var access = await _locks.TryAcquireAsync(account, exclusive, cancellationToken).ConfigureAwait(false) ?? throw new BsyncAccountResourcesInUseException();
        var scope = new BsyncAccountWorkScope(account, access, exclusive);
        try
        {
            if (await _catalog.ReadAsync("deleting/" + account.StorageKey, cancellationToken).ConfigureAwait(false) is not null)
                throw new BsyncLocalStoreUnavailableException("deleting", "Account deletion must be resolved before work can open.");
            foreach (var registration in _resources)
                if (registration.Open is { } open)
                    scope.Add(registration.Resource.Name, await open(account, cancellationToken).ConfigureAwait(false));
            cancellationToken.ThrowIfCancellationRequested();
            return scope;
        }
        catch { await scope.DisposeAsync().ConfigureAwait(false); throw; }
    }

    /// <summary>
    /// Applies one cooperative deadline to opening and work, then joins disposal before returning. Noncooperative
    /// callbacks/disposal may overrun; timeout throws cancellation after joining and never abandons an open resource.
    /// </summary>
    public async Task<T> RunAsync<T>(BsyncAccountScope account, TimeSpan budget, Func<BsyncAccountWorkScope, CancellationToken, Task<T>> work,
        TimeProvider? timeProvider = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        using var deadline = new BsyncCooperativeDeadline(budget, timeProvider ?? TimeProvider.System, cancellationToken, "account_work");
        T result;
        await using (var scope = await OpenWorkAsync(account, deadline.Token).ConfigureAwait(false))
        {
            _ = deadline.Remaining;
            result = await work(scope, deadline.Token).ConfigureAwait(false);
        }
        _ = deadline.Remaining;
        return result;
    }

    private sealed record Registration(BsyncAccountResource Resource, Func<BsyncAccountScope, CancellationToken, Task<IAsyncDisposable>>? Open, bool KeyResource);

    /// <summary>
    /// Closes the downgrade boundary before enabling protected payloads/v2 encryption. Refuses active account users;
    /// the factory opens the exact account's metadata under exclusive ownership. A shared SQLite database's schema
    /// barrier also prevents older binaries opening its other accounts. There is no automatic downgrade to version 1.
    /// </summary>
    public async Task UpgradeFeatureStoreAsync(BsyncAccountScope account,
        Func<BsyncAccountScope, CancellationToken, Task<IBsyncOrchestrationFeatureStore>> openStore, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account); ArgumentNullException.ThrowIfNull(openStore); _sealed = true;
        await using var exclusive = await _locks.TryAcquireAsync(account, true, cancellationToken).ConfigureAwait(false) ?? throw new BsyncAccountResourcesInUseException();
        if (await _catalog.ReadAsync("deleting/" + account.StorageKey, cancellationToken).ConfigureAwait(false) is not null)
            throw new BsyncLocalStoreUnavailableException("deleting", "Complete account deletion before a format upgrade.");
        await using var store = await openStore(account, cancellationToken).ConfigureAwait(false);
        await store.RequireFeatureVersionAsync(2, cancellationToken).ConfigureAwait(false);
    }
}
