using Bit.CodeAnalyzers.SystemAnalyzers;
using Bit.CodeAnalyzers.SystemCodeFixes;
using static Bit.CodeAnalyzers.Tests.AnalyzerTestHarness;

namespace Bit.CodeAnalyzers.Tests;

[TestClass]
public class JSInteropValueTypeAnalyzerTests
{
    private const string Model = """
        global using System;
        global using System.Collections.Generic;
        global using System.Text.Json.Serialization;
        global using System.Threading.Tasks;
        global using Microsoft.AspNetCore.Components;
        global using Microsoft.JSInterop;

        public enum Orientation { Horizontal, Vertical }

        public enum Size : byte { Small, Large }

        [JsonConverter(typeof(JsonStringEnumConverter<Mode>))]
        public enum Mode { Light, Dark }

        [JsonConverter(typeof(JsonStringEnumConverter))]
        public enum LegacyMode { Light, Dark }

        public struct Point { public int X { get; set; } }

        public class Options
        {
            public string Id { get; set; } = "";
            public int Count { get; set; }
            public bool? IsRtl { get; set; }
            public DateTimeOffset At { get; set; }
            public Mode Mode { get; set; }
            public Inner Inner { get; set; } = new();
            public string[] Names { get; set; } = [];
            public byte[] Data { get; set; } = [];
            [JsonIgnore] public Orientation Ignored { get; set; }
            internal Orientation Hidden { get; set; }
        }

        public class Inner
        {
            public Orientation? Orientation { get; set; }
        }

        public class Ignoring
        {
            [JsonIgnore] public Orientation Orientation { get; set; }
        }

        public class Converted
        {
            [JsonConverter(typeof(JsonNumberEnumConverter<Orientation>))] public Orientation Orientation { get; set; }
        }

        public class Item
        {
            public List<Size> Sizes { get; set; } = [];
        }

        public record Area(int Width, string Name);

        public record Names(string First, string Last);

        public record Box(int Left, int Top, int Width, int Height, int Depth);

        public class Rect
        {
            public Rect() { }

            public Rect(double width) => Width = width;

            public double Width { get; set; }
        }

        public class Marker
        {
            [JsonConstructor]
            public Marker(Orientation orientation, string id) { }

            public Marker() { }
        }

        public static class Wrappers
        {
            public static ValueTask InvokeVoid(this IJSRuntime js, string identifier, params object?[]? args) => js.InvokeVoidAsync(identifier, args);

            public static async ValueTask<T?> InvokeJson<T>(this IJSRuntime js, string identifier, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo, params object?[]? args)
                => System.Text.Json.JsonSerializer.Deserialize(await js.InvokeAsync<System.Text.Json.JsonElement>(identifier, args), typeInfo);

            public static async ValueTask<TItem[]> InvokeArray<TItem>(this IJSRuntime js, string identifier, Func<System.Text.Json.JsonElement, TItem> read, params object?[]? args)
                => [.. System.Linq.Enumerable.Select((await js.InvokeAsync<System.Text.Json.JsonElement>(identifier, args)).EnumerateArray(), read)];
        }
        """;

    private static Task<string[]> Analyze(string source)
    {
        return GetDiagnostics(new JSInteropValueTypeAnalyzer(), [("Model.cs", Model), ("Test.cs", source)]);
    }

    private static string Reported(string text) => $"JSInteropValueTypeAnalyzer: {text}";

    [TestMethod]
    public async Task ReportsEnumsAndStructsPassedToJS()
    {
        var diagnostics = await Analyze("""
            public class Component(IJSRuntime js, IJSObjectReference module)
            {
                public async Task Run(Orientation orientation, Size? size, Point point)
                {
                    await js.InvokeVoidAsync("a", "id", 0.25m, true, orientation);
                    await module.InvokeVoidAsync("b", size);
                    await js.InvokeVoid("c", point, Orientation.Vertical);
                    await js.InvokeAsync<string>("d", new object?[] { orientation });
                    await js.InvokeVoidAsync("e", [orientation]);
                }
            }
            """);

        AssertDiagnostics(diagnostics,
            Reported("orientation"),
            Reported("size"),
            Reported("point"),
            Reported("Orientation.Vertical"),
            Reported("orientation"),
            Reported("orientation"));
    }

