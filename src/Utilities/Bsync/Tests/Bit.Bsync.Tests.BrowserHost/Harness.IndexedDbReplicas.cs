using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Bit.Bsync.Tests.BrowserHost;

/// <summary>The IndexedDB storage's replicas per account and collection (<c>UseIndexedDb</c>).</summary>
public static partial class Harness
{
    /// <summary>
    /// <c>DeleteReplicaAsync</c> of one collection removes that collection's replica only: another collection of the same
    /// account keeps its documents, the deleted one comes back empty under a new clock identity, and the account's database
    /// goes once its last collection is deleted (the Playwright test checks that last part).
    /// </summary>
    [JSInvokable(nameof(IndexedDbDeleteReplicaChecks))]
    public static async Task<string> IndexedDbDeleteReplicaChecks(string account)
    {
        try
        {
            var services = new ServiceCollection();
            services.AddSingleton(_js);
            services.AddBitBsyncServices(bsync => bsync
                .UseHttp(_baseAddress)
                .UseIndexedDb(options => options.TabCoordination = false)
                .AddCollection<BsyncConformanceDocument>("notes", BsyncConformanceJsonContext.Default, schemaId: "notes-v1", configure: o => o with { StartReplication = false })
                .AddCollection<MigrationDocument>("ledger", IndexedDbReplicaJson.Default, configure: o => o with { StartReplication = false }));
            await using var provider = services.BuildServiceProvider();
            var notes = provider.GetRequiredService<BsyncSession<BsyncConformanceDocument>>();
            var ledger = provider.GetRequiredService<BsyncSession<MigrationDocument>>();

            var note = await (await notes.GetEngineAsync(account)).WriteAsync(new BsyncConformanceDocument { Id = "n1", Title = "note" });
            var entries = await ledger.GetEngineAsync(account);
            await entries.WriteAsync(new MigrationDocument { Id = "e1", Title = "entry" });

            await notes.DeleteReplicaAsync(account);

            if ((await entries.QueryAsync()).SingleOrDefault()?.Title != "entry") throw new Exception("Deleting the notes replica removed the ledger's documents.");
            var notesAgain = await notes.GetEngineAsync(account);
            if ((await notesAgain.QueryAsync(includeDeleted: true)).Count != 0) throw new Exception("DeleteReplicaAsync left the notes.");
            var renewed = await notesAgain.WriteAsync(new BsyncConformanceDocument { Id = "n2", Title = "again" });
            if (ReplicaNode(renewed.UpdatedAt) == ReplicaNode(note.UpdatedAt)) throw new Exception("A deleted replica came back with its old clock identity.");

            await notes.DeleteReplicaAsync(account);
            await ledger.DeleteReplicaAsync(account);
            return "ok";
        }
        catch (Exception error)
        {
            return Error(error);
        }
    }

    /// <summary>
    /// A store that opened before a collection's replica was deleted (another tab, here another service provider of the
    /// page) cannot write the replica back, and a database that stays only because such a store holds it still gets a new
    /// clock identity.
    /// </summary>
    [JSInvokable(nameof(IndexedDbDeletedReplicaChecks))]
    public static async Task<string> IndexedDbDeletedReplicaChecks(string account)
    {
        try
        {
            await using var tab1 = NotesOnly();
            await using var tab2 = NotesOnly();
            var notes = tab1.GetRequiredService<BsyncSession<BsyncConformanceDocument>>();
            var stale = await tab2.GetRequiredService<BsyncSession<BsyncConformanceDocument>>().GetEngineAsync(account);

            var note = await (await notes.GetEngineAsync(account)).WriteAsync(new BsyncConformanceDocument { Id = "n1", Title = "note" });
            await notes.DeleteReplicaAsync(account); // the database stays, empty: the other store holds it

            try
            {
                await stale.WriteAsync(new BsyncConformanceDocument { Id = "n2", Title = "written back" });
                throw new Exception("A store opened before the replica was deleted wrote it back.");
            }
            catch (BsyncLocalStoreUnavailableException error) when (error.Reason == "closed")
            {
            }

            var again = await notes.GetEngineAsync(account);
            if ((await again.QueryAsync(includeDeleted: true)).Count != 0) throw new Exception("The deleted replica has documents.");
            var renewed = await again.WriteAsync(new BsyncConformanceDocument { Id = "n3", Title = "again" });
            if (ReplicaNode(renewed.UpdatedAt) == ReplicaNode(note.UpdatedAt)) throw new Exception("A deleted replica in a database another store held came back with its old clock identity.");

            await notes.DeleteReplicaAsync(account);
            return "ok";
        }
        catch (Exception error)
        {
            return Error(error);
        }

        static ServiceProvider NotesOnly()
        {
            var services = new ServiceCollection();
            services.AddSingleton(_js);
            services.AddBitBsyncServices(bsync => bsync
                .UseHttp(_baseAddress)
                .UseIndexedDb(options => options.TabCoordination = false)
                .AddCollection<BsyncConformanceDocument>("notes", BsyncConformanceJsonContext.Default, schemaId: "notes-v1", configure: o => o with { StartReplication = false }));
            return services.BuildServiceProvider();
        }
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(MigrationDocument))]
[JsonSerializable(typeof(BsyncPullRequest))]
[JsonSerializable(typeof(BsyncPullResult<MigrationDocument>))]
[JsonSerializable(typeof(BsyncPushRequest<MigrationDocument>))]
[JsonSerializable(typeof(BsyncPushResult<MigrationDocument>))]
internal sealed partial class IndexedDbReplicaJson : JsonSerializerContext;
