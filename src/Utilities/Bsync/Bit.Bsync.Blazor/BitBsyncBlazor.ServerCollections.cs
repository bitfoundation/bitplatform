using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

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
    /// or request that calls <paramref name="authority"/> in-process as the authenticated user. Fails closed like the
    /// HTTP routes (A1): every read and write of an anonymous user throws a <see cref="BsyncTransportException"/> with
    /// <see cref="BsyncErrorCodes.Unauthorized"/> unless <paramref name="allowAnonymous"/>.
    /// </summary>
    /// <param name="services">The server's services.</param>
    /// <param name="authority">Resolves the authority (it must also implement <see cref="IBsyncDocumentReader{TDocument}"/>).</param>
    /// <param name="cloner">Deep-clone function for documents.</param>
    /// <param name="resolveScope">
    /// Derives the scope (for example a tenant id) from the authenticated user; return <see langword="null"/> to deny with
    /// <see cref="BsyncErrorCodes.Forbidden"/>. Required: there is no default scope. Use <see cref="SharedScope"/> only when
    /// every user may read and write the same data; the first collection created then logs a warning.
    /// </param>
    /// <param name="allowAnonymous">
    /// Whether users without an authenticated identity reach <paramref name="resolveScope"/> (as without an
    /// <see cref="AuthenticationStateProvider"/>). Default <see langword="false"/>. Set it only for public data, demos and tests.
    /// </param>
    public static IServiceCollection AddServerSyncCollection<TDocument>(
        this IServiceCollection services,
        Func<IServiceProvider, IBsyncAuthority<TDocument>> authority,
        Func<TDocument, TDocument> cloner,
        Func<ClaimsPrincipal, string?> resolveScope,
        bool allowAnonymous = false)
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(authority);
        ArgumentNullException.ThrowIfNull(cloner);
        ArgumentNullException.ThrowIfNull(resolveScope);
        var shared = (resolveScope.Target as SharedScopeResolver)?.Scope;
        var warned = 0;

        services.TryAddSingleton(_ => new BsyncServerSyncClock());
        services.AddScoped<IBsyncCollection<TDocument>>(sp =>
        {
            if (shared is not null && Interlocked.Exchange(ref warned, 1) == 0 && sp.GetService<ILoggerFactory>() is { } loggers)
            {
                // Once per registration, as MapBitBsync warns once per mapped route.
                BsyncBlazorLog.SharedScope(loggers.CreateLogger<BsyncServerSyncCollection<TDocument>>(), typeof(TDocument).Name, shared, allowAnonymous);
            }

            var authentication = sp.GetService<AuthenticationStateProvider>();
            return new BsyncServerSyncCollection<TDocument>(
                authority(sp),
                async _ =>
                {
                    var user = authentication is null
                        ? new ClaimsPrincipal(new ClaimsIdentity())
                        : (await authentication.GetAuthenticationStateAsync().ConfigureAwait(false)).User;
                    if (!allowAnonymous && user.Identity?.IsAuthenticated != true)
                    {
                        throw new BsyncTransportException(BsyncErrorCodes.Unauthorized, "The current user is not signed in; pass allowAnonymous: true to AddServerSyncCollection for public data.", isTransient: false);
                    }

                    var scope = resolveScope(user)
                        ?? throw new BsyncTransportException(BsyncErrorCodes.Forbidden, "No scope is available for the current user.", isTransient: false);
                    return new BsyncCallContext(user, scope);
                },
                sp.GetRequiredService<BsyncServerSyncClock>().Clock,
                cloner);
        });
        return services;
    }

    /// <summary>
    /// A resolver for <see cref="AddServerSyncCollection{TDocument}"/> that puts every user in <paramref name="scope"/>, so
    /// all users share one data set (the server-connected twin of <c>BsyncEndpointOptions.SharedScope</c>). The first
    /// collection created with it logs a warning; prefer a resolver that reads a tenant or user claim.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="scope"/> is not a valid identifier.</exception>
    public static Func<ClaimsPrincipal, string?> SharedScope(string scope = "default")
    {
        if (!BsyncIds.IsValid(scope))
        {
            throw new ArgumentException("The scope must be a valid identifier.", nameof(scope));
        }

        return new SharedScopeResolver(scope).Resolve;
    }

    private sealed class SharedScopeResolver(string scope)
    {
        public string Scope { get; } = scope;

        public string? Resolve(ClaimsPrincipal user) => Scope;
    }
}
