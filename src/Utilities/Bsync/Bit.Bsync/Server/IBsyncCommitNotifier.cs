
namespace Bit.Bsync;

/// <summary>
/// An authority that announces commits, so connected hosts can refresh promptly. Subscribers must treat
/// announcements as hints and still reconcile from durable state (I13).
/// </summary>
public interface IBsyncCommitNotifier
{
    /// <summary>Raised after changes commit. Handlers run synchronously on the committing thread and must be quick.</summary>
    event Action<BsyncAuthorityCommit>? Committed;

    /// <summary>
    /// The principal key a caller's hint stream listens for (P3): with read membership, a commit whose
    /// <see cref="BsyncAuthorityCommit.Principals"/> does not include it does not wake the stream. <see langword="null"/>
    /// (the default) wakes the caller on every commit of its scope.
    /// </summary>
    string? HintPrincipal(BsyncCallContext caller) => null;
}
