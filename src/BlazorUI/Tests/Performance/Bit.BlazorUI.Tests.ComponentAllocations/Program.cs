using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Bit.BlazorUI;
using Bit.BlazorUI.Tests.ComponentAllocations;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

// Usage: [--instances N] [--samples N] [--warmups N] [--params] [--json <path>] [component ...]
var instances = 1000;
var withParams = false;
var samples = 15;
var warmups = 5;
string? jsonPath = null;
var filter = new List<string>();

for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--instances": instances = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
        case "--samples": samples = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
        case "--warmups": warmups = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
        case "--json": jsonPath = args[++i]; break;
        case "--params": withParams = true; break;
        default: filter.Add(args[i]); break;
    }
}

if (instances <= 0 || samples <= 0 || warmups < 0)
{
    Console.Error.WriteLine("Usage: Bit.BlazorUI.Tests.ComponentAllocations [--instances N] [--samples N] [--warmups N] [--params] [--json <path>] [component ...]");
    return 1;
}

var scenarios = Scenario.All
    .Where(s => filter.Count == 0 || filter.Any(f => string.Equals(f, s.Name, StringComparison.OrdinalIgnoreCase)))
    .ToList();

if (scenarios.Count == 0)
{
    Console.Error.WriteLine($"No component matches. Known: {string.Join(", ", Scenario.All.Select(s => s.Name))}");
    return 1;
}

Console.WriteLine($"Bit.BlazorUI {typeof(BitButton).Assembly.GetName().Version} from {typeof(BitButton).Assembly.Location}");
Console.WriteLine($".NET {Environment.Version}, {(Debugger.IsAttached ? "debugger attached, " : "")}" +
                  $"{(IsOptimized() ? "optimized" : "NOT optimized - build with -c Release")}, " +
                  $"{instances} instances x {samples} samples ({warmups} warmups), medians per instance");

if (withParams)
{
    Console.WriteLine($"Inside a BitParams holding {ParamsSet.Types.Count} params objects, one of every params type of the core package");
}

Console.WriteLine();

if (withParams)
{
    Console.WriteLine("| Component | Create: allocated | Create: retained | Create: time | Rebuild: allocated | Rebuild: time | Other params: allocated | Other params: time | Own params: allocated | Own params: time |");
    Console.WriteLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
}
else
{
    Console.WriteLine("| Component | Create: allocated | Create: retained | Create: time | Rebuild: allocated | Rebuild: time |");
    Console.WriteLine("|---|---:|---:|---:|---:|---:|");
}

var results = new List<Result>();

foreach (var scenario in scenarios)
{
    var result = await Measure(scenario, instances, samples, warmups, withParams);
    results.Add(result);

    Console.WriteLine($"| {result.Component} | {result.CreateAllocatedBytes:N0} B | {result.CreateRetainedBytes:N0} B | " +
                      $"{result.CreateMicroseconds:N2} us | {result.RebuildAllocatedBytes:N0} B | {result.RebuildMicroseconds:N2} us |" +
                      (withParams ? $" {result.OtherParamsAllocatedBytes:N0} B | {result.OtherParamsMicroseconds:N2} us | {result.OwnParamsAllocatedBytes:N0} B | {result.OwnParamsMicroseconds:N2} us |" : ""));
}

if (jsonPath is not null)
{
    await File.WriteAllTextAsync(jsonPath, JsonSerializer.Serialize(new
    {
        library = typeof(BitButton).Assembly.Location,
        runtime = Environment.Version.ToString(),
        instances,
        samples,
        warmups,
        withParams,
        results,
    }, new JsonSerializerOptions { WriteIndented = true }));
}

return 0;

