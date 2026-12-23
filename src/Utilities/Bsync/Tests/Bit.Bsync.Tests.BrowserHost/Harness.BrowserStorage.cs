using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Bit.Bsync.Tests.BrowserHost;

public static partial class Harness
{
    /// <summary>
    /// E3: Bit.Bsync.Blazor's storage module in a real engine, and its session feature over a replica it did not open:
    /// the estimate and whether storage is persistent come back without a prompt (<c>ReportOnly</c> never asks).
    /// </summary>
    [JSInvokable(nameof(BrowserStorageCheck))]
    public static async Task<string> BrowserStorageCheck()
    {
        var estimate = await BsyncBrowserStorage.EstimateAsync(_js);
        if (estimate is { } value && (value.Usage < 0 || value.Quota <= 0))
        {
            throw new Exception("Invalid browser storage estimate.");
        }

        var persisted = await BsyncBrowserStorage.IsPersistedAsync(_js);
        await using var services = new ServiceCollection().AddSingleton(_js).BuildServiceProvider();
        var collection = new BsyncCollection<BsyncConformanceDocument>("notes", BsyncConformanceJsonContext.Default.BsyncConformanceDocument, []);
        var options = BsyncBrowserPersistenceFeature.ReportOnly.Configure(services, collection, new BsyncSessionOptions<BsyncConformanceDocument>
        {
            Cloner = BsyncDocumentCloner.Json(BsyncConformanceJsonContext.Default.BsyncConformanceDocument),
            CreateTransport = _ => throw new InvalidOperationException(),
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<BsyncConformanceDocument>(new BsyncInMemoryLocalStore<BsyncConformanceDocument>(BsyncDocumentCloner.Json(BsyncConformanceJsonContext.Default.BsyncConformanceDocument)), "node")),
        });
        var replica = await options.OpenReplica("account", CancellationToken.None);
        if (replica.PersistentStorage != persisted || replica.RequestPersistence is not null || replica.EstimateStorage is null)
        {
            throw new Exception("The persistence feature did not report the browser's storage.");
        }

        var reported = await replica.EstimateStorage(CancellationToken.None);
        return (estimate is null ? "none" : "estimate") + ":" + (reported is null ? "none" : "estimate");
    }
}
