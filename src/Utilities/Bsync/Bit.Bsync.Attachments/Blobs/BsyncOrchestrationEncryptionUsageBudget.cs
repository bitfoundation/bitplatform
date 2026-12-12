#pragma warning disable CS0618 // the retired ledger types refer to each other
using System.Security.Cryptography;
using System.Text.Json;

namespace Bit.Bsync;

/// <summary>Fail-closed durable invocation counter over an existing orchestration provider.</summary>
[Obsolete("Retired (B12): the built-in BsyncBlobEncryption implementations seal every envelope context with its own HKDF-derived subkey, so no invocation ledger is needed.")]
public sealed class BsyncOrchestrationEncryptionUsageBudget : IBsyncEncryptionUsageBudget
{
    private readonly IBsyncOrchestrationStore _store;
    private readonly long _limit;

    /// <summary>
    /// Uses a dedicated lifetime-long ledger. Do not delete it on account removal while the key remains usable,
    /// restore an older ledger, or protect it through the same budgeted encryption instance (recursive admission).
    /// The limit is host policy, not a library claim that a particular count is cryptographically safe.
    /// </summary>
    public BsyncOrchestrationEncryptionUsageBudget(IBsyncOrchestrationStore store, long maximumInvocations)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumInvocations, 1);
        _limit = maximumInvocations;
    }

    /// <inheritdoc />
    public async Task ReserveAsync(string keyFingerprint, CancellationToken cancellationToken = default)
    {
        if (keyFingerprint is null || keyFingerprint.Length != 64 || keyFingerprint.Any(c => !char.IsAsciiHexDigit(c) || char.IsUpper(c)))
            throw new ArgumentException("Expected a lowercase SHA-256 key fingerprint.", nameof(keyFingerprint));
        var key = "encryption-usage/v1/" + keyFingerprint;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var record = await _store.ReadAsync(key, cancellationToken).ConfigureAwait(false);
            var state = record is null ? new BsyncEncryptionUsageState(1, 0, _limit)
                : JsonSerializer.Deserialize(record.Payload, BsyncEncryptionUsageJson.Default.BsyncEncryptionUsageState)
                    ?? throw new InvalidDataException("Missing encryption usage state.");
            if (state.Version != 1) throw new BsyncLocalStoreUnavailableException("outdated", "Unsupported encryption usage ledger; key use refused.");
            if (state.Used < 0 || state.Limit < 1 || state.Used > state.Limit)
                throw new InvalidDataException("Invalid encryption usage ledger; key use refused.");
            // A new process cannot raise the persisted ceiling by choosing different configuration.
            var limit = Math.Min(state.Limit, _limit);
            if (state.Used >= limit) throw new CryptographicException("Encryption usage budget exhausted; provision a new key.");
            var next = JsonSerializer.Serialize(new BsyncEncryptionUsageState(1, state.Used + 1, limit), BsyncEncryptionUsageJson.Default.BsyncEncryptionUsageState);
            // Join admitted storage commits. A cancelled caller can lose an invocation but cannot reuse one.
            if (await _store.TryWriteAsync([new(key, record?.Revision, next)], cancellationToken: CancellationToken.None).ConfigureAwait(false)) return;
        }
    }
}
