using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Bit.Bsync;

/// <summary>
/// The operator API (O2): <c>GET {prefix}/collections</c> (feed heads, retention horizons, kept receipts per scope),
/// <c>POST {prefix}/epoch</c> (start a new epoch after a restore), <c>GET {prefix}/replicas/{replica}</c> (a replica's
/// acknowledgements) and <c>GET {prefix}/replicas?quietSince=…</c> (replicas that stopped syncing). It serves the
/// collections of <c>AddBitBsyncServerServices</c>. Every route requires an authenticated caller; put an operator policy on the
/// returned group (<c>.RequireAuthorization("operators")</c>), because the API reaches every tenant.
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

        // RequestDelegate handlers (trim and AOT safe), each refusing anonymous callers itself.
        group.MapGet("collections", (RequestDelegate)(async http =>
        {
            if (!await AuthenticatedAsync(http))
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
            if (!await AuthenticatedAsync(http))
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
            if (!await AuthenticatedAsync(http))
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
            if (!await AuthenticatedAsync(http))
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

    private static Task<bool> AuthenticatedAsync(HttpContext http)
    {
        if (http.User.Identity?.IsAuthenticated == true)
        {
            return Task.FromResult(true);
        }

        http.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.FromResult(false);
    }

    private sealed class StateVisitor : IBsyncServerCollectionVisitor
    {
        public List<(string Name, IBsyncAdministration? Administration)> Collections { get; } = [];

        public void Visit<TDocument>(BsyncServerCollection<TDocument> collection, IBsyncAuthority<TDocument> authority)
            where TDocument : class, IBsyncEntity =>
            Collections.Add((collection.Name, authority as IBsyncAdministration));
    }
}
