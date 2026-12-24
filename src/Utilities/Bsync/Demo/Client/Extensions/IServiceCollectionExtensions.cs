using Bit.Bsync.Demo.Client.Services;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// The services shared by the WebAssembly client and the server host. Both containers have to register the same set:
/// every page is prerendered on the server before it runs in the browser, so anything a page injects must resolve in
/// both. The one service that differs - <c>IBsyncCollection&lt;LiveNote&gt;</c>, an IndexedDB replica in the browser
/// and the authority itself on the server - is registered by each Program.cs.
/// </summary>
public static class IServiceCollectionExtensions
{
    public static IServiceCollection AddDemoServices(this IServiceCollection services)
    {
        // The playground's simulated devices and their in-process "cloud": one workspace for the whole session, so
        // navigating away from the playground and back finds the devices where they were left. It lives in the
        // browser's memory; nothing on the server ever writes to it, because the pages that use it change it only
        // from event handlers, which run once the page is interactive in the browser.
        services.AddSingleton<DemoWorkspace>();

        return services;
    }
}
