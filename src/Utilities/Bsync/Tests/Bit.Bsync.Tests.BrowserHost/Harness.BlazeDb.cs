using System.Text.Json;
using Bit.BlazeDb;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Bit.Bsync.Tests.BrowserHost;

/// <summary>Port plan O19: the BlazeDb store in the browser, on one BlazeDb backend at a time (opfs or indexeddb).</summary>
public static partial class Harness
{
    // A replica this tab holds open for the multi-tab checks, until BlazeDbRelease.
    private static ServiceProvider? _blazeDbHolder;

    private static BsyncBlazeDbBackend BlazeDbBackend(string backend) => backend switch
    {
        "opfs" => BsyncBlazeDbBackend.Opfs,
        "indexeddb" => BsyncBlazeDbBackend.IndexedDb,
        _ => throw new ArgumentOutOfRangeException(nameof(backend), backend, "opfs or indexeddb"),
    };

    [System.Runtime.Versioning.SupportedOSPlatform("browser")]
    private static async Task<IBlazeDbStorage> BlazeDbStorageAsync(string backend, string name) => backend switch
    {
        "opfs" => await BlazeDbOpfsStorage.CreateAsync(name),
        "indexeddb" => await BlazeDbIndexedDbStorage.CreateAsync(name),
        _ => throw new ArgumentOutOfRangeException(nameof(backend), backend, "opfs or indexeddb"),
    };

    /// <summary>"unavailable: ..." when the browser cannot write the backend at all (BlazeDb says why), otherwise null.</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("browser")]
    private static async Task<string?> BlazeDbUnavailableAsync(string backend)
    {
        if (backend == "opfs" && !await BlazeDbIndexedDbStorage.IsOpfsAvailableAsync())
        {
            return "unavailable: BlazeDb's IsOpfsAvailableAsync says OPFS cannot be written here.";
        }

        return null;
    }

    /// <summary>
    /// O19: the orchestration store on a BlazeDb database on <paramref name="backend"/>: a fenced write, a page, account
    /// isolation, and the records back after the database is closed and opened again from storage.
    /// </summary>
    [System.Runtime.Versioning.SupportedOSPlatform("browser")]
    [JSInvokable(nameof(BlazeDbOrchestrationChecks))]
    public static async Task<string> BlazeDbOrchestrationChecks(string backend, string name)
    {
        if (await BlazeDbUnavailableAsync(backend) is { } unavailable)
        {
            return unavailable;
        }

        var alice = new BsyncAccountScope("tests", "browser", "alice");
        var bob = new BsyncAccountScope("tests", "browser", "bob");
        var storage = await BlazeDbStorageAsync(backend, name);
        try
        {
            await using (var database = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage }.AddBsyncOrchestrationTables()))
            {
                await using var store = await BsyncBlazeDbOrchestrationStore.OpenAsync(database, alice);
                await using var other = await BsyncBlazeDbOrchestrationStore.OpenAsync(database, bob);
                var lease = await BsyncExecutionLease.TryAcquireAsync(store, "lease", TimeSpan.FromMinutes(1)) ?? throw new Exception("No lease.");
                await using (lease)
                {
                    if (!await store.TryWriteAsync([new("jobs/b", null, "b"), new("jobs/a", null, "a")], lease.Fence)) throw new Exception("The fenced write failed.");
                }

                if (!await other.TryWriteAsync([new("jobs/a", null, "bob")])) throw new Exception("The other account's write failed.");
                var page = await store.ReadPageAsync("jobs/", null, 10);
                if (string.Join(",", page.Select(r => r.Key + "=" + r.Payload)) != "jobs/a=a,jobs/b=b") throw new Exception("Unexpected page: " + string.Join(",", page.Select(r => r.Key)));
            }

