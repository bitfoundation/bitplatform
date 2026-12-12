using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;
using Bit.Bsync;

/// <summary>Reconnect: 10,000 queued writes converge in one sync (in-process authority; no network).</summary>
[MemoryDiagnoser]
[SimpleJob(RunStrategy.Monitoring, launchCount: 1, warmupCount: 1, iterationCount: 5)]
public class Reconnect
{
    private string _directory = string.Empty;
    private BsyncEngine<BenchDocument> _engine = null!;

    [Params("memory", "sqlite-full")]
    public string Store { get; set; } = "memory";

    [IterationSetup]
    public void Setup()
    {
        _directory = Workload.TempDirectory();
        var store = Workload.StoreAsync(Store, _directory).GetAwaiter().GetResult();
        Workload.SeedPendingAsync(store, 10_000, "device").GetAwaiter().GetResult();
        _engine = new BsyncEngine<BenchDocument>(store, new BsyncInProcessTransport<BenchDocument>(Workload.Server()), new BsyncHybridLogicalClock("device"), Workload.Clone,
            options: new BsyncOptions<BenchDocument> { PushBatchSize = 500, MaxPushBatches = 100 });
    }

    [IterationCleanup]
    public void Cleanup() => Workload.Delete(_directory);

    [Benchmark]
    public async Task<BsyncResult> SyncTenThousandQueuedWrites()
    {
        var result = await _engine.SyncAsync();
        return result.IsComplete && result.Pushed == 10_000 ? result : throw new InvalidOperationException($"Incomplete: {result}");
    }
}
