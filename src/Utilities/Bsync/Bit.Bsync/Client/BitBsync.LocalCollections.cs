using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Bit.Bsync;

/// <summary>
/// The local-replica registration recipe (docs/architecture.md#adr-007-hosting-profiles-application-api-and-lifecycle). It needs only a service container, so it
/// works in Blazor WebAssembly and Hybrid apps as well as in native UIs without Blazor (MAUI, WPF, WinForms,
/// Avalonia) and in console or service hosts.
/// </summary>
public static partial class BitBsync
{
    /// <summary>
    /// Local-replica profile (Blazor WebAssembly, MAUI/WPF/WinForms/Avalonia, Blazor Hybrid, headless): one session
    /// and collection per app instance. Throws if called in an ASP.NET Core container, where a singleton replica
    /// would be shared by every user.
    /// </summary>
    /// <param name="services">The client's services.</param>
    /// <param name="options">Builds the session options (replica, transport, lease).</param>
    /// <param name="resolveAccount">Returns the signed-in account; default <c>"default"</c>.</param>
    /// <param name="allowInWebHost">
    /// Registers even in an ASP.NET Core container: only for a single-user app that hosts its own UI on a local web server
    /// (see <see cref="BsyncClientBuilder.AllowInWebHost"/>).
    /// </param>
    public static IServiceCollection AddLocalSyncCollection<TDocument>(
        this IServiceCollection services,
        Func<IServiceProvider, BsyncSessionOptions<TDocument>> options,
        Func<IServiceProvider, CancellationToken, Task<string>>? resolveAccount = null,
        bool allowInWebHost = false)
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);
        if (!allowInWebHost && services.Any(d => d.ServiceType.FullName == "Microsoft.AspNetCore.Hosting.IWebHostEnvironment"))
        {
            throw new InvalidOperationException(
                "A local replica is per device. Register AddServerSyncCollection on the server and AddLocalSyncCollection in the WebAssembly or native client, "
                + "or, for a single-user app that hosts its UI on a local web server, call AllowInWebHost.");
        }

        services.AddSingleton(sp =>
        {
            var built = options(sp);
            return new BsyncSession<TDocument>(built.Logger is null && sp.GetService<ILoggerFactory>() is { } logging
                ? built with { Logger = logging.CreateLogger("Bsync.SyncSession") }
                : built);
        });
        services.AddSingleton<IBsyncCollection<TDocument>>(sp => new BsyncLocalSyncCollection<TDocument>(
            sp.GetRequiredService<BsyncSession<TDocument>>(),
            resolveAccount is null ? static _ => Task.FromResult("default") : ct => resolveAccount(sp, ct)));
        return services;
    }
}
