using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;
using Bit.Bsync;

/// <summary>Scale: a new replica pulls 100,000 documents of ~1 KiB in bounded pages (ADR-012 scale workload).</summary>
[MemoryDiagnoser]
[SimpleJob(RunStrategy.Monitoring, launchCount: 1, warmupCount: 0, iterationCount: 2)]
public class ScalePull
{
    private BsyncInMemorySyncServer<BenchDocument> _server = null!;
    private string _directory = string.Empty;
    private BsyncEngine<BenchDocument> _engine = null!;

    [Params("memory", "sqlite-full")]
    public string Store { get; set; } = "memory";

    [GlobalSetup]
    public void SetupServer()
    {
        _server = Workload.Server();
        var clock = new BsyncHybridLogicalClock("writer");
        for (var start = 0; start < 100_000; start += 1000)
        {
            var operations = Enumerable.Range(start, 1000).Select(i =>
            {
                var document = Workload.Document(i);
                document.UpdatedAt = clock.Now();
                return new BsyncPushOperation<BenchDocument>(Guid.NewGuid().ToString("N"), document.Id, null, document);
            }).ToList();
            _server.Push(new BsyncPushRequest<BenchDocument>(operations));
        }
    }

    [IterationSetup]
    public void Setup()
    {
        _directory = Workload.TempDirectory();
        var store = Workload.StoreAsync(Store, _directory).GetAwaiter().GetResult();
        _engine = new BsyncEngine<BenchDocument>(store, new BsyncInProcessTransport<BenchDocument>(_server), new BsyncHybridLogicalClock("reader"), Workload.Clone,
            options: new BsyncOptions<BenchDocument> { PullBatchSize = 1000, MaxPullPages = 1000 });
    }

    [IterationCleanup]
    public void Cleanup() => Workload.Delete(_directory);

    [Benchmark]
    public async Task<BsyncResult> PullHundredThousandDocuments()
    {
        var result = await _engine.PullAsync();
        return result.Pulled == 100_000 ? result : throw new InvalidOperationException($"Pulled {result.Pulled}");
    }
}
