
namespace Bit.Bsync;

/// <summary>
/// Authenticated multipart protocol. Providers bind every operation to authenticated scope and immutable content. A provider
/// throws <see cref="KeyNotFoundException"/> for an operation or session it no longer holds (aborted, or swept after
/// inactivity); the routes answer 410 Gone, and the client drops its resume state and starts a new operation.
/// </summary>
public interface IBsyncMultipartUploadProtocol
{
    /// <summary>Stable authority identity, without credentials or signed query parameters; partitions durable resume state.</summary>
    Uri Endpoint { get; }
    /// <summary>
    /// Initiates/reconciles using a durable client operation id. Repeating it must return the same compatible session.
    /// Null means explicitly unsupported. Returned receipts must be reconciled with the backing service after restart.
    /// </summary>
    Task<BsyncMultipartUploadSession?> StartAsync(string operationId, string sha256, long size, CancellationToken cancellationToken);
    /// <summary>Authorizes only this session's exact part; supports refreshing expired URLs without resetting other parts.</summary>
    Task<BsyncMultipartPartTicket> AuthorizePartAsync(string sessionId, string sha256, int number, CancellationToken cancellationToken);
    /// <summary>Retry-safe completion; returns true only after final length/hash verification and scoped publication.</summary>
    Task<BsyncMultipartUploadSession> CompleteAsync(string sessionId, string sha256, CancellationToken cancellationToken);
    /// <summary>Idempotently aborts a scoped session; late completion must not grant content access.</summary>
    Task AbortAsync(string sessionId, string sha256, CancellationToken cancellationToken);
}
