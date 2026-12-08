using System.Diagnostics;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;
using BenchmarkDotNet.Running;
using Bit.Bsync;

if (args is ["offline-probe", var report])
{
    await OfflineProbe.RunAsync(report);
    return;
}

if (args is ["peak", var file, var countText])
{
    // Task E1, peak memory: "peak <file> <count>" seeds a SQLite file in this process, then measures a fresh process
    // ("peak-query <file>") that opens it and reads one ordered 50-item page, so seeding does not count.
    var count = int.Parse(countText, System.Globalization.CultureInfo.InvariantCulture);
    var seeded = await BsyncSqliteLocalStore<BenchDocument>.OpenAsync(new BsyncSqliteLocalStoreOptions { DataSource = file }, BenchJson.Default.BenchDocument);
    await Workload.SeedSyncedAsync(seeded, count, "seed");
    Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
    using var child = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, [typeof(Workload).Assembly.Location, "peak-query", file]) { RedirectStandardOutput = true })!;
    Console.WriteLine(await child.StandardOutput.ReadToEndAsync());
    await child.WaitForExitAsync();
    return;
}

if (args is ["peak-query", var path])
{
    var store = await BsyncSqliteLocalStore<BenchDocument>.OpenAsync(new BsyncSqliteLocalStoreOptions { DataSource = path }, BenchJson.Default.BenchDocument);
    var opened = Process.GetCurrentProcess().PeakWorkingSet64;
    var timer = Stopwatch.StartNew();
    var all = await store.QueryAsync();
    var page = new BsyncQuery<BenchDocument> { Order = (a, b) => b.Due.CompareTo(a.Due), Limit = 50 }.Apply(all);
    timer.Stop();
    var after = Process.GetCurrentProcess();
    after.Refresh();
    Console.WriteLine($"documents={all.Count} page={page.Count} elapsedMs={timer.ElapsedMilliseconds} peakWorkingSetAfterOpen={opened / 1048576.0:0.0}MiB peakWorkingSetAfterQuery={after.PeakWorkingSet64 / 1048576.0:0.0}MiB");
    return;
}

if (args is ["throughput", var provider, var connection, ..] && provider is "sqlserver" or "postgres")
{
    await ServerThroughput.RunAsync(
        provider,
        connection,
        args.Length > 3 ? int.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture) : 16,
        args.Length > 4 ? int.Parse(args[4], System.Globalization.CultureInfo.InvariantCulture) : 500);
    return;
}

if (args is ["hints", var streamCount])
{
    await HintStreams.RunAsync(int.Parse(streamCount, System.Globalization.CultureInfo.InvariantCulture));
    return;
}

if (args is ["server-alloc", var serverProvider, var serverConnection] && serverProvider is "sqlserver" or "postgres")
{
    await ServerThroughput.RunAllocationsAsync(serverProvider, serverConnection);
    return;
}

if (args is ["push-alloc", var kind, ..])
{
    await PushAllocations.RunAsync(kind, args.Length > 2 ? int.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture) : 15);
    return;
}

BenchmarkSwitcher.FromAssembly(typeof(Workload).Assembly).Run(args);
