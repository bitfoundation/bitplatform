using Microsoft.Extensions.DependencyInjection;

namespace Bit.Bsync;

/// <summary>The one-call server registration (D3).</summary>
public static partial class BitBsyncServer
{
    /// <summary>
    /// Registers the server's synchronized collections; map their endpoints with <c>app.MapBitBsync(resolveScope)</c>.
    /// Each collection's authority is also registered as <see cref="IBsyncAuthority{TDocument}"/> and as a retention target.
    /// </summary>
    public static IServiceCollection AddBitBsyncServerServices(this IServiceCollection services, Action<BsyncServerBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new BsyncServerBuilder(services);
        configure(builder);
        services.AddSingleton(builder.Complete());
        return services;
    }
}
