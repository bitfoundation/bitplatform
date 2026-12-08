using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Bit.Bsync;

/// <summary>
/// Opt-in maintenance proposal implemented as a bounded runner. Acquires exclusive physical account ownership, opens
/// fresh resources and persists one checkpoint after each idempotent page. It never preempts a live account user.
/// Catalog and account locks must outlive deletable resources. Callbacks define byte/item units and must obey limits;
/// validation after return detects violations but cannot undo arbitrary host side effects. No network work belongs here.
/// </summary>
public sealed class BsyncAccountMaintenance
{
    private readonly BsyncAccountComposition _accounts;
    private readonly IBsyncOrchestrationStore _catalog;
    private readonly TimeProvider _time;
    private static readonly System.Diagnostics.Metrics.Counter<long> Outcomes = BsyncDiagnostics.Meter.CreateCounter<long>(
        "bsync.maintenance.runs", "{run}", "Maintenance stop reasons; caller cancellation is distinct from budget expiry. No account or plan identifiers.");

    /// <summary>Uses the same account composition and external catalog as lifecycle/deletion coordination.</summary>
    public BsyncAccountMaintenance(BsyncAccountComposition accounts, IBsyncOrchestrationStore catalog, TimeProvider? timeProvider = null)
    { _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts)); _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog)); _time = timeProvider ?? TimeProvider.System; }

    /// <summary>
    /// Runs at most 32 pages with one deadline covering opening, urgent checks, work, checkpoints and joined disposal.
    /// Checks urgent work before each page. Persisted progress is bound to the ordered name/version list; use a new plan
    /// name for an incompatible plan. Dry run reads existing progress but writes neither checkpoints nor data.
    /// Caller cancellation throws; expiry returns BudgetExpired. A page interrupted before checkpointing is replayed.
    /// </summary>
    public async Task<BsyncAccountMaintenanceResult> MaintainAsync(BsyncAccountScope account, string planName, IReadOnlyList<BsyncAccountMaintenanceStep> steps,
        TimeSpan budget, Func<BsyncAccountWorkScope, CancellationToken, Task<bool>> hasUrgentWork,
        int maximumItems = 128, long maximumBytes = 8388608, bool dryRun = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account); ArgumentNullException.ThrowIfNull(steps); ArgumentNullException.ThrowIfNull(hasUrgentWork);
        ValidateName(planName);
        if (steps.Count is < 1 or > 32) throw new ArgumentOutOfRangeException(nameof(steps));
        var plan = steps.ToArray(); var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var step in plan)
        {
            ArgumentNullException.ThrowIfNull(step); ValidateName(step.Name); ValidateName(step.Version); ArgumentNullException.ThrowIfNull(step.ExecuteAsync);
            if (!names.Add(step.Name)) throw new ArgumentException("Duplicate maintenance step.", nameof(steps));
        }
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumItems, 1); ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumItems, 10000);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumBytes, 1);
        var signature = Hash(string.Join('\n', plan.Select(s => s.Name + ":" + s.Version)));
        var key = "maintenance/v1/" + account.StorageKey + "/" + Hash(planName);
        using var deadline = new BsyncCooperativeDeadline(budget, _time, cancellationToken, "account_maintenance");
        var items = 0; long bytes = 0; var pages = 0;
        BsyncAccountMaintenanceResult Result(BsyncMaintenanceOutcome outcome) => new(outcome, items, bytes, pages);
        async Task<BsyncAccountMaintenanceResult> Run()
        {
            BsyncAccountWorkScope scope;
            try { scope = await _accounts.OpenMaintenanceAsync(account, deadline.Token).ConfigureAwait(false); }
            catch (BsyncAccountResourcesInUseException) { return Result(BsyncMaintenanceOutcome.Busy); }
            await using (scope.ConfigureAwait(false))
            {
                var record = await _catalog.ReadAsync(key, deadline.Token).ConfigureAwait(false);
                var state = record is null ? new BsyncMaintenanceCheckpoint(1, signature, 0, null)
                    : JsonSerializer.Deserialize(record.Payload, BsyncMaintenanceJson.Default.BsyncMaintenanceCheckpoint) ?? throw new InvalidDataException("Missing maintenance checkpoint.");
                if (state.Version != 1 || state.Signature != signature || state.Step < 0 || state.Step >= plan.Length || state.Continuation?.Length > 4096)
                    throw new InvalidDataException("Incompatible maintenance checkpoint; use a new plan identity.");
                while (pages < 32 && items < maximumItems && bytes < maximumBytes)
                {
                    scope.RequireMaintenance(); _ = deadline.Remaining;
                    var urgent = await hasUrgentWork(scope, deadline.Token).ConfigureAwait(false);
                    scope.RequireMaintenance();
                    if (urgent) { _ = deadline.Remaining; return Result(BsyncMaintenanceOutcome.UrgentWork); }
                    _ = deadline.Remaining;
                    var page = await plan[state.Step].ExecuteAsync(scope, new(state.Continuation, maximumItems - items, maximumBytes - bytes, dryRun), deadline.Token).ConfigureAwait(false);
                    scope.RequireMaintenance();
                    _ = deadline.Remaining;
                    if (page is null || page.Items < 0 || page.Items > maximumItems - items || page.Bytes < 0 || page.Bytes > maximumBytes - bytes || page.Continuation?.Length > 4096)
                        throw new InvalidDataException("Maintenance callback exceeded its declared bounds.");
                    if (!page.RequiresLargerBudget && page.Items == 0 && page.Continuation is not null && page.Continuation == state.Continuation)
                        throw new InvalidDataException("Maintenance callback did not advance.");
                    items += page.Items; bytes += page.Bytes; pages++;
                    var complete = !page.RequiresLargerBudget && page.Continuation is null;
                    var cycleComplete = complete && state.Step == plan.Length - 1;
                    state = state with { Step = complete ? (cycleComplete ? 0 : state.Step + 1) : state.Step, Continuation = page.Continuation };
                    if (!dryRun)
                    {
                        var payload = JsonSerializer.Serialize(state, BsyncMaintenanceJson.Default.BsyncMaintenanceCheckpoint);
                        if (!await _catalog.TryWriteAsync([new(key, record?.Revision, payload)], cancellationToken: deadline.Token).ConfigureAwait(false))
                            throw new IOException("Maintenance checkpoint changed outside account ownership.");
                        record = await _catalog.ReadAsync(key, deadline.Token).ConfigureAwait(false) ?? throw new IOException("Maintenance checkpoint disappeared.");
                    }
                    if (page.RequiresLargerBudget) return Result(BsyncMaintenanceOutcome.RequiresLargerBudget);
                    if (cycleComplete) return Result(BsyncMaintenanceOutcome.Completed);
                }
                return Result(BsyncMaintenanceOutcome.RemainingWork);
            }
        }
        try
        {
            var result = await Run().ConfigureAwait(false);
            _ = deadline.Remaining;
            Outcomes.Add(1, new KeyValuePair<string, object?>("bsync.outcome", result.Outcome.ToString()));
            return result;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && deadline.Token.IsCancellationRequested)
        { Outcomes.Add(1, new KeyValuePair<string, object?>("bsync.outcome", "BudgetExpired")); return Result(BsyncMaintenanceOutcome.BudgetExpired); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        { Outcomes.Add(1, new KeyValuePair<string, object?>("bsync.outcome", "Canceled")); throw; }
        catch { Outcomes.Add(1, new KeyValuePair<string, object?>("bsync.outcome", "Failed")); throw; }
    }

    private static void ValidateName(string name) { BsyncOrchestrationValidation.Key(name); if (name.Length > 128) throw new ArgumentException("Maintenance identities are bounded to 128 characters.", nameof(name)); }
    private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
