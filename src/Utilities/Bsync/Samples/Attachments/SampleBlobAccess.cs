using System.Collections.Concurrent;

namespace Bit.Bsync.Samples.Attachments;

/// <summary>
/// The sample's blob rules, in memory: a scope holds and may read what it uploaded. A real application keeps them in its
/// tables and lets a caller read content that a document it can read references (see the Tasks sample's
/// <c>TasksBlobAccess</c>).
/// </summary>
public sealed class SampleBlobAccess : IBsyncBlobAccess
{
    private readonly ConcurrentDictionary<(string Scope, string Sha256), long> _held = new();

    /// <inheritdoc />
    public Task<bool> HoldsAsync(BsyncCallContext caller, string sha256, CancellationToken cancellationToken = default) =>
        Task.FromResult(_held.ContainsKey((caller.Scope, sha256)));

    /// <inheritdoc />
    public Task RecordAsync(BsyncCallContext caller, string sha256, long size, CancellationToken cancellationToken = default)
    {
        _held[(caller.Scope, sha256)] = size;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<bool> CanReadAsync(BsyncCallContext caller, string sha256, CancellationToken cancellationToken = default) =>
        HoldsAsync(caller, sha256, cancellationToken);
}