    // Blazor Server, WebAssembly and a Hybrid app on CoreCLR make these converters at runtime, so only a project that says
    // it is compiled ahead of time is told about them. IsAotCompatible and PublishAot are read themselves, since a repo may
    // turn the SDK's EnableAotAnalyzer off in Debug builds for speed (Bit.Build.props does), and
    // EnableBitJSInteropAotAnalyzer decides over all of them, both ways.
    [TestMethod]
    [DataRow("", false, DisplayName = "a JIT app")]
    [DataRow("IsAotCompatible=true", true, DisplayName = "an AOT-compatible library")]
    [DataRow("IsAotCompatible=true;EnableAotAnalyzer=false", true, DisplayName = "an AOT-compatible library in a local Debug build")]
    [DataRow("PublishAot=true", true, DisplayName = "a Native AOT app")]
    [DataRow("EnableAotAnalyzer=true", true, DisplayName = "the SDK's AOT analyzer on")]
    [DataRow("PublishAot=false;IsAotCompatible=False", false, DisplayName = "both off")]
    [DataRow("EnableBitJSInteropAotAnalyzer=true", true, DisplayName = "an app that opts in")]
    [DataRow("PublishAot=true;EnableBitJSInteropAotAnalyzer=false", false, DisplayName = "an AOT app that opts out")]
    [DataRow("IsAotCompatible=true;EnableBitJSInteropAotAnalyzer=", true, DisplayName = "an empty opt-in decides nothing")]
    public async Task ReportsOnlyInAProjectCompiledAheadOfTime(string buildProperties, bool reports)
    {
        var properties = buildProperties.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(property => property.Split('='))
            .ToDictionary(pair => pair[0], pair => pair[1]);

        var diagnostics = await GetDiagnostics(new JSInteropValueTypeAnalyzer(), [("Model.cs", Model), ("Test.cs", """
            public class Component(IJSRuntime js)
            {
                public async Task Run(Orientation orientation)
                {
                    await js.InvokeVoidAsync("a", orientation);
                }

                [JSInvokable]
                public void Callback(int[] numbers) { }
            }
            """)], buildProperties: properties);

        if (reports)
            AssertDiagnostics(diagnostics, Reported("orientation"), Reported("numbers"));
        else
            AssertDiagnostics(diagnostics);
    }

    [TestMethod]
    public async Task ReportsAValueCastToObjectButNotToItsNumber()
    {
        var diagnostics = await Analyze("""
            public class Component(IJSRuntime js)
            {
                public async Task Run(Orientation orientation, int[] numbers, string[] names)
                {
                    await js.InvokeVoidAsync("a", (object)orientation);
                    await js.InvokeVoidAsync("b", (object)numbers);
                    await js.InvokeVoidAsync("c", (int)orientation, (object)names);
                }
            }
            """);

        AssertDiagnostics(diagnostics, Reported("orientation"), Reported("numbers"));
    }

    [TestMethod]
    public async Task ReportsAValueSetOnJS()
    {
        var diagnostics = await Analyze("""
            public class Component(IJSRuntime js, IJSObjectReference module)
            {
                public async Task Run(Orientation orientation, Options options)
                {
                    await js.SetValueAsync("settings.orientation", orientation);
                    await module.SetValueAsync("settings.options", options);
                    await js.SetValueAsync("settings.name", "name");
                    var read = await js.GetValueAsync<Orientation>("settings.orientation");
                }
            }
            """);

        AssertDiagnostics(diagnostics, Reported("orientation"), Reported("options"), Reported("GetValueAsync<Orientation>"));
    }

