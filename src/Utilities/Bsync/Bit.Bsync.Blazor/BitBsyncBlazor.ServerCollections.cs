using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bit.Bsync;

/// <summary>
/// The server-connected registration recipe (docs/architecture.md#adr-007-hosting-profiles-application-api-and-lifecycle). Register exactly one
/// <see cref="IBsyncCollection{TDocument}"/> per runtime: in a Blazor Web App the server project registers the
/// server-connected collection and the WebAssembly client project registers the local one
/// (<see cref="BitBsync.AddLocalSyncCollection{TDocument}"/> in <c>Bsync</c>); each
/// runtime has its own container, so Auto render mode gets the right one on each side.
/// </summary>
public static partial class BitBsyncBlazor
{
    /// <summary>
    /// Server-connected profile (Interactive Server, prerendering, static SSR): a scoped collection per circuit
    /// or request that calls <paramref name="authority"/> in-process as the authenticated user.
    /// </summary>
    /// <param name="services">The server's services.</param>
    /// <param name="authority">Resolves the authority (it must also implement <see cref="IBsyncDocumentReader{TDocument}"/>).</param>
    /// <param name="cloner">Deep-clone function for documents.</param>
    /// <param name="resolveScope">
    /// Derives the scope from the authenticated user; return <see langword="null"/> to deny. Default: <c>"default"</c>.
    /// </param>
    public static IServiceCollection AddServerSyncCollection<TDocument>(
        this IServiceCollection services,
        Func<IServiceProvider, IBsyncAuthority<TDocument>> authority,
        Func<TDocument, TDocument> cloner,
        Func<ClaimsPrincipal, string?>? resolveScope = null)
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(authority);
        ArgumentNullException.ThrowIfNull(cloner);
        resolveScope ??= static _ => "default";

        services.TryAddSingleton(_ => new BsyncServerSyncClock());
        services.AddScoped<IBsyncCollection<TDocument>>(sp =>
        {
            var authentication = sp.GetService<AuthenticationStateProvider>();
            return new BsyncServerSyncCollection<TDocument>(
                authority(sp),
                async _ =>
                {
                    var user = authentication is null
                        ? new ClaimsPrincipal(new ClaimsIdentity())
                        : (await authentication.GetAuthenticationStateAsync().ConfigureAwait(false)).User;
                    var scope = resolveScope(user)
                        ?? throw new BsyncTransportException(BsyncErrorCodes.Forbidden, "No scope is available for the current user.", isTransient: false);
                    return new BsyncCallContext(user, scope);
                },
                sp.GetRequiredService<BsyncServerSyncClock>().Clock,
                cloner);
        });
        return services;
    }
}
