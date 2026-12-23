
namespace Bit.Bsync;

/// <summary>
/// Host boundary for existing local keys. Acquisition must not provision, rotate, erase, or fetch a replacement key.
/// Foreground unlock/provisioning is an explicit host operation. The caller disposes each returned access handle.
/// </summary>
public interface IBsyncLocalKeyProvider
{
    /// <summary>Requests the exact account/key/version. Offline opening must not require network renewal.</summary>
    ValueTask<BsyncLocalKeyAccess> AcquireAsync(BsyncLocalKeyReference reference, CancellationToken cancellationToken = default);
}
