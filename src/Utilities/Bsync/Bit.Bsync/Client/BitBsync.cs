using Microsoft.Extensions.DependencyInjection;

namespace Bit.Bsync;

/// <summary>The one-call client registration (D2).</summary>
public static partial class BitBsync
{
    /// <summary>
    /// Registers the client's synchronized collections: <c>services.AddBitBsyncServices(b =&gt; b.UseHttp(url).UseIndexedDb().AddCollection&lt;Note&gt;("notes", json))</c>.
    /// Inject <see cref="IBsyncCollection{TDocument}"/> to read and write, and <see cref="BsyncSession{TDocument}"/> for status.
    /// </summary>
    public static IServiceCollection AddBitBsyncServices(this IServiceCollection services, Action<BsyncClientBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new BsyncClientBuilder(services);
        configure(builder);
        builder.Complete();
        return services;
    }
}