static async Task<Result> Measure(Scenario scenario, int instances, int samples, int warmups, bool withParams)
{
    var createAllocated = new List<double>();
    var createRetained = new List<double>();
    var createTime = new List<double>();
    var rebuildAllocated = new List<double>();
    var rebuildTime = new List<double>();
    var otherAllocated = new List<double>();
    var otherTime = new List<double>();
    var ownAllocated = new List<double>();
    var ownTime = new List<double>();

    for (var sample = 0; sample < warmups + samples; sample++)
    {
        var measured = sample >= warmups;

        // A renderer of its own for every sample: one that has rendered the instances keeps the buffers it grew for
        // them after they are gone, which would make the next sample's live memory start from all of it.
        var services = new ServiceCollection();
        services.AddBitBlazorUIServices();
        services.AddSingleton<IJSRuntime, NullJsRuntime>();
        services.AddSingleton<NavigationManager, BenchNavigationManager>();
        await using var provider = services.BuildServiceProvider();

        using var renderer = new BenchRenderer(provider);
        var hostId = renderer.Attach(new BenchHost());

        var variant = 0;
        var ownVersion = 0;
        var otherVersion = 0;
        var @params = withParams ? ParamsSet.Build(scenario.ComponentType, ownVersion, otherVersion) : null;
        Task Render(int count) => renderer.RenderAsync(hostId, ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(BenchHost.Count)] = count,
            [nameof(BenchHost.Params)] = @params,
            [nameof(BenchHost.Scenario)] = scenario,
            [nameof(BenchHost.Variant)] = variant,
        }));

        await Render(0);

        // Create: the host goes from none of them to all of them, so every instance is constructed, initialized and
        // rendered once - which is where a component registers what builds its class and style. What is still alive
        // afterwards is what the instances hold for as long as they are on the page.
        var liveBefore = LiveBytes();
        var allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
        var stopwatch = Stopwatch.StartNew();
        await Render(instances);
        stopwatch.Stop();
        var allocated = GC.GetTotalAllocatedBytes(precise: true) - allocatedBefore;
        var retained = LiveBytes() - liveBefore;

        if (measured)
        {
            createAllocated.Add((double)allocated / instances);
            createRetained.Add((double)retained / instances);
            createTime.Add(stopwatch.Elapsed.TotalMicroseconds / instances);
        }

        // Rebuild: a new Class and Style for every instance, which resets both builders, so each one renders again
        // and builds both strings again.
        variant++;
        allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
        stopwatch.Restart();
        await Render(instances);
        stopwatch.Stop();
        allocated = GC.GetTotalAllocatedBytes(precise: true) - allocatedBefore;

        if (measured)
        {
            rebuildAllocated.Add((double)allocated / instances);
            rebuildTime.Add(stopwatch.Elapsed.TotalMicroseconds / instances);
        }

        if (withParams is false) continue;

        // Other params: the params object of a component the page does not render changes, which should reach none of
        // the instances. Own params: the one the instances read changes, which reaches every one of them.
        @params = ParamsSet.Build(scenario.ComponentType, ownVersion, ++otherVersion);
        (allocated, var elapsed) = await Time(() => Render(instances));

        if (measured)
        {
            otherAllocated.Add((double)allocated / instances);
            otherTime.Add(elapsed / instances);
        }

        @params = ParamsSet.Build(scenario.ComponentType, ++ownVersion, otherVersion);
        (allocated, elapsed) = await Time(() => Render(instances));

        if (measured)
        {
            ownAllocated.Add((double)allocated / instances);
            ownTime.Add(elapsed / instances);
        }
    }

    return new Result(scenario.Name,
                      Median(createAllocated), Median(createRetained), Median(createTime),
                      Median(rebuildAllocated), Median(rebuildTime),
                      withParams ? Median(otherAllocated) : 0, withParams ? Median(otherTime) : 0,
                      withParams ? Median(ownAllocated) : 0, withParams ? Median(ownTime) : 0);
}

static async Task<(long Allocated, double Microseconds)> Time(Func<Task> action)
{
    var allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
    var stopwatch = Stopwatch.StartNew();
    await action();
    stopwatch.Stop();

    return (GC.GetTotalAllocatedBytes(precise: true) - allocatedBefore, stopwatch.Elapsed.TotalMicroseconds);
}

// What a full blocking collection finds alive. GC.GetTotalMemory is not exact enough for a difference of a few hundred
// bytes an instance: it reports what the heap has committed to its regions rather than what survived.
static long LiveBytes()
{
    GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
    GC.WaitForPendingFinalizers();
    GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
    return GC.GetGCMemoryInfo(GCKind.FullBlocking).PromotedBytes;
}

static double Median(List<double> values)
{
    values.Sort();
    var middle = values.Count / 2;
    return values.Count % 2 == 1 ? values[middle] : (values[middle - 1] + values[middle]) / 2;
}

static bool IsOptimized()
    => typeof(BitButton).Assembly.GetCustomAttributes(typeof(DebuggableAttribute), false)
           .OfType<DebuggableAttribute>()
           .All(a => a.IsJITOptimizerDisabled is false);

internal sealed record Result(
    string Component,
    double CreateAllocatedBytes,
    double CreateRetainedBytes,
    double CreateMicroseconds,
    double RebuildAllocatedBytes,
    double RebuildMicroseconds,
    double OtherParamsAllocatedBytes,
    double OtherParamsMicroseconds,
    double OwnParamsAllocatedBytes,
    double OwnParamsMicroseconds);
