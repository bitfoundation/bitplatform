
namespace Bit.Bsync;

/// <summary>The local commit receipt returned by <see cref="BsyncEngine{TDocument}.WriteAsync(TDocument, CancellationToken)"/> and <see cref="BsyncEngine{TDocument}.DeleteAsync"/>.</summary>
/// <remarks>
/// A receipt means the write is committed to the local store (with the durability of that store) and
/// queued for upload. It says nothing about server acceptance.
/// </remarks>
/// <param name="Id">The document id.</param>
/// <param name="LocalRevision">The local revision created by the write.</param>
/// <param name="UpdatedAt">The origin timestamp stamped on the stored document.</param>
public readonly record struct BsyncLocalWriteReceipt(string Id, long LocalRevision, BsyncHlcTimestamp UpdatedAt);
