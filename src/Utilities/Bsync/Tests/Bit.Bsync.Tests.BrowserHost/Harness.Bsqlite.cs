using System.Text.Json;
using Bit.Bsqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Bit.Bsync.Tests.BrowserHost;

/// <summary>Port plan O8: the Bsqlite store in the browser, on one Bsqlite backend at a time (opfs or indexeddb).</summary>
public static partial class Harness
{
    /// <summary>Bsqlite registered as an app registers it, preferring <paramref name="backend"/> and nothing else.</summary>
    private static void AddBsqlite(IServiceCollection services, string backend, string? databaseName = null)
    {
        services.AddSingleton(_js);
        services.AddBitBsqliteServices(sqlite =>
        {
            _ = backend switch
            {
                BsqliteOpfsStorageProvider.ProviderName => sqlite.AddStorageProvider<BsqliteOpfsStorageProvider>(),
                BsqliteIndexedDbStorageProvider.ProviderName => sqlite.AddStorageProvider<BsqliteIndexedDbStorageProvider>(),
                _ => throw new ArgumentOutOfRangeException(nameof(backend), backend, "opfs or indexeddb"),
            };
            sqlite.UseStorage(s => s.Prefer(backend));
            if (databaseName is not null)
            {
                sqlite.AddDatabase(databaseName);
            }
        });
    }

    /// <summary>The store conformance suite, each case on a database of its own on <paramref name="backend"/>.</summary>
    [JSInvokable(nameof(RunBsqliteStoreConformance))]
    public static async Task<string> RunBsqliteStoreConformance(string backend, string databasePrefix, string? account)
    {
        var services = new ServiceCollection();
        AddBsqlite(services, backend);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var sessions = scope.ServiceProvider.GetRequiredService<IBsqliteSessionFactory>();
        if (await UnavailableAsync(sessions, $"{databasePrefix}-probe.db") is { } unavailable)
        {
            return unavailable;
        }

        var results = new List<CaseResult>();
        var n = 0;
        foreach (var (conformanceCase, indexes) in BsyncLocalStoreConformance.Cases.Select(c => (c, (IReadOnlyList<BsyncIndex<BsyncConformanceDocument>>)[]))
            .Concat(BsyncLocalStoreIndexConformance.Cases.Select(c => (c, BsyncLocalStoreIndexConformance.Indexes))))
        {
            var database = new BsqliteDatabase(sessions, $"{databasePrefix}-{n++}.db");
            try
            {
                await conformanceCase.RunAsync(async () => await BsyncBsqliteLocalStore<BsyncConformanceDocument>.OpenAsync(
                    new BsyncBsqliteLocalStoreOptions
                    {
                        Connection = async cancellationToken => (await database.OpenAsync(cancellationToken)).Connection,
                        Collection = "conformance",
                        Account = account,
                    },
                    BsyncConformanceJsonContext.Default.BsyncConformanceDocument,
                    indexes));
                results.Add(new CaseResult(conformanceCase.Name, database.Resolution?.Provider.Name == backend, database.Resolution?.Provider.Name == backend ? null : $"ran on {database.Resolution?.Provider.Name}"));
            }
            catch (Exception error)
            {
                results.Add(new CaseResult(conformanceCase.Name, false, $"{error.GetType().Name}: {error.Message}"));
            }
            finally
            {
                await database.DeleteAsync();
                await database.DisposeAsync();
            }
        }

        return JsonSerializer.Serialize(results, HarnessJson.Default.ListCaseResult);
    }

    /// <summary>"unavailable: ..." when the browser cannot run the backend at all (Bsqlite says why), otherwise null.</summary>
    private static async Task<string?> UnavailableAsync(IBsqliteSessionFactory sessions, string databaseName)
    {
        var probe = new BsqliteDatabase(sessions, databaseName);
        try
        {
            await probe.OpenAsync();
            await probe.DeleteAsync();
            return null;
        }
        catch (BsqliteStorageUnavailableException error)
        {
            return $"unavailable: {error.Message}";
        }
        finally
        {
            await probe.DisposeAsync();
        }
    }

