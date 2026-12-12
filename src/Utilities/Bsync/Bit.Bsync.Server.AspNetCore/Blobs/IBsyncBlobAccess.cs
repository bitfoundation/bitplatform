
namespace Bit.Bsync;

/// <summary>
/// The application's rules for blobs (task F1): who holds which content, and who may read it. Typically backed by the
/// application's tables, for example "a caller may read a blob that a document it can read references".
/// </summary>
public interface IBsyncBlobAccess
{
    /// <summary>Whether the caller's scope has uploaded (and the server verified) <paramref name="sha256"/>.</summary>
    Task<bool> HoldsAsync(BsyncCallContext caller, string sha256, CancellationToken cancellationToken = default);

    /// <summary>Records that the caller's scope uploaded verified content. Called once per finished upload; may repeat.</summary>
    Task RecordAsync(BsyncCallContext caller, string sha256, long size, CancellationToken cancellationToken = default);

    /// <summary>Whether the caller may read <paramref name="sha256"/>.</summary>
    Task<bool> CanReadAsync(BsyncCallContext caller, string sha256, CancellationToken cancellationToken = default);
}
