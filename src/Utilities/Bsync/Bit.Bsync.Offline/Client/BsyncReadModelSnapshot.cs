using System.Text.Json;

namespace Bit.Bsync;

/// <summary>An immutable generation reader. Retained generations remain readable until coordinated account deletion.</summary>
public sealed class BsyncReadModelSnapshot : IAsyncDisposable
{
    private readonly IBsyncOrchestrationStore _store;
    private readonly string _prefix;
    private IAsyncDisposable? _access;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _disposed;
    internal BsyncReadModelSnapshot(IBsyncOrchestrationStore store, string prefix, BsyncReadModelGeneration generation, IAsyncDisposable? access = null)
    { _store = store; _prefix = prefix; Generation = generation; _access = access; }

    /// <summary>The schema and source boundary actually represented by these rows.</summary>
    public BsyncReadModelGeneration Generation { get; }

    /// <summary>Reads at most 1000 rows in opaque key order; continuation must originate from this generation.</summary>
    public async Task<BsyncReadModelPage> ReadPageAsync(int limit, string? continuation = null, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            BsyncOrchestrationValidation.Page(_prefix, continuation, limit);
            if (continuation is not null && !continuation.StartsWith(_prefix, StringComparison.Ordinal))
                throw new ArgumentException("Continuation belongs to another generation.", nameof(continuation));
            var records = await _store.ReadPageAsync(_prefix, continuation, limit, cancellationToken).ConfigureAwait(false);
            var rows = records.Select(r => JsonSerializer.Deserialize(r.Payload, BsyncReadModelJson.Default.BsyncReadModelRow)
                ?? throw new InvalidDataException("Missing derived row.")).ToArray();
            return new(rows, records.Count == limit ? records[^1].Key : null);
        }
        finally { _gate.Release(); }
    }

    /// <summary>Joins an active page read before releasing generation ownership. Idempotent.</summary>
    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed) return;
            if (_access is { } access) await access.DisposeAsync().ConfigureAwait(false);
            _access = null; _disposed = true;
        }
        finally { _gate.Release(); }
    }
}
