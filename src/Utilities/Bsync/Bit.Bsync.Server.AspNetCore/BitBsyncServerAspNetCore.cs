using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Bit.Bsync;

/// <summary>Maps the collections of <see cref="BitBsyncServer.AddBitBsyncServerServices"/> (D3).</summary>
public static partial class BitBsyncServerAspNetCore
{
    /// <summary>
    /// Maps every collection registered with <c>AddBitBsyncServerServices</c> under <paramref name="prefix"/> (one group: shared
    /// hints and batched pulls), accepting their schema ids. Fails closed (A1): <paramref name="resolveScope"/> derives
    /// the caller's scope from the authenticated request (return <see langword="null"/> to refuse), and anonymous callers
    /// get <c>401</c> unless <paramref name="allowAnonymous"/>.
    /// </summary>
    /// <returns>The route group, for an authorization policy, CORS or rate limiting.</returns>
    public static RouteGroupBuilder MapBitBsync(
        this IEndpointRouteBuilder endpoints,
        Func<HttpContext, string?> resolveScope,
        bool allowAnonymous = false,
        string prefix = "sync")
    {
        ArgumentNullException.ThrowIfNull(resolveScope);
        return endpoints.MapBitBsync(schemas => new BsyncEndpointOptions { SupportedSchemas = schemas, ResolveScope = resolveScope, AllowAnonymous = allowAnonymous }, prefix);
    }

    /// <summary>
    /// Maps every collection registered with <c>AddBitBsyncServerServices</c> with options built by <paramref name="options"/>,
    /// which receives the schema ids the collections accept (pass them as <see cref="BsyncEndpointOptions.SupportedSchemas"/>,
    /// with older ones you still serve).
    /// </summary>
    public static RouteGroupBuilder MapBitBsync(this IEndpointRouteBuilder endpoints, Func<IReadOnlySet<string>, BsyncEndpointOptions> options, string prefix = "sync")
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(options);
        var collections = endpoints.ServiceProvider.GetService<BsyncServerCollections>()
            ?? throw new InvalidOperationException("Register the collections with services.AddBitBsyncServerServices(…) before calling MapBitBsync.");
        return endpoints.MapBitBsyncCollections(
            options(collections.SchemaIds),
            group => collections.Visit(endpoints.ServiceProvider, new GroupVisitor(group)),
            prefix);
    }

    private sealed class GroupVisitor(BsyncCollectionGroupBuilder group) : IBsyncServerCollectionVisitor
    {
        public void Visit<TDocument>(BsyncServerCollection<TDocument> collection, IBsyncAuthority<TDocument> authority)
            where TDocument : class, IBsyncEntity =>
            group.Add(collection.Name, authority, collection.Json);
    }
}
