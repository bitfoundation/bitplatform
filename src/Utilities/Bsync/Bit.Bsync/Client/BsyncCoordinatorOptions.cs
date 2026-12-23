using Microsoft.Extensions.Logging;

namespace Bit.Bsync;

/// <summary>Options for <see cref="BsyncCoordinator"/>.</summary>
public sealed class BsyncCoordinatorOptions
{
    /// <summary>Durable application-scoped deletion journal, outside the account resources being deleted.</summary>
    public IBsyncOrchestrationStore? AccountCatalog { get; init; }

    /// <summary>
    /// Physical shared access/exclusive deletion lock for all account participants. Configure the same provider namespace
    /// in every coordinator/worker, outside deleted resources. Null retains legacy host-managed lifetime exclusion.
    /// </summary>
    public IBsyncAccountResourceLock? AccountResourceLock { get; init; }

    /// <summary>Additional account resources (blob stores, scheduler jobs, keys). Stable names and idempotent delete callbacks are required.</summary>
    public IReadOnlyList<BsyncAccountResource> AccountResources { get; init; } = [];

    /// <summary>Durably exports pending work before deletion with ExportPending. Called with network work stopped.</summary>
    public Func<BsyncAccountScope, CancellationToken, Task>? ExportAccountWork { get; init; }

    /// <summary>
    /// Optional host check/renewal for the exact account before enabling replication. Runs after prior network work is
    /// joined; false preserves local access and reports credentials required. Offline opening never invokes it.
    /// Bind credentials to account-specific transports; this callback does not authorize a client-selected server scope.
    /// </summary>
    public Func<BsyncAccountScope, CancellationToken, Task<bool>>? CheckNetworkCredentialsAsync { get; init; }
    /// <summary>How many collections may sync at the same time. Default 2.</summary>
    public int MaxConcurrency { get; init; } = 2;

    /// <summary>
    /// Opens one hint stream for an account and the given collections, yielding the name of a collection whenever it
    /// changed (for example <see cref="Bit.Bsync.BsyncHttpSyncHints.Multiplexed(Func{string, HttpClient}, string, string)"/>). Throw <see cref="NotSupportedException"/>
    /// when the server has no such stream: sessions then listen on their own. <see langword="null"/>: no shared stream.
    /// </summary>
    public Func<string, IReadOnlyList<string>, CancellationToken, IAsyncEnumerable<string>>? Hints { get; init; }

    /// <summary>How long other collections wait after one found the server unreachable (unless it said <c>Retry-After</c>). Default 2 seconds.</summary>
    public TimeSpan SharedBackoff { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>Time source (tests).</summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    /// <summary>Receives coordinator diagnostics.</summary>
    public ILogger? Logger { get; init; }
}