    [TestMethod]
    public async Task AcceptsTypesJsonHasConvertersFor()
    {
        var diagnostics = await Analyze("""
            public class Component(IJSRuntime js, ElementReference element)
            {
                public async Task Run(int? count, Mode mode, Options options, object anything, DotNetObjectReference<Component> reference)
                {
                    await js.InvokeVoidAsync("a", "id", 1, 2L, 0.5, 0.25m, true, count, 'c', DateTime.Now, DateTimeOffset.Now, TimeSpan.Zero, Guid.Empty);
                    await js.InvokeVoidAsync("b", element, mode, anything, reference, new byte[] { 1 }, new[] { "x" }, null);
                    await js.InvokeVoidAsync("c", options.Inner.Orientation.HasValue ? (int)options.Inner.Orientation.Value : null);
                    var name = await js.InvokeAsync<string>("d");
                    var size = await js.InvokeAsync<int>("e");
                }
            }
            """);

        AssertDiagnostics(diagnostics);
    }

    [TestMethod]
    public async Task ReportsTheNonGenericStringEnumConverter()
    {
        var diagnostics = await Analyze("""
            public class Component(IJSRuntime js)
            {
                public ValueTask Run(LegacyMode mode) => js.InvokeVoidAsync("a", mode);
            }
            """);

        AssertDiagnostics(diagnostics, Reported("mode"));

        var message = await GetMessage("""
            public class Component(IJSRuntime js)
            {
                public ValueTask Run(LegacyMode mode) => js.InvokeVoidAsync("a", mode);
            }
            """);

        Assert.AreEqual("This argument is LegacyMode, which JS interop can't serialize in a Native AOT app. Its JsonStringEnumConverter builds the enum's converter at runtime: name JsonStringEnumConverter<LegacyMode> instead.", message);
    }

    [TestMethod]
    public async Task ReportsAnEnumInsideAnObjectPassedToJS()
    {
        var diagnostics = await Analyze("""
            public class Component(IJSRuntime js)
            {
                public ValueTask Run(Options options) => js.InvokeVoidAsync("a", options);
            }
            """);

        AssertDiagnostics(diagnostics, Reported("options"));

        var message = await GetMessage("""
            public class Component(IJSRuntime js)
            {
                public ValueTask Run(Options options) => js.InvokeVoidAsync("a", options);
            }
            """);

        Assert.AreEqual("Inner.Orientation in this argument is Orientation, which JS interop can't serialize in a Native AOT app. Pass it as a number or a string, or give the enum a JsonConverter.", message);
    }

    [TestMethod]
    public async Task ReportsAPropertyWhoseTypeHasNoConverterOfItsOwn()
    {
        var diagnostics = await Analyze("""
            public class Component(IJSRuntime js)
            {
                public ValueTask Run(Converted converted) => js.InvokeVoidAsync("a", converted);
            }
            """);

        AssertDiagnostics(diagnostics, Reported("converted"));
    }

    [TestMethod]
    public async Task ReportsAMemberJsonIgnores()
    {
        var diagnostics = await Analyze("""
            public class Component(IJSRuntime js)
            {
                public ValueTask Run(Ignoring ignoring) => js.InvokeVoidAsync("a", ignoring);
            }
            """);

        AssertDiagnostics(diagnostics, Reported("ignoring"));
    }

    [TestMethod]
    public async Task ReportsCollectionsOfValueTypes()
    {
        var diagnostics = await Analyze("""
            public class Component(IJSRuntime js)
            {
                public async Task Run(int[] numbers, List<double> values, Dictionary<string, int> counts, Item item, List<string> names, List<byte> bytes, Mode[] modes)
                {
                    await js.InvokeVoidAsync("a", numbers);
                    await js.InvokeVoidAsync("b", values);
                    await js.InvokeVoidAsync("c", counts);
                    await js.InvokeVoidAsync("d", item);
                    await js.InvokeVoidAsync("e", names);
                    await js.InvokeVoidAsync("f", bytes);
                    await js.InvokeVoidAsync("g", modes);
                }
            }
            """);

        AssertDiagnostics(diagnostics, Reported("numbers"), Reported("values"), Reported("counts"), Reported("item"), Reported("bytes"), Reported("modes"));
    }

