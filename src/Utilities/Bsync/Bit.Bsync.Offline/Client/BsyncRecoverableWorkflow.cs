using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Bit.Bsync;

/// <summary>
/// A persisted, replayable sequence for work spanning collections/blobs. Persist first, then perform one idempotent
/// effect, then record completion with an execution fence. Effects and progress are not atomically committed together.
/// A crash in that gap repeats the effect with the same identity. Use an aggregate document for one atomic editable unit.
/// </summary>
public sealed class BsyncRecoverableWorkflow
{
    private readonly IBsyncOrchestrationStore _store;
    private readonly TimeProvider _time;
    private readonly BsyncAccountScope _account;
    /// <summary>Uses one account's durable orchestration store.</summary>
    public BsyncRecoverableWorkflow(IBsyncOrchestrationStore store, BsyncAccountScope account, TimeProvider? timeProvider = null)
    { _store = store ?? throw new ArgumentNullException(nameof(store)); _account = account ?? throw new ArgumentNullException(nameof(account)); _time = timeProvider ?? TimeProvider.System; }
    private static string Identity(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (id.Length > 256) throw new ArgumentException("Workflow identity exceeds 256 characters.", nameof(id));
        return Convert.ToHexStringLower(SHA256.HashData(new UTF8Encoding(false, true).GetBytes(id)));
    }
    private static string Encode(BsyncWorkflowProgress progress) => JsonSerializer.Serialize(progress, BsyncWorkflowJson.Default.BsyncWorkflowProgress);
    private static BsyncWorkflowProgress Decode(BsyncOrchestrationRecord record)
    {
        var progress = JsonSerializer.Deserialize(record.Payload, BsyncWorkflowJson.Default.BsyncWorkflowProgress)!;
        if (progress.SchemaVersion != 1) throw new BsyncLocalStoreUnavailableException("outdated", "Unsupported workflow schema; progress was retained.");
        if (progress.NextStep < 0 || progress.NextStep > progress.Steps.Length) throw new InvalidDataException("Invalid workflow progress.");
        return progress;
    }
    /// <summary>Reads progress without executing effects.</summary>
    public async Task<BsyncWorkflowProgress?> GetAsync(string workflowId, CancellationToken cancellationToken = default) =>
        await _store.ReadAsync("workflow/" + Identity(workflowId), cancellationToken).ConfigureAwait(false) is { } record ? Decode(record) : null;

    /// <summary>
    /// Creates/resumes one workflow within a cooperative deadline, including lease acquisition. Returns null if another
    /// executor owns it or the budget expires before progress is observed. Expiry/lease loss returns last observed durable
    /// progress without starting a fresh storage read; re-read GetAsync for current state. Exceptions
    /// leave the current step recoverable. A failed step remains failed until RetryFailedAsync. Changing definitions fails.
    /// </summary>
    public async Task<BsyncWorkflowProgress?> RunAsync(string workflowId, string definitionVersion, IReadOnlyList<BsyncWorkflowStep> steps,
        TimeSpan budget, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(definitionVersion);
        ArgumentNullException.ThrowIfNull(steps);
        if (definitionVersion.Length > 128 || steps.Count is < 1 or > 128 || steps.Any(s => s is null || string.IsNullOrWhiteSpace(s.Name) || s.Name.Length > 128 || s.ExecuteAsync is null)
            || steps.Select(s => s.Name).Distinct(StringComparer.Ordinal).Count() != steps.Count) throw new ArgumentException("Invalid workflow definition.", nameof(steps));
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(budget, TimeSpan.Zero);
        var registered = steps.ToArray(); var names = registered.Select(s => s.Name).ToArray(); var id = Identity(workflowId); var key = "workflow/" + id;
        using var deadline = new BsyncCooperativeDeadline(budget, _time, cancellationToken, "workflow");
        BsyncOrchestrationRecord? record = null;
        try
        {
            await using var lease = await BsyncExecutionLease.TryAcquireAsync(_store, "workflow-owner/" + id, TimeSpan.FromSeconds(30), _time, deadline.Token).ConfigureAwait(false);
            if (lease is null) return null;
            using var observation = deadline.ObserveLease(lease.Lost);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, lease.Lost);
            using var cause = deadline.TrackToken(linked.Token, lease.Lost);
            _ = deadline.Remaining;
            record = await _store.ReadAsync(key, linked.Token).ConfigureAwait(false);
            if (record is null)
            {
                var created = new BsyncWorkflowProgress(1, definitionVersion, names, 0, "pending");
                if (!await _store.TryWriteAsync([new(key, null, Encode(created))], lease.Fence, linked.Token).ConfigureAwait(false)) return null;
                record = (await _store.ReadAsync(key, linked.Token).ConfigureAwait(false))!;
            }
            var progress = Decode(record);
            if (progress.DefinitionVersion != definitionVersion || !progress.Steps.SequenceEqual(names))
                throw new InvalidOperationException("Workflow definition changed; retain the registered version until existing work completes.");
            if (progress.State is "complete" or "failed") return progress;
            while (progress.NextStep < registered.Length)
            {
                _ = deadline.Remaining;
                linked.Token.ThrowIfCancellationRequested();
                progress = progress with { State = "running" };
                if (!await _store.TryWriteAsync([new(key, record.Revision, Encode(progress))], lease.Fence, linked.Token).ConfigureAwait(false)) return await GetAsync(workflowId, linked.Token).ConfigureAwait(false);
                record = (await _store.ReadAsync(key, linked.Token).ConfigureAwait(false))!;
                // This identity never changes on retry, lease takeover or process restart.
                var operation = _account.StorageKey + "/" + id + "/" + progress.NextStep.ToString(System.Globalization.CultureInfo.InvariantCulture);
                var outcome = await registered[progress.NextStep].ExecuteAsync(operation, linked.Token).ConfigureAwait(false);
                _ = deadline.Remaining;
                linked.Token.ThrowIfCancellationRequested();
                if (!Enum.IsDefined(outcome)) throw new InvalidOperationException("Unknown workflow step outcome.");
                progress = outcome switch
                {
                    BsyncWorkflowStepOutcome.Complete => progress with { NextStep = progress.NextStep + 1, State = progress.NextStep + 1 == registered.Length ? "complete" : "pending" },
                    BsyncWorkflowStepOutcome.RetryLater => progress with { State = "pending" },
                    _ => progress with { State = "failed" },
                };
                if (!await _store.TryWriteAsync([new(key, record.Revision, Encode(progress))], lease.Fence, linked.Token).ConfigureAwait(false)) return await GetAsync(workflowId, linked.Token).ConfigureAwait(false);
                if (outcome != BsyncWorkflowStepOutcome.Complete) return progress;
                record = (await _store.ReadAsync(key, linked.Token).ConfigureAwait(false))!;
            }
            return progress;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        { return record is null ? null : Decode(record); }
    }
    /// <summary>Re-enables a failed step after explicit host repair/decision. Does not undo completed effects.</summary>
    public async Task<bool> RetryFailedAsync(string workflowId, CancellationToken cancellationToken = default)
    {
        var key = "workflow/" + Identity(workflowId);
        var record = await _store.ReadAsync(key, cancellationToken).ConfigureAwait(false);
        if (record is null) return false;
        var progress = Decode(record);
        return progress.State == "failed" && await _store.TryWriteAsync([new(key, record.Revision, Encode(progress with { State = "pending" }))], cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}
