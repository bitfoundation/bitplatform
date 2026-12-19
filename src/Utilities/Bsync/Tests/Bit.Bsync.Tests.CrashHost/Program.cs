using System.Globalization;
using Bit.Bsync;

// Usage:
//   writes <db> <count>          local writes through BsyncEngine; prints "committed <i> <timestamp>" after each receipt
//   pages  <db> <count> <size>   atomic page commits (records + cursor); prints "committed <i>" after each commit
//   bsqlite-writes, bsqlite-pages   the same on the Bsqlite store (the file-system backend's native transport)
//   blazedb-writes, blazedb-pages   the same on the BlazeDb store (BlazeDb's file backend; <db> is a folder)
// The test process kills this process at an arbitrary point and inspects the database afterwards.

var mode = args[0];
if (mode == "capture-kill")
{
    await CaptureCrashHost.RunAsync(args[1]);
    return;
}
if (mode == "package-set")
{
    await PackageSetCrashHost.RunAsync(args[1], args[2], args[3] == "after");
    return;
}
if (mode is "maintenance-checkpoint" or "network-owner")
{
    await MaintenanceCrashHost.RunAsync(args[1], mode);
    return;
}
if (mode == "read-model-reader")
{
    var account = new BsyncAccountScope("crash", "test", "account");
    await using var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(args[1], account);
    var model = new BsyncLocalReadModel(metadata, "tasks", account, new BsyncFileAccountResourceLock(args[1] + ".lifetimes"));
    static async IAsyncEnumerable<BsyncReadModelRow> Rows(int count)
    {
        for (var i = 0; i < count; i++) yield return new(i.ToString(CultureInfo.InvariantCulture), "payload");
        await Task.CompletedTask;
    }
    await model.RebuildAsync("1", "old", Rows(130), TimeSpan.FromSeconds(10));
    await using var reader = await model.OpenActiveAsync() ?? throw new InvalidOperationException("Missing snapshot.");
    await model.RebuildAsync("1", "new", Rows(1), TimeSpan.FromSeconds(10));
    Console.WriteLine("reader-held");
    await Task.Delay(Timeout.Infinite);
    return;
}
if (mode == "feature-upgrade")
{
    await using var featureStore = await BsyncSqliteOrchestrationStore.OpenAsync(args[1], new BsyncAccountScope("fixtures", "published040", "alice"));
    await featureStore.RequireFeatureVersionAsync(2);
    return;
}
if (mode == "chunked-publication")
{
    await ChunkCrashHost.RunAsync(args[1], args[2] == "after");
    return;
}
if (mode == "chunked-scrub")
{
    await ChunkCrashHost.ScrubAsync(args[1], args[2] == "after");
    return;
}
if (mode == "blob-repair")
{
    await RepairCrashHost.RunAsync(args[1], args[2] == "after");
    return;
}
if (mode == "encrypted-rotation")
{
    await EncryptionCrashHost.RunAsync(args[1], args[2] == "after");
    return;
}
if (mode == "workflow")
{
    var account = new BsyncAccountScope("crash", "test", "account");
    await using var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(args[1], account);
    var stopAfterEffect = int.Parse(args[2], CultureInfo.InvariantCulture);
    var steps = Enumerable.Range(0, 2).Select(index => new BsyncWorkflowStep("step-" + index, async (operation, ct) =>
    {
        // Simulated receiver: effect and its operation identity commit before returning to workflow bookkeeping.
        var key = "effects/" + index;
        if (await metadata.ReadAsync(key, ct) is null && !await metadata.TryWriteAsync([new(key, null, operation)], cancellationToken: ct))
            throw new InvalidOperationException("Concurrent effect write.");
        if (index == stopAfterEffect)
        {
            Console.WriteLine("effect " + index);
            await Task.Delay(Timeout.Infinite, ct);
        }
        return BsyncWorkflowStepOutcome.Complete;
    })).ToArray();
    await new BsyncRecoverableWorkflow(metadata, account).RunAsync("work", "1", steps, TimeSpan.FromMinutes(5));
    return;
}
if (mode == "account-resource")
{
    var locks = new BsyncFileAccountResourceLock(args[1]);
    await using var held = await locks.TryAcquireAsync(new("crash", "test", "account"), exclusive: false)
        ?? throw new InvalidOperationException("Cannot acquire account resources.");
    Console.WriteLine("account-open");
    await Task.Delay(Timeout.Infinite);
    return;
}
if (mode == "managed-reader")
{
    await using var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(args[1], new("crash", "test", "account"));
    var locks = new BsyncFileBlobCacheLock(args[1] + ".locks");
    var cache = new BsyncManagedBlobCache(new BsyncFileBlobCache(args[1] + ".blobs"), metadata, locks, 100, 100);
    var blob = await cache.ImportPinnedAsync(new MemoryStream([1, 2, 3]), "pending/work");
    var transfers = new BsyncBlobTransferManager(metadata, cache, new(new HttpClient { BaseAddress = new Uri("https://unused.invalid/") }));
    var packages = new BsyncOfflinePackageManager(metadata, cache, transfers, locks, (_, _) => Task.FromResult(true));
    await packages.StageAsync(new(1, "manual", "one", null, [new("page", blob.Sha256, blob.Size, true, [])]));
    if (!await packages.TryActivateAsync("manual", "one")) throw new InvalidOperationException("Cannot activate crash-host package.");
    await using var snapshot = await packages.OpenActiveAsync("manual");
    await using var reader = await snapshot.OpenAsync("page");
    Console.WriteLine("reader " + blob.Sha256);
    await Task.Delay(Timeout.Infinite);
    return;
}
if (mode == "orchestration")
{
    var locks = new BsyncFileBlobCacheLock(args[1] + ".locks");
    await using var held = await locks.AcquireAsync("metadata");
    await using var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(args[1], new("crash", "test", "account"));
    for (var i = 0; i < int.Parse(args[2], CultureInfo.InvariantCulture); i++)
    {
        var cursor = await metadata.ReadAsync("cursor");
        if (!await metadata.TryWriteAsync([new($"jobs/{i:D6}", null, "pending"), new("cursor", cursor?.Revision, i.ToString(CultureInfo.InvariantCulture))]))
            throw new InvalidOperationException("Unexpected concurrent crash-host writer.");
        Console.WriteLine($"committed {i}");
    }
    await Task.Delay(Timeout.Infinite);
    return;
}
// bsqlite-writes and bsqlite-pages: the same, on the Bsqlite store over Bsqlite's file-system backend (port plan O8);
// blazedb-writes and blazedb-pages on the BlazeDb store over BlazeDb's file backend, <db> being its folder (O19).
IBsyncLocalStore<CrashNote> store = mode.StartsWith("bsqlite-", StringComparison.Ordinal)
    ? await BsqliteCrashHost.OpenAsync(args[1])
    : mode.StartsWith("blazedb-", StringComparison.Ordinal)
    ? await BlazeDbCrashHost.OpenAsync(args[1])
    : await BsyncSqliteLocalStore<CrashNote>.OpenAsync(
        new BsyncSqliteLocalStoreOptions { DataSource = args[1], Collection = "notes" },
        CrashJson.Default.CrashNote);
