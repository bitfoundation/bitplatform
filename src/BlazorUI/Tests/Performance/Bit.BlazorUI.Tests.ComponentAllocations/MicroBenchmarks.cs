using System.Diagnostics;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Bit.BlazorUI.Tests.ComponentAllocations;

/// <summary>
/// The micro-benchmarks (<c>micro</c>) of what every component pays per item and per render: reading an item's property
/// through <c>ObjectExtensions.GetValueFromProperty</c> against a compiled getter and a direct lambda, and one
/// parameter pass of BitButton through its generated <c>SetParametersAsync</c> against a plain
/// <see cref="ComponentBase"/> with the same parameters.
/// </summary>
/// <remarks>
/// A Stopwatch loop rather than BenchmarkDotNet: BenchmarkDotNet builds and runs a project of its own per benchmark,
/// which would build the library again beside the harness. Each benchmark runs <c>--rounds</c> rounds of
/// <c>--iterations</c> calls (one warm-up round first, not counted) on one thread, and reports the median time and the
/// median bytes allocated per call (<see cref="GC.GetAllocatedBytesForCurrentThread"/>, which is exact). The times are
/// a guide, the allocations are exact.
/// </remarks>
internal static class MicroBenchmarks
{
    private static long _sink;

    public static async Task<int> RunAsync(string[] args)
    {
        var iterations = 1_000_000;
        var rounds = 9;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--iterations": iterations = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
                case "--rounds": rounds = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
                default:
                    Console.Error.WriteLine("Usage: Bit.BlazorUI.Tests.ComponentAllocations micro [--iterations N] [--rounds N]");
                    return 1;
            }
        }

        Console.WriteLine($"Bit.BlazorUI {typeof(BitButton).Assembly.GetName().Version} from {typeof(BitButton).Assembly.Location}");
        Console.WriteLine($".NET {Environment.Version}, {(Debugger.IsAttached ? "debugger attached, " : "")}" +
                          $"micro-benchmarks, {rounds} rounds, medians per call");
        Console.WriteLine();
        Console.WriteLine("| Benchmark | Calls per round | Time per call | Allocated per call |");
        Console.WriteLine("|---|---:|---:|---:|");

        RunGetters(iterations, rounds);
        await RunParameterPassesAsync(Math.Max(1, iterations / 50), rounds);

        return _sink == 42 ? 2 : 0;
    }

    // ------------------------------------------------------------------ F4: reading an item's property by name

    public sealed class BenchItem
    {
        public string? Text { get; set; } = "Bench";

        public bool IsEnabled { get; set; } = true;
    }

    private static void RunGetters(int iterations, int rounds)
    {
        // The library's own helper, internal to Bit.BlazorUI: called through a delegate to it, which costs one indirect
        // call, as the other variants do.
        var extensions = typeof(BitButton).Assembly.GetType("Bit.BlazorUI.ObjectExtensions")
                         ?? throw new InvalidOperationException("Bit.BlazorUI.ObjectExtensions is gone.");
        var method = extensions.GetMethod("GetValueFromProperty", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                     ?? throw new InvalidOperationException("ObjectExtensions.GetValueFromProperty is gone.");
        var byNameString = method.MakeGenericMethod(typeof(string)).CreateDelegate<Func<object?, string, string?, string?>>();
        var byNameBool = method.MakeGenericMethod(typeof(bool)).CreateDelegate<Func<object?, string, bool, bool>>();

        // What a cache of compiled getters would hold: one per (type, property), typed or returning object.
        var compiledString = Compile<string?>(nameof(BenchItem.Text));
        var compiledBool = Compile<bool>(nameof(BenchItem.IsEnabled));
        var compiledObjectString = Compile<object?>(nameof(BenchItem.Text));
        var compiledObjectBool = Compile<object?>(nameof(BenchItem.IsEnabled));

        Func<BenchItem, string?> directString = i => i.Text;
        Func<BenchItem, bool> directBool = i => i.IsEnabled;

        // What the components call since F4: the GetValue of a NameSelectors pair (internal), which reads through a typed
        // getter it makes once for the item's type.
        var pairString = new BitNameSelectorPair<BenchItem, string?>(nameof(BenchItem.Text));
        var pairBool = new BitNameSelectorPair<BenchItem, bool>(nameof(BenchItem.IsEnabled));
        var byPairString = typeof(BitNameSelectorPair<BenchItem, string?>).GetMethod("GetValue", BindingFlags.Instance | BindingFlags.NonPublic)!
                                                                         .CreateDelegate<Func<BenchItem, string?, string?>>(pairString);
        var byPairBool = typeof(BitNameSelectorPair<BenchItem, bool>).GetMethod("GetValue", BindingFlags.Instance | BindingFlags.NonPublic)!
                                                                     .CreateDelegate<Func<BenchItem, bool, bool>>(pairBool);

        object item = new BenchItem();
        var typed = (BenchItem)item;

        Report("GetValueFromProperty<string>(item, \"Text\")", iterations, rounds, n =>
        {
            for (var i = 0; i < n; i++) _sink += byNameString(item, "Text", null)!.Length;
        });
        Report("BitNameSelectorPair<BenchItem, string>.GetValue(item)", iterations, rounds, n =>
        {
            for (var i = 0; i < n; i++) _sink += byPairString(typed, null)!.Length;
        });
        Report("compiled getter Func<object, string> (Expression.Compile)", iterations, rounds, n =>
        {
            for (var i = 0; i < n; i++) _sink += compiledString(item)!.Length;
        });
        Report("compiled getter Func<object, object> + cast", iterations, rounds, n =>
        {
            for (var i = 0; i < n; i++) _sink += ((string)compiledObjectString(item)!).Length;
        });
        Report("direct lambda Func<BenchItem, string>", iterations, rounds, n =>
        {
            for (var i = 0; i < n; i++) _sink += directString(typed)!.Length;
        });

        Report("GetValueFromProperty<bool>(item, \"IsEnabled\", false)", iterations, rounds, n =>
        {
            for (var i = 0; i < n; i++) _sink += byNameBool(item, "IsEnabled", false) ? 1 : 0;
        });
        Report("BitNameSelectorPair<BenchItem, bool>.GetValue(item, false)", iterations, rounds, n =>
        {
            for (var i = 0; i < n; i++) _sink += byPairBool(typed, false) ? 1 : 0;
        });
        Report("compiled getter Func<object, bool> (Expression.Compile)", iterations, rounds, n =>
        {
            for (var i = 0; i < n; i++) _sink += compiledBool(item) ? 1 : 0;
        });
        Report("compiled getter Func<object, object> + unbox (bool)", iterations, rounds, n =>
        {
            for (var i = 0; i < n; i++) _sink += (bool)compiledObjectBool(item)! ? 1 : 0;
        });
        Report("direct lambda Func<BenchItem, bool>", iterations, rounds, n =>
        {
            for (var i = 0; i < n; i++) _sink += directBool(typed) ? 1 : 0;
        });
    }

    private static Func<object, T> Compile<T>(string property)
    {
        var parameter = Expression.Parameter(typeof(object), "item");
        var body = Expression.Convert(Expression.Property(Expression.Convert(parameter, typeof(BenchItem)), property), typeof(T));
        return Expression.Lambda<Func<object, T>>(body, parameter).Compile();
    }

    // ------------------------------------------------------------------ F2: one generated SetParametersAsync pass

    // The five parameters of every pass: Class and Style (which the generated code compares and resets the builders for),
    // ChildContent, Title and IconName. Each call is what a parent's render hands the component - SetParametersAsync on
    // an attached instance - and includes the render of the component it causes (ComponentBase renders after every
    // parameter pass), on a renderer that sends the batches nowhere.
    private static async Task RunParameterPassesAsync(int iterations, int rounds)
    {
        RenderFragment content = b => b.AddContent(0, "Bench");

        ParameterView Parameters(string klass) => ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["Class"] = klass,
            ["Style"] = "--bench:1",
            ["ChildContent"] = content,
            ["Title"] = "Bench",
            ["IconName"] = "Add",
        });

        var a = Parameters("bench-a");
        var b = Parameters("bench-b");

        await ReportPassesAsync<BitButton>("BitButton.SetParametersAsync, 5 parameters, Class changing (+ its render)", iterations, rounds, a, b);
        await ReportPassesAsync<BitButton>("BitButton.SetParametersAsync, 5 parameters, nothing changing (+ its render)", iterations, rounds, a, a);
        await ReportPassesAsync<PlainButton>("reference: ComponentBase, same 5 parameters, Class changing (+ its render)", iterations, rounds, a, b);
    }

    private static async Task ReportPassesAsync<TComponent>(string name, int iterations, int rounds, ParameterView first, ParameterView second)
        where TComponent : IComponent
    {
        var services = new ServiceCollection();
        services.AddBitBlazorUIServices();
        services.AddSingleton<IJSRuntime, NullJsRuntime>();
        services.AddSingleton<NavigationManager, BenchNavigationManager>();
        await using var provider = services.BuildServiceProvider();

        using var renderer = new BenchRenderer(provider);
        var host = new MicroHost<TComponent>();
        var hostId = renderer.Attach(host);
        await renderer.RenderAsync(hostId, ParameterView.Empty);
        var component = host.Component ?? throw new InvalidOperationException($"{typeof(TComponent).Name} was not rendered.");

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var times = new List<double>();
            var bytes = new List<double>();

            for (var round = 0; round <= rounds; round++)
            {
                var allocated = GC.GetAllocatedBytesForCurrentThread();
                var stopwatch = Stopwatch.StartNew();
                for (var i = 0; i < iterations; i++)
                {
                    await component.SetParametersAsync((i & 1) == 0 ? first : second);
                }
                stopwatch.Stop();
                allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;

                if (round == 0) continue;

                times.Add(stopwatch.Elapsed.TotalNanoseconds / iterations);
                bytes.Add((double)allocated / iterations);
            }

            WriteRow(name, iterations, Median(times), Median(bytes));
        });
    }

    /// <summary>Renders one <typeparamref name="TComponent"/> and keeps the instance, so a benchmark can hand it parameters.</summary>
    private sealed class MicroHost<TComponent> : ComponentBase where TComponent : IComponent
    {
        public TComponent? Component { get; private set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TComponent>(0);
            builder.AddComponentReferenceCapture(1, component => Component = (TComponent)component);
            builder.CloseComponent();
        }
    }

    /// <summary>The reference: the same five parameters on a plain ComponentBase, set by the framework's reflection-based pass.</summary>
    private sealed class PlainButton : ComponentBase
    {
        [Parameter] public RenderFragment? ChildContent { get; set; }

        [Parameter] public string? Class { get; set; }

        [Parameter] public string? IconName { get; set; }

        [Parameter] public string? Style { get; set; }

        [Parameter] public string? Title { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "class", Class);
            builder.AddAttribute(2, "style", Style);
            builder.AddAttribute(3, "title", Title);
            builder.OpenElement(4, "i");
            builder.AddAttribute(5, "class", IconName);
            builder.CloseElement();
            builder.AddContent(6, ChildContent);
            builder.CloseElement();
        }
    }

    // ------------------------------------------------------------------ measuring

    private static void Report(string name, int iterations, int rounds, Action<int> run)
    {
        var times = new List<double>();
        var bytes = new List<double>();

        for (var round = 0; round <= rounds; round++)
        {
            var allocated = GC.GetAllocatedBytesForCurrentThread();
            var stopwatch = Stopwatch.StartNew();
            run(iterations);
            stopwatch.Stop();
            allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;

            if (round == 0) continue;

            times.Add(stopwatch.Elapsed.TotalNanoseconds / iterations);
            bytes.Add((double)allocated / iterations);
        }

        WriteRow(name, iterations, Median(times), Median(bytes));
    }

    private static void WriteRow(string name, int iterations, double nanoseconds, double bytes)
        => Console.WriteLine($"| {name} | {iterations:N0} | {nanoseconds:N1} ns | {bytes:N1} B |");

    private static double Median(List<double> values)
    {
        values.Sort();
        var middle = values.Count / 2;
        return values.Count % 2 == 1 ? values[middle] : (values[middle - 1] + values[middle]) / 2;
    }
}
