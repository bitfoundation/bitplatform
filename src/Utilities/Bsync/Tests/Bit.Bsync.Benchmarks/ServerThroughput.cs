using System.Diagnostics;
using System.Security.Claims;
using Bit.Bsync;
using Microsoft.Data.SqlClient;
using Npgsql;

/// <summary>
/// Task H: authority throughput with concurrent sessions. Not a BenchmarkDotNet benchmark (each run needs a fresh
/// database): <c>throughput sqlserver|postgres "connection string" [sessions] [documents per session]</c>.
/// Every session is an engine on an in-memory store calling the authority in-process (no HTTP), so the numbers are the
/// authority's and the database's.
/// </summary>
public static class ServerThroughput
{
    public static async Task RunAsync(string provider, string connectionString, int sessions, int documents)
    {
        Console.WriteLine($"provider={provider} sessions={sessions} documents/session={documents} document~1KiB pushBatch=100 pullBatch=500");
        foreach (var sharedFeed in new[] { true, false })
        {
            await using var database = await TemporaryDatabase.CreateAsync(provider, connectionString);
            await using var authority = await database.AuthorityAsync();
            var contexts = Enumerable.Range(0, sessions)
                .Select(i => sharedFeed ? BsyncCallContext.Anonymous : new BsyncCallContext(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, $"u{i}")], "bench")), $"tenant-{i}"))
                .ToList();

            // Push: every session writes its documents locally, then uploads them concurrently with the others.
            var writers = new List<BsyncEngine<BenchDocument>>();
            for (var s = 0; s < sessions; s++)
            {
                var engine = Engine(authority, contexts[s], $"w{s}");
                for (var d = 0; d < documents; d++)
                {
                    var document = Workload.Document((s * documents) + d);
                    await engine.WriteAsync(document);
                }

                writers.Add(engine);
            }

            var push = Stopwatch.StartNew();
            var pushed = (await Task.WhenAll(writers.Select(w => Task.Run(() => w.PushAsync())))).Sum(r => r.Pushed);
            push.Stop();

            // Pull: as many new replicas pull everything they can see, concurrently.
            var readers = contexts.Select((c, i) => Engine(authority, c, $"r{i}")).ToList();
            var pull = Stopwatch.StartNew();
            var pulled = (await Task.WhenAll(readers.Select(r => Task.Run(() => r.PullAsync())))).Sum(r => r.Pulled);
            pull.Stop();

            Console.WriteLine(
                $"{(sharedFeed ? "one shared feed" : "one feed per session")}: pushed {pushed} in {push.Elapsed.TotalSeconds:0.00} s = {pushed / push.Elapsed.TotalSeconds:0} operations/s; " +
                $"pulled {pulled} in {pull.Elapsed.TotalSeconds:0.00} s = {pulled / pull.Elapsed.TotalSeconds:0} changes/s");
        }
    }

    /// <summary>
    /// P6: "server-alloc sqlserver|postgres "connection string"" pushes 10,000 new documents straight to the authority in
    /// requests of 500 (after a warm-up of the same size) and prints the bytes the authority allocated per document.
    /// </summary>
    public static async Task RunAllocationsAsync(string provider, string connectionString)
    {
        await using var database = await TemporaryDatabase.CreateAsync(provider, connectionString);
        await using var authority = await database.AuthorityAsync();
        var clock = new BsyncHybridLogicalClock("bench");

        async Task<int> PushAsync(int offset)
        {
            var pushed = 0;
            for (var batch = 0; batch < 20; batch++)
            {
                var operations = Enumerable.Range(offset + (batch * 500), 500).Select(i =>
                {
                    var document = Workload.Document(i);
                    document.UpdatedAt = clock.Now();
                    return new BsyncPushOperation<BenchDocument>($"op-{i}", document.Id, null, document);
                }).ToList();
                pushed += (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<BenchDocument>(operations))).Outcomes.Count(o => o.Kind == BsyncPushOutcomeKind.Accepted);
            }

            return pushed;
        }

        await PushAsync(0); // warm-up: JIT, pools, plans
        var before = GC.GetTotalAllocatedBytes(precise: true);
        var timer = Stopwatch.StartNew();
        var accepted = await PushAsync(100_000);
        timer.Stop();
        var allocated = GC.GetTotalAllocatedBytes(precise: true) - before;
        Console.WriteLine($"provider={provider} accepted={accepted} allocatedPerDocument={allocated / (double)accepted / 1024:0.0}KB elapsed={timer.Elapsed.TotalSeconds:0.00}s ({accepted / timer.Elapsed.TotalSeconds:0} ops/s, one session)");
    }

    private static BsyncEngine<BenchDocument> Engine(IBsyncAuthority<BenchDocument> authority, BsyncCallContext context, string node) =>
        new(new BsyncInMemoryLocalStore<BenchDocument>(Workload.Clone), new BsyncInProcessTransport<BenchDocument>(authority, context), new BsyncHybridLogicalClock(node), Workload.Clone,
            options: new BsyncOptions<BenchDocument> { PushBatchSize = 100, PullBatchSize = 500, MaxPushBatches = 10_000, MaxPullPages = 10_000 });

    /// <summary>A database created for one run and dropped afterwards.</summary>
    private sealed class TemporaryDatabase : IAsyncDisposable
    {
        private readonly string _provider;
        private readonly string _admin;
        private readonly string _name;
        private NpgsqlDataSource? _source;

        private TemporaryDatabase(string provider, string admin, string name, string connectionString)
        {
            _provider = provider;
            _admin = admin;
            _name = name;
            ConnectionString = connectionString;
        }

        public string ConnectionString { get; }

        public static async Task<TemporaryDatabase> CreateAsync(string provider, string admin)
        {
            var name = $"bsync_bench_{Guid.NewGuid():N}";
            if (provider == "sqlserver")
            {
                await using var connection = new SqlConnection(admin);
                await connection.OpenAsync();
                await new SqlCommand($"CREATE DATABASE [{name}]", connection).ExecuteNonQueryAsync();
                return new TemporaryDatabase(provider, admin, name, new SqlConnectionStringBuilder(admin) { InitialCatalog = name }.ConnectionString);
            }

            await using (var connection = new NpgsqlConnection(admin))
            {
                await connection.OpenAsync();
                await new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection).ExecuteNonQueryAsync();
            }

            return new TemporaryDatabase(provider, admin, name, new NpgsqlConnectionStringBuilder(admin) { Database = name }.ConnectionString);
        }

        public async Task<IAsyncDisposableAuthority> AuthorityAsync()
        {
            if (_provider == "sqlserver")
            {
                return new IAsyncDisposableAuthority(await BsyncSqlServerSyncAuthority<BenchDocument>.CreateAsync(new BsyncSqlServerSyncAuthorityOptions<BenchDocument>
                {
                    ConnectionString = ConnectionString,
                    DocumentType = BenchJson.Default.BenchDocument,
                    Collection = "bench",
                    MaxOperationsPerPush = 1000,
                    MaxPageSize = 1000,
                }));
            }

            _source = NpgsqlDataSource.Create(ConnectionString);
            return new IAsyncDisposableAuthority(await BsyncPostgreSqlSyncAuthority<BenchDocument>.CreateAsync(new BsyncPostgreSqlSyncAuthorityOptions<BenchDocument>
            {
                DataSource = _source,
                DocumentType = BenchJson.Default.BenchDocument,
                Collection = "bench",
                MaxOperationsPerPush = 1000,
                MaxPageSize = 1000,
            }));
        }

        public async ValueTask DisposeAsync()
        {
            if (_source is not null)
            {
                await _source.DisposeAsync();
            }

            if (_provider == "sqlserver")
            {
                SqlConnection.ClearAllPools();
                await using var connection = new SqlConnection(_admin);
                await connection.OpenAsync();
                await new SqlCommand($"ALTER DATABASE [{_name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_name}]", connection).ExecuteNonQueryAsync();
            }
            else
            {
                NpgsqlConnection.ClearAllPools();
                await using var connection = new NpgsqlConnection(_admin);
                await connection.OpenAsync();
                await new NpgsqlCommand($"DROP DATABASE \"{_name}\" WITH (FORCE)", connection).ExecuteNonQueryAsync();
            }
        }
    }

    /// <summary>An authority that is disposed with the run.</summary>
    private sealed class IAsyncDisposableAuthority(IBsyncAuthority<BenchDocument> inner) : IBsyncAuthority<BenchDocument>, IAsyncDisposable
    {
        public BsyncAuthorityLimits Limits => inner.Limits;

        public Task<BsyncPullResult<BenchDocument>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default) =>
            inner.PullAsync(context, request, cancellationToken);

        public Task<BsyncPushResult<BenchDocument>> PushAsync(BsyncCallContext context, BsyncPushRequest<BenchDocument> request, CancellationToken cancellationToken = default) =>
            inner.PushAsync(context, request, cancellationToken);

        public ValueTask DisposeAsync() => inner is IAsyncDisposable disposable ? disposable.DisposeAsync() : ValueTask.CompletedTask;
    }
}
