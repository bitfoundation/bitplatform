namespace Bit.Bsync;

/// <summary>Optional protocol features a server advertises in <see cref="BsyncPullResult{TDocument}.Features"/>.</summary>
public static class BsyncFeatures
{
    /// <summary>The server applies dependency groups atomically (protocol §4.1).</summary>
    public const string Groups = "groups";

    /// <summary>The pull response carries the server's <see cref="BsyncLimits"/>; replicas clamp their batch sizes to them.</summary>
    public const string Limits = "limits";

    /// <summary>
    /// The pull response carries the server's time (<see cref="BsyncPullResult{TDocument}.ServerTime"/>); replicas correct their
    /// clock with it so the server does not reject their writes as too far in the future.
    /// </summary>
    public const string ServerTime = "server-time";

    /// <summary>
    /// Documents that leave the caller's view are listed in <see cref="BsyncPullResult{TDocument}.Removals"/> instead of forcing a
    /// <c>scope-changed</c> reset (ADR-015). A replica asks for it in <see cref="BsyncPullRequest.Features"/>, and in
    /// <see cref="BsyncPushRequest{TDocument}.Features"/> to have a write that removes its own access accepted without a document (A4).
    /// </summary>
    public const string Removals = "removals";

    /// <summary>
    /// The server offers one hint stream for several collections (<c>GET {prefix}/hints?collections=a,b</c>, task C3); a
    /// coordinator opens it instead of one stream per collection.
    /// </summary>
    public const string HintsMultiplex = "hints-multiplex";

    /// <summary>
    /// The server offers <c>POST {prefix}/pull</c> for the collections of one group: pages of several collections in one
    /// request (task C3; protocol §8.5).
    /// </summary>
    public const string PullBatch = "pull-batch";

    /// <summary>
    /// The server offers <c>POST {prefix}/push</c> for the collections of one group: the pushes of several collections in
    /// one request (task C3; protocol §8.5). Each collection's operations are decided as by its own endpoint; there is no
    /// atomicity across collections.
    /// </summary>
    public const string PushBatch = "push-batch";

    /// <summary>
    /// The server offers <c>POST {prefix}/stream</c> for the collections of one group (task C2, protocol §8.6): one
    /// Server-Sent Events connection that carries pull pages, not only hints, from checkpoints the client names, and
    /// continues from each page's checkpoint after every commit in the caller's scope.
    /// </summary>
    public const string PullStream = "pull-stream";

    /// <summary>
    /// The collection replicates by server-defined sync rules (C1): a replica pulls per subscription
    /// (<see cref="BsyncPullRequest.Subscription"/>), a pull without one returns nothing, and leaving a subscription evicts what
    /// only it held (<see cref="BsyncPullRequest.Leaving"/>).
    /// </summary>
    public const string Rules = "rules";

    /// <summary>
    /// The hint streams of a collection with sync rules (<see cref="Rules"/>) listen for the subscriptions the request
    /// names (protocol §8): <c>?subscriptions=[...]</c> on <c>GET .../hints</c>, <c>?subscriptions={"collection": [...]}</c> on
    /// the multiplexed <c>GET {prefix}/hints</c>, and each pull request's <c>subscription</c> and <c>also</c> on
    /// <c>POST {prefix}/stream</c>. The server resolves them as a pull does and ignores those the caller may not hold, so a
    /// commit wakes the stream only when it touched one of them. A stream that names none wakes on every commit of the scope.
    /// </summary>
    public const string HintSubscriptions = "hint-subscriptions";

    /// <summary>
    /// The pull response carries the server's retention horizon (<see cref="BsyncPullResult{TDocument}.RetentionHorizon"/>):
    /// replicas drop their own clean tombstones at or below it, which the server has already forgotten (task D4).
    /// </summary>
    public const string Retention = "retention";
}
