using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Bit.Bsync;

/// <summary>
/// The operator API (O2): <c>GET {prefix}/collections</c> (feed heads, retention horizons, kept receipts per scope),
/// <c>POST {prefix}/epoch</c> (start a new epoch after a restore), <c>GET {prefix}/replicas/{replica}</c> (a replica's
/// acknowledgements) and <c>GET {prefix}/replicas?quietSince=…</c> (replicas that stopped syncing). It serves the
/// collections of <c>AddBitBsyncServerServices</c>. Every route requires an authenticated caller and refuses to serve
/// (403) until the returned group carries an operator policy (<c>.RequireAuthorization("operators")</c>, or roles), because
/// the API reaches every tenant: being signed in is not enough. The policies the group names are combined as ASP.NET Core
/// combines them, and they must require more than an authenticated user (a role, a claim, a custom requirement): a policy
/// with nothing but <c>RequireAuthenticatedUser()</c>, such as a "signed-in" policy or the default one, does not count.
/// Nor does any policy on an endpoint that also allows anonymous callers (<c>AllowAnonymous</c> on the group or on a group
/// it is mapped in), because the authorization middleware then evaluates none.
/// </summary>
internal static class BsyncAdminEndpoints
{
    /// <summary>Maps the operator API under <paramref name="prefix"/>. <paramref name="audit"/> is the replica audit, if any.</summary>
    internal static RouteGroupBuilder MapBitBsyncAdmin(IEndpointRouteBuilder endpoints, IBsyncReplicaAudit? audit = null, string prefix = "sync/admin")
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        var collections = endpoints.ServiceProvider.GetService<BsyncServerCollections>()
            ?? throw new InvalidOperationException("Register the collections with services.AddBitBsyncServerServices(…) before calling MapBitBsyncAdmin.");
        var group = endpoints.MapGroup(prefix.Trim('/'));

        // RequestDelegate handlers (trim and AOT safe), each refusing anonymous callers and unguarded mappings itself.
        group.MapGet("collections", (RequestDelegate)(async http =>
        {
            if (!await AuthorizedAsync(http))
            {
                return;
            }

            var visitor = new StateVisitor();
            collections.Visit(http.RequestServices, visitor);
            var states = new List<BsyncAdminCollection>();
            foreach (var (name, administration) in visitor.Collections)
            {
                states.Add(administration is null
                    ? new BsyncAdminCollection(name, null, [])
                    : new BsyncAdminCollection(name, administration.Epoch, await administration.GetFeedStatesAsync(http.RequestAborted)));
            }

            await http.Response.WriteAsJsonAsync(states, BsyncAdminJson.Default.ListBsyncAdminCollection, contentType: null, http.RequestAborted);
        }));

        group.MapPost("epoch", (RequestDelegate)(async http =>
        {
            if (!await AuthorizedAsync(http))
            {
                return;
            }

            BsyncAdminEpochRequest? request;
            try
            {
                request = await http.Request.ReadFromJsonAsync(BsyncAdminJson.Default.BsyncAdminEpochRequest, http.RequestAborted);
            }
            catch (System.Text.Json.JsonException)
            {
                request = null;
            }

            if (request is null || request.VersionFloor < 0)
            {
                http.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            var visitor = new StateVisitor();
            collections.Visit(http.RequestServices, visitor);
            foreach (var (_, administration) in visitor.Collections)
            {
                if (administration is not null)
                {
                    await administration.BeginNewEpochAsync(request.VersionFloor, http.RequestAborted);
                }
            }

            http.Response.StatusCode = StatusCodes.Status204NoContent;
        }));

        group.MapGet("replicas/{replica}", (RequestDelegate)(async http =>
        {
            if (!await AuthorizedAsync(http))
            {
                return;
            }

            if (audit is null)
            {
                http.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            var replica = (string)http.Request.RouteValues["replica"]!;
            await http.Response.WriteAsJsonAsync(new List<BsyncReplicaAcknowledgement>(await audit.GetAsync(replica, http.RequestAborted)), BsyncAdminJson.Default.ListBsyncReplicaAcknowledgement, contentType: null, http.RequestAborted);
        }));

        group.MapGet("replicas", (RequestDelegate)(async http =>
        {
            if (!await AuthorizedAsync(http))
            {
                return;
            }

            if (audit is null || !DateTimeOffset.TryParse(http.Request.Query["quietSince"], System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var quietSince))
            {
                http.Response.StatusCode = audit is null ? StatusCodes.Status404NotFound : StatusCodes.Status400BadRequest;
                return;
            }

            var limit = int.TryParse(http.Request.Query["limit"], out var parsed) && parsed is > 0 and <= 1000 ? parsed : 100;
            await http.Response.WriteAsJsonAsync(new List<BsyncReplicaAcknowledgement>(await audit.GetQuietAsync(quietSince, limit, http.RequestAborted)), BsyncAdminJson.Default.ListBsyncReplicaAcknowledgement, contentType: null, http.RequestAborted);
        }));
        return group;
    }

    private static async Task<bool> AuthorizedAsync(HttpContext http)
    {
        if (http.User.Identity?.IsAuthenticated != true)
        {
            http.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return false;
        }

        if (!await GuardedAsync(http))
        {
            // Fail closed: a plain .RequireAuthorization(), a policy that only requires sign-in, or none at all would open
            // every tenant's data to any signed-in user.
            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            await http.Response.WriteAsync(
                "The operator API is mapped without an operator policy: add .RequireAuthorization(\"<policy>\") (or roles) to the group MapBitBsyncAdmin returns, with a policy that requires more than a signed-in user (a role or a claim), and no AllowAnonymous on it or on a group it is mapped in.",
                http.RequestAborted);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Whether the policies, roles and requirements the endpoint names, combined as the authorization middleware combines
    /// them, require more than an authenticated user, so ASP.NET Core authorized more than sign-in. A plain
    /// <c>.RequireAuthorization()</c> (the default policy) does not count, whatever the default policy requires. Neither does
    /// any policy when the endpoint also allows anonymous callers (<c>AllowAnonymous</c> on the group or on a group it is
    /// mapped in): the authorization middleware then evaluates no policy at all.
    /// </summary>
    private static async Task<bool> GuardedAsync(HttpContext http)
    {
        if (http.GetEndpoint()?.Metadata is not { } metadata || metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            return false;
        }

        var named = metadata.GetOrderedMetadata<IAuthorizeData>().Where(a => !string.IsNullOrEmpty(a.Policy) || !string.IsNullOrEmpty(a.Roles)).ToList();
        var policies = metadata.GetOrderedMetadata<AuthorizationPolicy>();
        var requirements = metadata.GetOrderedMetadata<IAuthorizationRequirementData>().SelectMany(data => data.GetRequirements()).ToList();
        if (named.Count == 0 && policies.Count == 0 && requirements.Count == 0)
        {
            return false;
        }

        var provider = http.RequestServices.GetService<IAuthorizationPolicyProvider>();
        var combined = provider is null ? null : await AuthorizationPolicy.CombineAsync(provider, named, policies);
        return requirements.Concat(combined?.Requirements ?? []).Any(requirement => requirement is not DenyAnonymousAuthorizationRequirement);
    }

    private sealed class StateVisitor : IBsyncServerCollectionVisitor
    {
        public List<(string Name, IBsyncAdministration? Administration)> Collections { get; } = [];

        public void Visit<TDocument>(BsyncServerCollection<TDocument> collection, IBsyncAuthority<TDocument> authority)
            where TDocument : class, IBsyncEntity =>
            Collections.Add((collection.Name, authority as IBsyncAdministration));
    }
}
