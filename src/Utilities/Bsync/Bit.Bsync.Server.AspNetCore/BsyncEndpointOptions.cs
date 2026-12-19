using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Bit.Bsync;

/// <summary>Options for one mapped collection.</summary>
public sealed class BsyncEndpointOptions
{
    /// <summary>
    /// Application schema identifiers this server accepts in the <c>Bsync-Schema</c> header. Other
    /// values are refused with <c>upgrade-required</c> before anything is read or written.
    /// </summary>
    public required IReadOnlySet<string> SupportedSchemas { get; init; }

    /// <summary>
    /// Schema histories of the collections (C5). A client that sends an older schema id of a history is served through
    /// it: its pushed documents are brought up to the current shape (keeping the stored members it does not know, I17)
    /// and the documents it receives are brought down to its shape. Schema ids of a history are accepted as if they were
    /// in <see cref="SupportedSchemas"/>. Batches (<c>{prefix}/pull</c>, <c>{prefix}/push</c>) are not offered to such
    /// clients, which then send per collection.
    /// </summary>
    public IReadOnlyList<BsyncSchemaMigrations> Migrations { get; init; } = [];

    /// <summary>The history that serves <paramref name="schema"/> through a projection, if any.</summary>
    internal BsyncSchemaMigrations? ProjectionFor(string schema) =>
        Migrations.FirstOrDefault(m => m.NeedsProjection(schema));

    internal bool Accepts(string schema) => SupportedSchemas.Contains(schema) || Migrations.Any(m => m.Schemas.Contains(schema));

    /// <summary>
    /// Derives the caller's scope (for example a tenant id) from the authenticated request. Return
    /// <see langword="null"/> to refuse the request with <c>forbidden</c>. Never read the scope from the
    /// request body or an unauthenticated header. Required: there is no default scope (plan item A1). Use
    /// <see cref="SharedScope"/> only when every caller may read and write the same data; mapping then logs a warning.
    /// </summary>
    public required Func<HttpContext, string?> ResolveScope { get; init; }

    /// <summary>
    /// Whether callers without an authenticated identity reach the scope resolver. Default <see langword="false"/>:
    /// every Bsync route (pull, push, hints, pull batch, blobs) answers <c>401 unauthorized</c> to an anonymous caller,
    /// whether or not an authorization policy is put on the route group. Set it only for public data, demos and tests.
    /// </summary>
    public bool AllowAnonymous { get; init; }

    /// <summary>
    /// A resolver that puts every caller in <paramref name="scope"/>, so all callers share one data set. Mapping a
    /// route with it logs a warning; prefer a resolver that reads a tenant or user claim.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="scope"/> is not a valid identifier.</exception>
    public static Func<HttpContext, string?> SharedScope(string scope = "default")
    {
        if (!BsyncIds.IsValid(scope))
        {
            throw new ArgumentException("The scope must be a valid identifier.", nameof(scope));
        }

        return new SharedScopeResolver(scope).Resolve;
    }

    /// <summary>The single scope of a <see cref="SharedScope"/> resolver, or null for any other resolver.</summary>
    internal string? SharedScopeName => (ResolveScope.Target as SharedScopeResolver)?.Scope;

    /// <summary>Whether the request may reach the scope resolver (A1).</summary>
    internal bool Admits(HttpContext http) => AllowAnonymous || http.User.Identity?.IsAuthenticated == true;

    /// <summary>Logs once per mapping when the resolver shares one scope between every caller (A1).</summary>
    internal void WarnIfShared(ILogger logger, string route)
    {
        if (SharedScopeName is { } shared)
        {
            BsyncServerLog.SharedScope(logger, route, shared, AllowAnonymous);
        }
    }

    private sealed class SharedScopeResolver(string scope)
    {
        public string Scope { get; } = scope;

        public string? Resolve(HttpContext http) => Scope;
    }

    /// <summary>Maximum request body size in bytes. Larger bodies get <c>payload-too-large</c>. Default 4 MiB.</summary>
    public long MaxRequestBodyBytes { get; init; } = 4 * 1024 * 1024;

    /// <summary>
    /// How long one hint stream stays open (P3). The server then ends it, and the client's reconnect passes
    /// authentication and scope resolution again, so a revoked caller stops receiving hints within this time. Default
    /// one hour; <see cref="Timeout.InfiniteTimeSpan"/> keeps streams open until the client leaves.
    /// </summary>
    public TimeSpan MaxHintStreamLifetime
    {
        get;
        init => field = value > TimeSpan.Zero || value == Timeout.InfiniteTimeSpan
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), "The lifetime must be positive or infinite.");
    } = TimeSpan.FromHours(1);

    /// <summary>
    /// How many collections of one pull batch (<c>POST {prefix}/pull</c>) are pulled from their authorities at the same
    /// time. Default 4. A batch never has more parts than the group maps collections.
    /// </summary>
    public int MaxConcurrentBatchPulls
    {
        get;
        init => field = value >= 1 ? value : throw new ArgumentOutOfRangeException(nameof(value), "At least one pull must run at a time.");
    } = 4;

    /// <summary>
    /// Records which content each replica reached (task H, optional): after a pull that leaves nothing more to fetch,
    /// from a replica that sends its id, an acknowledgement goes to this store. A failure to record is logged and does
    /// not fail the pull.
    /// </summary>
    public IBsyncReplicaAudit? ReplicaAudit { get; init; }

    /// <summary>The clock of <see cref="ReplicaAudit"/> timestamps (tests).</summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    /// <summary>
    /// Maps the hint streams (<c>GET …/hints</c>, per collection and multiplexed for a group), which tell connected clients
    /// about commits at once. Turn them off where long-lived requests are unwelcome (some proxies, serverless hosts):
    /// clients then sync on their interval (I13). The page stream carries hints too, so it is off with them. Default
    /// <see langword="true"/>.
    /// </summary>
    public bool Hints { get; init; } = true;

    /// <summary>
    /// Maps a group's batched pull (<c>POST {prefix}/pull</c>), one request for several collections; clients fall back to a
    /// pull per collection. Default <see langword="true"/>.
    /// </summary>
    public bool PullBatches { get; init; } = true;

    /// <summary>
    /// Maps a group's batched push (<c>POST {prefix}/push</c>); clients fall back to a push per collection. Default
    /// <see langword="true"/>.
    /// </summary>
    public bool PushBatches { get; init; } = true;

    /// <summary>
    /// Maps a group's page stream (<c>POST {prefix}/stream</c>), which sends pages and hints of several collections on one
    /// response; clients fall back to batched or single pulls. Mapped only with <see cref="Hints"/>. Default
    /// <see langword="true"/>.
    /// </summary>
    public bool PullStream { get; init; } = true;
}
