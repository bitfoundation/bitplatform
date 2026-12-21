using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Bit.Bsync;

public static partial class BitBsyncServerAspNetCore
{
    /// <summary>Maps pull and push endpoints for <paramref name="collection"/> backed by <paramref name="authority"/>.</summary>
    /// <returns>The route group, for adding authorization, CORS or rate limiting.</returns>
    public static RouteGroupBuilder MapBitBsyncCollection<TDocument>(
        this IEndpointRouteBuilder endpoints,
        string collection,
        IBsyncAuthority<TDocument> authority,
        BsyncJsonTypes<TDocument> json,
        BsyncEndpointOptions options,
        string prefix = "sync")
        where TDocument : class, IBsyncEntity =>
        BsyncEndpoints.MapBitBsyncCollection(endpoints, collection, authority, json, options, prefix);

    /// <summary>
    /// Maps several collections that share <paramref name="options"/> (scope resolver, schemas, limits), for example
    /// <c>app.MapBitBsyncCollections(options, group => group.Add&lt;Order&gt;("orders").Add&lt;Customer&gt;("customers"))</c>.
    /// </summary>
    /// <returns>The route group of all the collections, for one authorization policy, CORS or rate limiting.</returns>
    public static RouteGroupBuilder MapBitBsyncCollections(
        this IEndpointRouteBuilder endpoints,
        BsyncEndpointOptions options,
        Action<BsyncCollectionGroupBuilder> collections,
        string prefix = "sync") =>
        BsyncEndpoints.MapBitBsyncCollections(endpoints, options, collections, prefix);

    /// <summary>
    /// Maps the operator API (O2) under <paramref name="prefix"/>: <c>GET {prefix}/collections</c> (feed heads,
    /// retention horizons, kept receipts per scope), <c>POST {prefix}/epoch</c> (start a new epoch after a restore),
    /// <c>GET {prefix}/replicas/{replica}</c> (a replica's acknowledgements) and <c>GET {prefix}/replicas?quietSince=…</c>
    /// (replicas that stopped syncing), for the collections of <see cref="BitBsyncServer.AddBitBsyncServerServices"/>.
    /// Every route requires an authenticated caller and answers 403 until the returned group carries an operator policy
    /// (<c>.RequireAuthorization("operators")</c>, or roles) that requires more than a signed-in user (a role, a claim, a
    /// custom requirement), because the API reaches every tenant. It answers 403 as well when it is mapped in a group that
    /// allows anonymous callers (<c>AllowAnonymous</c>), which turns every policy off. <paramref name="audit"/> is the
    /// replica audit, if any.
    /// </summary>
    public static RouteGroupBuilder MapBitBsyncAdmin(this IEndpointRouteBuilder endpoints, IBsyncReplicaAudit? audit = null, string prefix = "sync/admin") =>
        BsyncAdminEndpoints.MapBitBsyncAdmin(endpoints, audit, prefix);

    /// <summary>
    /// Maps <c>POST {prefix}/{sha256}/uploads</c>, <c>PUT {prefix}/{sha256}/uploads/{offset}</c>,
    /// <c>POST {prefix}/{sha256}/uploads/finish</c> and <c>GET {prefix}/{sha256}</c>. The caller's scope comes from
    /// <paramref name="options"/> (<see cref="BsyncEndpointOptions.ResolveScope"/>), as for the sync routes.
    /// </summary>
    /// <returns>The route group, for adding authorization.</returns>
    public static RouteGroupBuilder MapBitBsyncBlobs(
        this IEndpointRouteBuilder endpoints,
        IBsyncBlobStore store,
        IBsyncBlobAccess access,
        BsyncEndpointOptions options,
        BsyncBlobEndpointOptions? blobOptions = null,
        string prefix = "sync/blobs") =>
        BsyncBlobEndpoints.MapBitBsyncBlobs(endpoints, store, access, options, blobOptions, prefix);

    /// <summary>
    /// Maps the additive, authenticated schema-1 multipart control routes; existing blob routes are unchanged. Resolves
    /// the provider from the current authenticated context on every request. The provider must bind durable sessions
    /// to that scope/account generation, enforce size limits, reconcile remote receipts, verify final bytes before granting
    /// access, and coordinate revocation with completion. Return null only for explicit unsupported capability (501).
    /// Never resolve a provider from a client-supplied scope or session id. Signed replies are marked no-store.
    /// </summary>
    public static RouteGroupBuilder MapBitBsyncMultipartUploads(this IEndpointRouteBuilder endpoints,
        Func<HttpContext, CancellationToken, Task<IBsyncMultipartUploadProtocol?>> resolveAuthorizedProvider,
        string prefix = "sync/multipart") =>
        BsyncMultipartEndpoints.MapBitBsyncMultipartUploads(endpoints, resolveAuthorizedProvider, prefix);
}
