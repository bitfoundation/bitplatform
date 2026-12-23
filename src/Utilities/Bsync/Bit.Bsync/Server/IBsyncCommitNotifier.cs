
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

    /// <summary>
    /// The principal keys a hint stream listens for when its request names the sync-rule subscriptions its replica holds
    /// (C1, feature <see cref="BsyncFeatures.HintSubscriptions"/>): the bucket of each subscription
    /// <paramref name="caller"/> may hold, resolved as a pull resolves them; subscriptions the caller may not hold are
    /// ignored, so an empty set wakes the stream only on commits that name no principals. A commit whose
    /// <see cref="BsyncAuthorityCommit.Principals"/> includes none of them does not wake the stream. <see langword="null"/>
    /// (the default, and the answer of an authority without sync rules) lets <see cref="HintPrincipal"/> decide.
    /// </summary>
    IReadOnlyCollection<string>? HintPrincipals(BsyncCallContext caller, IReadOnlyCollection<BsyncSubscription> subscriptions) => null;

    /// <summary>
    /// Whether the authority filters what each caller reads with a per-document <c>CanRead</c> predicate without read
    /// membership (<c>Readers</c> and <c>PrincipalKey</c>), so <see cref="HintPrincipal"/> is <see langword="null"/> for
    /// every hint stream: each stream of a scope wakes on every commit and its caller learns when anyone in the scope
    /// wrote, though never what. It is false with sync rules, with or without <c>CanRead</c>: their hint streams listen
    /// for the buckets of the subscriptions they name (<see cref="HintPrincipals"/>), and the endpoints' option
    /// <c>RequireHintSubscriptions</c> decides what a stream that names none hears. The endpoints log a warning when they
    /// map hints for such an authority, or open its first hint stream. Default <see langword="false"/>.
    /// </summary>
    bool HintsBypassReadFilter => false;
}