            (storage as IDisposable)?.Dispose();
            storage = await BlazeDbStorageAsync(backend, name);
            await using (var reopened = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage }.AddBsyncOrchestrationTables()))
            {
                await using var store = await BsyncBlazeDbOrchestrationStore.OpenAsync(reopened, alice);
                await using var other = await BsyncBlazeDbOrchestrationStore.OpenAsync(reopened, bob);
                if ((await store.ReadAsync("jobs/b"))?.Payload != "b" || (await other.ReadAsync("jobs/a"))?.Payload != "bob") throw new Exception("The records did not survive a reopen.");
                await store.DeleteAllAsync();
                if (await store.ReadAsync("jobs/a") is not null || (await other.ReadAsync("jobs/a"))?.Payload != "bob") throw new Exception("DeleteAllAsync crossed accounts.");
            }

            return "ok";
        }
        finally
        {
            await BlazeDbDatabase.DeleteAsync(storage);
            (storage as IDisposable)?.Dispose();
        }
    }

    /// <summary>The store conformance suite, each case on a database of its own on <paramref name="backend"/>.</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("browser")]
    [JSInvokable(nameof(RunBlazeDbStoreConformance))]
    public static async Task<string> RunBlazeDbStoreConformance(string backend, string databasePrefix, string durability)
    {
        if (await BlazeDbUnavailableAsync(backend) is { } unavailable)
        {
            return unavailable;
        }

        var results = new List<CaseResult>();
        var n = 0;
        foreach (var (conformanceCase, indexes) in BsyncLocalStoreConformance.Cases.Select(c => (c, (IReadOnlyList<BsyncIndex<BsyncConformanceDocument>>)[]))
            .Concat(BsyncLocalStoreIndexConformance.Cases.Select(c => (c, BsyncLocalStoreIndexConformance.Indexes))))
        {
            var storage = await BlazeDbStorageAsync(backend, $"{databasePrefix}-{n++}");
            BlazeDbDatabase? database = null;
            try
            {
                database = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage }.AddBsyncReplicaTables());
                await conformanceCase.RunAsync(async () => await BsyncBlazeDbLocalStore<BsyncConformanceDocument>.OpenAsync(
                    new BsyncBlazeDbLocalStoreOptions { Database = database, Collection = "conformance", Durability = Enum.Parse<BsyncBlazeDbDurability>(durability) },
                    BsyncConformanceJsonContext.Default.BsyncConformanceDocument,
                    indexes));
                results.Add(new CaseResult(conformanceCase.Name, true, null));
            }
            catch (Exception error)
            {
                results.Add(new CaseResult(conformanceCase.Name, false, $"{error.GetType().Name}: {error.Message}"));
            }
            finally
            {
                if (database is not null)
                {
                    await database.DisposeAsync();
                }

                await BlazeDbDatabase.DeleteAsync(storage);
                (storage as IDisposable)?.Dispose();
            }
        }

        return JsonSerializer.Serialize(results, HarnessJson.Default.ListCaseResult);
    }

    /// <summary>
    /// <c>UseBlazeDb</c> on <paramref name="backend"/>: a database per account, replication over HTTP, <c>DeleteReplicaAsync</c>,
    /// a write that survives closing the database, and a second writer in the same tab refused as <c>blocked</c>.
    /// </summary>
    [System.Runtime.Versioning.SupportedOSPlatform("browser")]
    [JSInvokable(nameof(BlazeDbReplicaChecks))]
    public static async Task<string> BlazeDbReplicaChecks(string backend, string name)
    {
        try
        {
            if (await BlazeDbUnavailableAsync(backend) is { } unavailable)
            {
                return unavailable;
            }

            await using var provider = BlazeDbClient(backend);
            var session = provider.GetRequiredService<BsyncSession<BsyncConformanceDocument>>();
            if (session.Host != "browser") throw new Exception($"Host is {session.Host}.");
            var alice = await session.GetEngineAsync($"{name}-alice");
            await alice.WriteAsync(new BsyncConformanceDocument { Id = $"{name}-alice", Title = "alice's" });
            var aliceIdentity = ReplicaNode((await alice.QueryAsync()).Single().UpdatedAt);

            // Replicated over HTTP from the BlazeDb replica, then replication is off again so the checks below see only
            // what is local.
            await session.SetReplicationEnabledAsync(true);
            await session.SyncAsync($"{name}-alice", BsyncGoal.Complete, TimeSpan.FromSeconds(30));
            await session.SetReplicationEnabledAsync(false);
            if ((await alice.GetAsync($"{name}-alice"))?.IsDirty is not false) throw new Exception("Alice's write was not pushed.");

            var bob = await session.GetEngineAsync($"{name}-bob");
            if ((await bob.QueryAsync(includeDeleted: true)).Count != 0) throw new Exception("Bob's replica shows another account's documents.");
            await bob.WriteAsync(new BsyncConformanceDocument { Id = $"{name}-bob", Title = "bob's" });
            if (ReplicaNode((await bob.QueryAsync()).Single().UpdatedAt) == aliceIdentity) throw new Exception("Two accounts share a replica identity.");

            // Bob's database is held by this session: a second writer in the same tab is refused.
            await using (var second = BlazeDbClient(backend, TimeSpan.FromMilliseconds(300)))
            {
                try
                {
                    await second.GetRequiredService<BsyncSession<BsyncConformanceDocument>>().GetEngineAsync($"{name}-bob");
                    throw new Exception("A second writer opened a database the first one holds.");
                }
                catch (BsyncLocalStoreUnavailableException error) when (error.Reason == "blocked")
                {
                }
            }

            await session.DeleteReplicaAsync($"{name}-alice");
            var aliceAgain = await session.GetEngineAsync($"{name}-alice");
            if ((await aliceAgain.QueryAsync(includeDeleted: true)).Count != 0) throw new Exception("DeleteReplicaAsync left alice's documents.");
            var renewed = await aliceAgain.WriteAsync(new BsyncConformanceDocument { Id = $"{name}-alice-2", Title = "again" });
            if (ReplicaNode(renewed.UpdatedAt) == aliceIdentity) throw new Exception("A deleted replica came back with its old identity.");

            // Closing flushes and releases; reopening reads bob's write back from storage.
            await session.StopAsync();
            var bobAgain = await session.GetEngineAsync($"{name}-bob");
            if ((await bobAgain.QueryAsync()).Single().Title != "bob's") throw new Exception("Bob's write did not survive closing the database.");

            await session.DeleteReplicaAsync($"{name}-bob");
            await session.DeleteReplicaAsync($"{name}-alice");
            return "ok";
        }
        catch (Exception error)
        {
            return Error(error);
        }
    }

    /// <summary>Multi-tab: opens <paramref name="account"/>'s replica in this tab, writes <paramref name="title"/> and keeps it open.</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("browser")]
    [JSInvokable(nameof(BlazeDbHold))]
    public static async Task<string> BlazeDbHold(string backend, string account, string title)
    {
        try
        {
            if (await BlazeDbUnavailableAsync(backend) is { } unavailable)
            {
                return unavailable;
            }

            _blazeDbHolder = BlazeDbClient(backend);
            var engine = await _blazeDbHolder.GetRequiredService<BsyncSession<BsyncConformanceDocument>>().GetEngineAsync(account);
            await engine.WriteAsync(new BsyncConformanceDocument { Id = "held", Title = title });
            return "ok";
        }
        catch (Exception error)
        {
            return Error(error);
        }
    }

    /// <summary>Multi-tab: closes the replica <see cref="BlazeDbHold"/> opened, releasing its database.</summary>
    [JSInvokable(nameof(BlazeDbRelease))]
    public static async Task<string> BlazeDbRelease()
    {
        if (_blazeDbHolder is { } holder)
        {
            _blazeDbHolder = null;
            await holder.DisposeAsync();
        }

        return "ok";
    }

    /// <summary>Multi-tab: opens <paramref name="account"/>'s replica and returns the held document's title, or the store's refusal.</summary>
    [JSInvokable(nameof(BlazeDbRead))]
    public static async Task<string> BlazeDbRead(string backend, string account, bool delete)
    {
        try
        {
            await using var provider = BlazeDbClient(backend, TimeSpan.FromSeconds(2));
            var session = provider.GetRequiredService<BsyncSession<BsyncConformanceDocument>>();
            var title = (await (await session.GetEngineAsync(account)).GetAsync("held"))?.Current.Title ?? "missing";
            if (delete)
            {
                await session.DeleteReplicaAsync(account);
            }

            return title;
        }
        catch (Exception error)
        {
            return Error(error);
        }
    }

    // Multi-tab mode: this tab's client and replica of the shared account, until BlazeDbShareClose.
    private static ServiceProvider? _blazeDbShared;
    private static BsyncEngine<BsyncConformanceDocument>? _blazeDbSharedEngine;

    /// <summary>Multi-tab mode: opens <paramref name="account"/>'s replica in this tab, as the writer or as a follower.</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("browser")]
    [JSInvokable(nameof(BlazeDbShareOpen))]
    public static async Task<string> BlazeDbShareOpen(string backend, string account)
    {
        try
        {
            if (await BlazeDbUnavailableAsync(backend) is { } unavailable)
            {
                return unavailable;
            }

            _blazeDbShared = BlazeDbClient(backend, multiTab: true);
            _blazeDbSharedEngine = await _blazeDbShared.GetRequiredService<BsyncSession<BsyncConformanceDocument>>().GetEngineAsync(account);
            return "ok";
        }
        catch (Exception error)
        {
            return Error(error);
        }
    }

    /// <summary>Multi-tab mode: writes a document through this tab's replica (the writer's own, or sent to the writer).</summary>
    [JSInvokable(nameof(BlazeDbShareWrite))]
    public static async Task<string> BlazeDbShareWrite(string id, string title)
    {
        try
        {
            await _blazeDbSharedEngine!.WriteAsync(new BsyncConformanceDocument { Id = id, Title = title });
            return "ok";
        }
        catch (Exception error)
        {
            return Error(error);
        }
    }

    /// <summary>Multi-tab mode: a document's title as this tab reads it, or "missing".</summary>
    [JSInvokable(nameof(BlazeDbShareRead))]
    public static async Task<string> BlazeDbShareRead(string id)
    {
        try
        {
            return (await _blazeDbSharedEngine!.GetAsync(id))?.Current.Title ?? "missing";
        }
        catch (Exception error)
        {
            return Error(error);
        }
    }

    /// <summary>Multi-tab mode: closes this tab's replica.</summary>
    [JSInvokable(nameof(BlazeDbShareClose))]
    public static async Task<string> BlazeDbShareClose()
    {
        _blazeDbSharedEngine = null;
        if (_blazeDbShared is { } shared)
        {
            _blazeDbShared = null;
            await shared.DisposeAsync();
        }

        return "ok";
    }

    private static ServiceProvider BlazeDbClient(string backend, TimeSpan? lockTimeout = null, bool multiTab = false)
    {
        var services = new ServiceCollection();
        services.AddBitBsyncServices(bsync => bsync
            .UseHttp(_baseAddress)
            .UseBlazeDb(options =>
            {
                options.Backend = BlazeDbBackend(backend);
                options.MultiTab = multiTab;
                if (lockTimeout is { } timeout)
                {
                    options.LockTimeout = timeout;
                }
            })
            .AddCollection<BsyncConformanceDocument>("notes", BsyncConformanceJsonContext.Default, schemaId: "notes-v1", configure: o => o with { StartReplication = false }));
        return services.BuildServiceProvider();
    }
}
