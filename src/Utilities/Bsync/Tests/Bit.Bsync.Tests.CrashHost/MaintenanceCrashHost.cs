using Bit.Bsync;

internal static class MaintenanceCrashHost
{
    public static async Task RunAsync(string path, string mode)
    {
        var account = new BsyncAccountScope("crash", "test", "account");
        await using var catalog = await BsyncSqliteOrchestrationStore.OpenAsync(path + ".catalog", account);
        var accounts = new BsyncAccountComposition(catalog, new BsyncFileAccountResourceLock(path + ".lifetimes"));
        if (mode == "maintenance-checkpoint")
        {
            await new BsyncAccountMaintenance(accounts, catalog).MaintainAsync(account, "plan", [new("cleanup", "1", async (_, request, ct) =>
            {
                var key = request.Continuation is null ? "effects/one" : "effects/two";
                if (await catalog.ReadAsync(key, ct) is null) await catalog.TryWriteAsync([new(key, null, "done")], cancellationToken: ct);
                if (request.Continuation is null) return new(1, 1, "next");
                Console.WriteLine("maintenance-after-effect");
                await Task.Delay(Timeout.Infinite, ct);
                return new(1, 1, null);
            })], TimeSpan.FromMinutes(5), (_, _) => Task.FromResult(false));
            return;
        }
        await using var scope = await accounts.OpenWorkAsync(account);
        await using var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(path, account);
        await using var lease = await BsyncExecutionLease.TryAcquireAsync(metadata, "network-owner", TimeSpan.FromSeconds(30))
            ?? throw new InvalidOperationException("Network lease unavailable.");
        var local = await BsyncSqliteLocalStore<CrashNote>.OpenAsync(new() { DataSource = path, Collection = "notes" }, CrashJson.Default.CrashNote);
        var engine = new BsyncEngine<CrashNote>(local, new BlockingTransport(), new BsyncHybridLogicalClock("background"), BsyncDocumentCloner.Json(CrashJson.Default.CrashNote));
        await engine.WriteAsync(new() { Id = "seed", Title = "background" });
        await engine.PushAsync(lease.Lost);
    }

    private sealed class BlockingTransport : IBsyncTransport<CrashNote>
    {
        public async Task<BsyncPushResult<CrashNote>> PushAsync(BsyncPushRequest<CrashNote> request, CancellationToken cancellationToken = default)
        {
            Console.WriteLine("network-held");
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("Unreachable.");
        }
        // An empty feed: the engine pulls once before the first push of a replica that never pulled.
        public Task<BsyncPullResult<CrashNote>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default) => Task.FromResult(new BsyncPullResult<CrashNote>([], new BsyncCheckpoint("0"), HasMore: false));
        public IAsyncEnumerable<BsyncStreamEvent<CrashNote>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) => throw new InvalidOperationException();
    }
}
