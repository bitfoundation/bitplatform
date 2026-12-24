
namespace Bit.Bsync;

/// <summary>A point-in-time copy of an <see cref="BsyncInMemorySyncServer{TDocument}"/>'s state.</summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncInMemorySyncServerBackup<TDocument>
    where TDocument : class, IBsyncEntity
{
    internal BsyncInMemorySyncServerBackup(
        IReadOnlyDictionary<string, (TDocument Document, long Version)> documents,
        IReadOnlyDictionary<string, (string Fingerprint, BsyncPushOutcome<TDocument> Outcome)> receipts,
        long sequence,
        long purgedThrough)
    {
        Documents = documents;
        Receipts = receipts;
        Sequence = sequence;
        PurgedThrough = purgedThrough;
    }

    internal long PurgedThrough { get; }

    internal IReadOnlyDictionary<string, (TDocument Document, long Version)> Documents { get; }

    internal IReadOnlyDictionary<string, (string Fingerprint, BsyncPushOutcome<TDocument> Outcome)> Receipts { get; }

    /// <summary>The highest version issued when the backup was taken.</summary>
    public long Sequence { get; }
}