    /// <summary>
    /// <c>UseBsqlite</c> in an app that keeps its own table in the same Bsqlite database: a replica per account, replication
    /// over HTTP, <c>DeleteReplicaAsync</c>, and the app's own wipe of the database once Bsync has let go of it.
    /// </summary>
    [JSInvokable(nameof(BsqliteReplicaChecks))]
    public static async Task<string> BsqliteReplicaChecks(string backend, string name)
    {
        try
        {
            var databaseName = $"{name}.db";
            var services = new ServiceCollection();
            AddBsqlite(services, backend, databaseName);
            services.AddBitBsyncServices(bsync => bsync
                .UseHttp(_baseAddress)
                .UseBsqlite()
                .AddCollection<BsyncConformanceDocument>("notes", BsyncConformanceJsonContext.Default, schemaId: "notes-v1", configure: o => o with { StartReplication = false }));
            await using var provider = services.BuildServiceProvider();

            // The app's own data, in the app's scope of the same database.
            await using var app = provider.CreateAsyncScope();
            if (await UnavailableAsync(app.ServiceProvider.GetRequiredService<IBsqliteSessionFactory>(), $"{name}-probe.db") is { } unavailable)
            {
                return unavailable;
            }

            var appDatabase = app.ServiceProvider.GetRequiredService<BsqliteDatabase>();
            var appConnection = (await appDatabase.OpenAsync()).Connection;
            await Execute(appConnection, "CREATE TABLE app_items (id INTEGER PRIMARY KEY, name TEXT NOT NULL); INSERT INTO app_items (name) VALUES ('mine');");

            var session = provider.GetRequiredService<BsyncSession<BsyncConformanceDocument>>();
            var alice = await session.GetEngineAsync("alice");
            await alice.WriteAsync(new BsyncConformanceDocument { Id = $"{name}-alice", Title = "alice's" });
            var aliceIdentity = ReplicaNode((await alice.QueryAsync()).Single().UpdatedAt);

            // Replicated over HTTP from the Bsqlite replica, then replication is off again so the checks below see only
            // what is local.
            await session.SetReplicationEnabledAsync(true);
            await session.SyncAsync("alice", BsyncGoal.Complete, TimeSpan.FromSeconds(30));
            await session.SetReplicationEnabledAsync(false);
            if ((await alice.GetAsync($"{name}-alice"))?.IsDirty is not false) throw new Exception("Alice's write was not pushed.");

            var bob = await session.GetEngineAsync("bob");
            if ((await bob.QueryAsync(includeDeleted: true)).Count != 0) throw new Exception("Bob's replica shows another account's documents.");
            await bob.WriteAsync(new BsyncConformanceDocument { Id = $"{name}-bob", Title = "bob's" });
            if (ReplicaNode((await bob.QueryAsync()).Single().UpdatedAt) == aliceIdentity) throw new Exception("Two accounts share a replica identity.");

            await session.DeleteReplicaAsync("alice");
            var aliceAgain = await session.GetEngineAsync("alice");
            if ((await aliceAgain.QueryAsync(includeDeleted: true)).Count != 0) throw new Exception("DeleteReplicaAsync left alice's documents.");
            var renewed = await aliceAgain.WriteAsync(new BsyncConformanceDocument { Id = $"{name}-alice-2", Title = "again" });
            if (ReplicaNode(renewed.UpdatedAt) == aliceIdentity) throw new Exception("A deleted replica came back with its old identity.");
            var bobAgain = await session.GetEngineAsync("bob");
            if ((await bobAgain.QueryAsync()).Single().Title != "bob's") throw new Exception("Deleting alice's replica touched bob's.");

            // One database: the app sees Bsync's tables next to its own, and Bsync's next to nothing it did not create.
            if (Convert.ToInt64(await Scalar(appConnection, "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('app_items', 'bs_meta', 'bs_records', 'bs_index')")) != 4)
                throw new Exception("Bsync's tables are not in the app's database.");
            if ((string?)await Scalar(appConnection, "SELECT name FROM app_items") != "mine") throw new Exception("The app's table changed.");

            // Sign-out: Bsync closes its replicas and lets go of the database, so the app's one wipe removes everything.
            await session.StopAsync();
            await appDatabase.DeleteAsync();
            var reopened = (await appDatabase.OpenAsync()).Connection;
            if (Convert.ToInt64(await Scalar(reopened, "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table'")) != 0) throw new Exception("The wipe left tables.");
            var after = await session.GetEngineAsync("bob");
            if ((await after.QueryAsync(includeDeleted: true)).Count != 0) throw new Exception("The wipe left bob's replica.");
            await session.StopAsync();
            await appDatabase.DeleteAsync();
            return "ok";
        }
        catch (Exception error)
        {
            return Error(error);
        }

        static async Task Execute(BsqliteConnection connection, string sql)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync();
        }

        static async Task<object?> Scalar(BsqliteConnection connection, string sql)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            return await command.ExecuteScalarAsync();
        }
    }
}