mode = mode.StartsWith("bsqlite-", StringComparison.Ordinal) || mode.StartsWith("blazedb-", StringComparison.Ordinal) ? mode[(mode.IndexOf('-') + 1)..] : mode;
var count = int.Parse(args[2], CultureInfo.InvariantCulture);

switch (mode)
{
    case "writes":
        var engine = new BsyncEngine<CrashNote>(store, new NoNetwork(), new BsyncHybridLogicalClock("crash-host"), BsyncDocumentCloner.Json(CrashJson.Default.CrashNote));
        for (var i = 0; i < count; i++)
        {
            var receipt = await engine.WriteAsync(new CrashNote { Id = $"w{i:D6}", Title = new string('x', 200) });
            Console.WriteLine($"committed {i} {receipt.UpdatedAt}");
        }

        break;

    case "pages":
        var size = int.Parse(args[3], CultureInfo.InvariantCulture);
        for (var i = 0; i < count; i++)
        {
            var batch = i;
            var updates = Enumerable.Range(0, size)
                .Select(j => new BsyncRecordUpdate<CrashNote>(
                    $"b{batch:D6}-{j:D3}",
                    _ => new BsyncRecord<CrashNote>(new CrashNote { Id = $"b{batch:D6}-{j:D3}", Title = new string('y', 200) }, null, IsDirty: false) { BaseVersion = batch + 1 }))
                .ToList();
            await store.UpdateAsync(updates, new BsyncReplicaCursor(new BsyncCheckpoint($"cp{batch}"), 0, false));
            Console.WriteLine($"committed {i}");
        }

        break;

    default:
        throw new ArgumentException($"Unknown mode '{mode}'.");
}