    [TestMethod]
    public async Task ReportsClassesWhoseConstructorTakesAValueType()
    {
        var diagnostics = await Analyze("""
            public class Component(IJSRuntime js)
            {
                public async Task Run(Area area, Names names, Box box, Rect rect, Marker marker)
                {
                    await js.InvokeVoidAsync("a", area);
                    await js.InvokeVoidAsync("b", names, box, rect);
                    await js.InvokeVoidAsync("c", marker);
                    var read = await js.InvokeAsync<Area>("d");
                }
            }
            """);

        AssertDiagnostics(diagnostics, Reported("area"), Reported("marker"), Reported("InvokeAsync<Area>"));

        var message = await GetMessage("""
            public class Component(IJSRuntime js)
            {
                public ValueTask Run(Area area) => js.InvokeVoidAsync("a", area);
            }
            """);

        Assert.AreEqual("This argument is Area, which JS interop can't serialize in a Native AOT app. Its constructor takes a value type: give it a public parameterless constructor, or use a class that has one.", message);
    }

    [TestMethod]
    public async Task ReportsTheValueJSReturns()
    {
        var diagnostics = await Analyze("""
            public class Component(IJSRuntime js)
            {
                public async Task Run()
                {
                    var orientation = await js.InvokeAsync<Orientation>("a");
                    var inner = await js.InvokeAsync<Inner>("b");
                    var mode = await js.InvokeAsync<Mode>("c");
                }

                public ValueTask<T> Get<T>() => js.InvokeAsync<T>("d");

                public async Task Read(System.Text.Json.Serialization.Metadata.JsonTypeInfo<Inner> typeInfo) => await js.InvokeJson("e", typeInfo);

                public async Task ReadEach() => await js.InvokeArray("f", item => (Orientation)item.GetInt32());
            }
            """);

        AssertDiagnostics(diagnostics, Reported("InvokeAsync<Orientation>"), Reported("InvokeAsync<Inner>"));
    }

    [TestMethod]
    public async Task ReportsJSInvokableParametersAndResults()
    {
        var diagnostics = await Analyze("""
            public class Component
            {
                [JSInvokable] public void OnSwipe(Orientation orientation, string id, int delta) { }

                [JSInvokable] public Task<Size> GetSize() => Task.FromResult(Size.Small);

                [JSInvokable] public Task OnChange(Inner inner, Mode mode) => Task.CompletedTask;

                public void NotInvokable(Orientation orientation) { }
            }
            """);

        AssertDiagnostics(diagnostics, Reported("orientation"), Reported("GetSize"), Reported("inner"));
    }

    [TestMethod]
    public async Task IgnoresCallsThatAreNotJSInterop()
    {
        var diagnostics = await Analyze("""
            public class Component
            {
                public static void Log(params object?[] args) { }

                public void Run(Orientation orientation) => Log(orientation);
            }
            """);

        AssertDiagnostics(diagnostics);
    }

    [TestMethod]
    public async Task CastsAnEnumArgumentToItsUnderlyingType()
    {
        var actual = await ApplyFixAll(new JSInteropValueTypeAnalyzer(), new JSInteropValueTypeCodeFixProvider(), Model + """

            public class Component(IJSRuntime js)
            {
                public ValueTask Run(Orientation orientation, Size? size, Inner inner)
                    => js.InvokeVoidAsync("a", orientation, size, inner.Orientation ?? Orientation.Vertical, Orientation.Horizontal);
            }
            """);

        var expected = """
                    => js.InvokeVoidAsync("a", (int)orientation, (byte?)size, (int)(inner.Orientation ?? Orientation.Vertical), (int)Orientation.Horizontal);
            }
            """;

        Assert.IsTrue(actual.ReplaceLineEndings().EndsWith(expected.ReplaceLineEndings(), StringComparison.Ordinal), actual);
    }

    [TestMethod]
    public async Task OffersNoCastForAnEnumWrittenAsItsName()
    {
        // A number would reach JS in place of the name it expects.
        var fixes = await CountCodeFixes(new JSInteropValueTypeAnalyzer(), new JSInteropValueTypeCodeFixProvider(), Model + """

            public class Component(IJSRuntime js)
            {
                public ValueTask Run(LegacyMode mode) => js.InvokeVoidAsync("a", mode);
            }
            """);

        Assert.AreEqual(0, fixes);
    }

    private static async Task<string> GetMessage(string source)
    {
        return string.Join(Environment.NewLine, await GetMessages(new JSInteropValueTypeAnalyzer(), [("Model.cs", Model), ("Test.cs", source)]));
    }
}
