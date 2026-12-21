using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>A document whose plumbing the Bsync generator writes (D4).</summary>
[BsyncDocument("tickets")]
public partial class Ticket : BsyncEntity
{
    [BsyncIndexed]
    public string Title { get; set; } = string.Empty;

    [BsyncIndexed("by-priority", Version = 2)]
    public int Priority { get; set; }

    [BsyncMergeAsSet]
    public List<string> Labels { get; set; } = [];

    [BsyncMergeAsCounter]
    [JsonPropertyName("votes")]
    public int Upvotes { get; set; }

    public Dictionary<string, int>? Estimates { get; set; }

    public string[] Watchers { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; set; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Ticket))]
[JsonSerializable(typeof(BsyncPullRequest))]
[JsonSerializable(typeof(BsyncPullResult<Ticket>))]
[JsonSerializable(typeof(BsyncPushRequest<Ticket>))]
[JsonSerializable(typeof(BsyncPushResult<Ticket>))]
public sealed partial class TicketJson : JsonSerializerContext;

/// <summary>D4: the source generator.</summary>
[TestClass]
public sealed class GeneratorTests
{
    [TestMethod(DisplayName = "D4: the generated cloner copies deeply, without reflection or JSON")]
    public void CloneIsDeep()
    {
        var ticket = new Ticket { Id = "t1", Title = "a", Priority = 3, Labels = ["x"], Upvotes = 2, Estimates = new() { ["dev"] = 1 }, Watchers = ["w"], Unknown = new() { ["later"] = JsonDocument.Parse("1").RootElement } };

        var copy = Ticket.SyncClone(ticket);
        copy.Labels.Add("y");
        copy.Estimates!["dev"] = 5;
        copy.Watchers[0] = "z";

        Assert.AreEqual(("t1", "a", 3, 2), (copy.Id, copy.Title, copy.Priority, copy.Upvotes));
        Assert.AreSequenceEqual(["x"], ticket.Labels);
        Assert.AreEqual(1, ticket.Estimates!["dev"]);
        Assert.AreEqual("w", ticket.Watchers[0]);
        Assert.IsTrue(copy.Unknown!.ContainsKey("later"));
        Assert.AreNotSame(ticket.Unknown, copy.Unknown);
    }

    [TestMethod(DisplayName = "D4: indexes and merge options come from the attributes, with the context's JSON names")]
    public void IndexesAndMergeOptions()
    {
        Assert.AreSequenceEqual(["title", "by-priority"], Ticket.SyncIndexes.All.Select(i => i.Name));
        Assert.AreEqual(2, Ticket.SyncIndexes.Priority.Version);
        Assert.AreSequenceEqual(["/labels"], Ticket.SyncMergeOptions.Sets);
        Assert.AreSequenceEqual(["/votes"], Ticket.SyncMergeOptions.Counters);
#pragma warning disable MSTEST0032 // The generator emits a constant; this checks the value it emits.
        Assert.AreEqual("tickets", Ticket.SyncCollection);
#pragma warning restore MSTEST0032

        var merged = BsyncThreeWayMerge.Merge(
            new Ticket { Id = "t", Labels = ["a"], Upvotes = 1 },
            new Ticket { Id = "t", Labels = ["a", "b"], Upvotes = 2 },
            new Ticket { Id = "t", Labels = ["a", "c"], Upvotes = 3 },
            TicketJson.Default.Ticket,
            Ticket.SyncMergeOptions);
        Assert.IsEmpty(merged.Conflicts);
        Assert.AreSequenceEqual(["a", "b", "c"], merged.Merged.Labels.Order());
        Assert.AreEqual(4, merged.Merged.Upvotes);
    }

    [TestMethod(DisplayName = "D4: the typed registrations wire client and server with the context, indexes and cloner")]
    public async Task TypedRegistrations()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddBitBsyncServerServices(bsync => bsync.UseInMemory().AddTicket());
        await using var app = builder.Build();
        app.MapBitBsync(_ => "tenant", allowAnonymous: true);
        await app.StartAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBitBsyncServices(bsync => bsync
            .UseHttp(app.GetTestServer().BaseAddress, _ => app.GetTestServer().CreateClient())
            .UseInMemory()
            .AddTicket(configure: options => options with { Interval = TimeSpan.FromHours(1) }));
        await using var provider = services.BuildServiceProvider();


        await provider.GetRequiredService<IBsyncCollection<Ticket>>().SaveAsync(new Ticket { Id = "t1", Title = "hello" });
        var reader = (IBsyncDocumentReader<Ticket>)app.Services.GetRequiredService<IBsyncAuthority<Ticket>>();
        BsyncStoredDocument<Ticket>? stored = null;
        for (var attempt = 0; attempt < 250 && stored is null; attempt++)
        {
            await Task.Delay(20);
            stored = await reader.GetAsync(new BsyncCallContext(new(), "tenant"), "t1");
        }

        Assert.AreEqual("hello", stored!.Document.Title);
    }

    private static (ImmutableArray<Diagnostic> Diagnostics, string[] Sources) Run(string source)
    {
        var references = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && a.Location.Length > 0)
            .Select(a => MetadataReference.CreateFromFile(a.Location))
            .Append(MetadataReference.CreateFromFile(typeof(BsyncDocumentAttribute).Assembly.Location));
        var compilation = CSharpCompilation.Create("Generated", [CSharpSyntaxTree.ParseText(source)], references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var driver = CSharpGeneratorDriver.Create(new BsyncDocumentGenerator()).RunGenerators(compilation);
        var result = driver.GetRunResult();
        return (result.Diagnostics, result.GeneratedTrees.Select(t => t.ToString()).ToArray());
    }

    [TestMethod(DisplayName = "D4: the generator explains what it cannot do")]
    [DataRow("[Bit.Bsync.BsyncDocument(\"plain\")] public class Plain : Bit.Bsync.BsyncEntity { }", "BSYNC002")]
    [DataRow("[Bit.Bsync.BsyncDocument(\"bare\")] public partial class Bare { public string Text { get; set; } = \"\"; }", "BSYNC005")]
    [DataRow("[Bit.Bsync.BsyncDocument(\"lonely\")] public partial class Lonely : Bit.Bsync.BsyncEntity { }", "BSYNC001")]
    [DataRow("[Bit.Bsync.BsyncDocument(\"odd\")] public partial class Odd : Bit.Bsync.BsyncEntity { public System.Collections.Generic.List<Odd> Children { get; set; } = []; }", "BSYNC003")]
    public void Diagnostics(string source, string id)
    {
        var (diagnostics, _) = Run(source);

        Assert.Contains(d => d.Id == id, diagnostics);
    }

    [TestMethod(DisplayName = "D4: a document without an explicit collection name gets BSYNC006, which names the derived one; the derived name is unchanged")]
    [DataRow("[Bit.Bsync.BsyncDocument]")]
    [DataRow("[Bit.Bsync.BsyncDocument(\"\")]")]
    public void ImplicitCollectionNameIsReported(string attribute)
    {
        var (diagnostics, sources) = Run($$"""
            using System.Text.Json.Serialization;
            namespace App;
            {{attribute}}
            public partial class OrderLine : Bit.Bsync.BsyncEntity
            {
            }
            [JsonSerializable(typeof(OrderLine))]
            public partial class OrderLineJson : JsonSerializerContext;
            """);

        var warning = Assert.ContainsSingle(diagnostics, string.Join("; ", diagnostics));
        Assert.AreEqual(("BSYNC006", DiagnosticSeverity.Warning), (warning.Id, warning.Severity));
        Assert.Contains("[BsyncDocument(\"orderLine\")]", warning.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Contains("const string SyncCollection = \"orderLine\"", Assert.ContainsSingle(sources), StringComparison.Ordinal);
    }

    [TestMethod(DisplayName = "D4: a document that names its collection gets no BSYNC006")]
    public void ExplicitCollectionNameIsQuiet()
    {
        var (diagnostics, sources) = Run("""
            using System.Text.Json.Serialization;
            namespace App;
            [Bit.Bsync.BsyncDocument("lines")]
            public partial class OrderLine : Bit.Bsync.BsyncEntity
            {
            }
            [JsonSerializable(typeof(OrderLine))]
            public partial class OrderLineJson : JsonSerializerContext;
            """);

        Assert.IsEmpty(diagnostics, string.Join("; ", diagnostics));
        Assert.Contains("const string SyncCollection = \"lines\"", Assert.ContainsSingle(sources), StringComparison.Ordinal);
    }

    /// <summary>Runs the generator, compiles its output with the source and loads the result (System.Text.Json's generator does not run here, so sources declare no context).</summary>
    private static System.Reflection.Assembly Compile(string source)
    {
        var references = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && a.Location.Length > 0)
            .Select(a => MetadataReference.CreateFromFile(a.Location))
            .Append(MetadataReference.CreateFromFile(typeof(BsyncDocumentAttribute).Assembly.Location));
        var parse = new CSharpParseOptions(LanguageVersion.Preview);
        var compilation = CSharpCompilation.Create("Generated" + Guid.NewGuid().ToString("N"), [CSharpSyntaxTree.ParseText(source, parse)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        CSharpGeneratorDriver.Create([new BsyncDocumentGenerator().AsSourceGenerator()], parseOptions: parse)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var generatorDiagnostics);
        using var image = new MemoryStream();
        var emitted = output.Emit(image);
        var errors = generatorDiagnostics.Concat(emitted.Diagnostics).Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        Assert.IsEmpty(errors, string.Join("; ", errors.Select(e => e.ToString())));
        var context = new System.Runtime.Loader.AssemblyLoadContext(null, isCollectible: true);
        image.Position = 0;
        return context.LoadFromStream(image);
    }

    private static object Clone(System.Reflection.Assembly assembly, string type, object source)
    {
        var clone = assembly.GetType(type)!.GetMethod("SyncClone");
        Assert.IsNotNull(clone, "No SyncClone was generated.");
        return clone.Invoke(null, [source])!;
    }

    [TestMethod(DisplayName = "D4: the cloner copies members System.Text.Json serializes through [JsonInclude], whatever their setter")]
    public void CloneCopiesJsonIncludedMembers()
    {
        var assembly = Compile("""
            using System.Text.Json.Serialization;
            namespace App;
            [Bit.Bsync.BsyncDocument("card")]
            public partial class Card : Bit.Bsync.BsyncEntity
            {
                [JsonInclude] public int Revision { get; private set; }
                [JsonInclude] internal string Owner { get; set; } = "";
                [JsonInclude] public string Note = "";
                public string Title { get; set; } = "";
                public void Set(int revision, string owner) { Revision = revision; Owner = owner; }
                public string Read() => $"{Revision}/{Owner}/{Note}/{Title}";
            }
            """);
        var type = assembly.GetType("App.Card")!;
        var card = Activator.CreateInstance(type)!;
        type.GetMethod("Set")!.Invoke(card, [7, "ann"]);
        type.GetField("Note")!.SetValue(card, "n");
        type.GetProperty("Title")!.SetValue(card, "t");

        var copy = Clone(assembly, "App.Card", card);

        Assert.AreEqual("7/ann/n/t", type.GetMethod("Read")!.Invoke(copy, []));
    }

    [TestMethod(DisplayName = "D4: the cloner copies serialized fields of base classes too")]
    public void CloneCopiesBaseClassFields()
    {
        var assembly = Compile("""
            using System.Text.Json.Serialization;
            namespace App;
            public class CardBase : Bit.Bsync.BsyncEntity
            {
                [JsonInclude] public string Tag = "";
                [JsonInclude] protected internal string Owner = "";
                public int[] Marks = [];
            }
            [Bit.Bsync.BsyncDocument("card")]
            public partial class Card : CardBase
            {
                public string Title { get; set; } = "";
                public void Set(string owner) => Owner = owner;
                public string Read() => $"{Tag}/{Owner}/{string.Join(",", Marks)}/{Title}";
            }
            """);
        var type = assembly.GetType("App.Card")!;
        var card = Activator.CreateInstance(type)!;
        type.GetField("Tag")!.SetValue(card, "tag");
        type.GetField("Marks")!.SetValue(card, new[] { 1, 2 });
        type.GetMethod("Set")!.Invoke(card, ["ann"]);
        type.GetProperty("Title")!.SetValue(card, "t");

        var copy = Clone(assembly, "App.Card", card);

        Assert.AreEqual("tag/ann/1,2/t", type.GetMethod("Read")!.Invoke(copy, []));
        Assert.AreNotSame(type.GetField("Marks")!.GetValue(card), type.GetField("Marks")!.GetValue(copy));
    }

    [TestMethod(DisplayName = "D4: structs are copied by assignment only when nothing inside them is mutable; others fall back to the JSON cloner")]
    public void StructsWithMutableReferencesAreNotSharedByTheCloner()
    {
        var (diagnostics, sources) = Run("""
            using System.Collections.Generic;
            using System.Text.Json.Serialization;
            namespace App;
            public struct Labels { public List<string> Items { get; set; } }
            [Bit.Bsync.BsyncDocument("card")]
            public partial class Card : Bit.Bsync.BsyncEntity
            {
                public Labels Labels { get; set; }
                public List<Labels> History { get; set; } = [];
            }
            [JsonSerializable(typeof(Card))]
            public partial class CardJson : JsonSerializerContext;
            """);

        Assert.Contains(d => d.Id == "BSYNC003" && d.GetMessage().Contains("Labels", StringComparison.Ordinal), diagnostics);
        Assert.DoesNotContain("SyncClone(", Assert.ContainsSingle(sources), StringComparison.Ordinal);

        var assembly = Compile("""
            namespace App;
            public readonly record struct Point(int X, int Y, string Name);
            [Bit.Bsync.BsyncDocument("shape")]
            public partial class Shape : Bit.Bsync.BsyncEntity
            {
                public Point Origin { get; set; }
                public System.Collections.Generic.List<Point> Path { get; set; } = [];
                public System.Guid Key { get; set; }
                public (int, string) Pair { get; set; }
            }
            """);
        var type = assembly.GetType("App.Shape")!;
        var shape = Activator.CreateInstance(type)!;
        var point = Activator.CreateInstance(assembly.GetType("App.Point")!, 1, 2, "o")!;
        type.GetProperty("Origin")!.SetValue(shape, point);

        Assert.AreEqual(point, type.GetProperty("Origin")!.GetValue(Clone(assembly, "App.Shape", shape)));
    }

    [TestMethod(DisplayName = "D4: a serialized private field of a base class falls back to the JSON cloner, with BSYNC003")]
    public void UnreachableBaseClassFieldIsReported()
    {
        var (diagnostics, sources) = Run("""
            using System.Text.Json.Serialization;
            namespace App;
            public class CardBase : Bit.Bsync.BsyncEntity
            {
                [JsonInclude] private string _secret = "";
            }
            [Bit.Bsync.BsyncDocument("card")]
            public partial class Card : CardBase
            {
            }
            [JsonSerializable(typeof(Card))]
            public partial class CardJson : JsonSerializerContext;
            """);

        Assert.Contains(d => d.Id == "BSYNC003" && d.GetMessage().Contains("_secret", StringComparison.Ordinal), diagnostics);
        Assert.DoesNotContain("SyncClone(", Assert.ContainsSingle(sources), StringComparison.Ordinal);
    }

    [TestMethod(DisplayName = "D4: a serialized member the cloner cannot copy falls back to the JSON cloner, with BSYNC003")]
    public void UncopyableJsonIncludedMemberIsReported()
    {
        var (diagnostics, sources) = Run("""
            using System.Text.Json.Serialization;
            namespace App;
            [Bit.Bsync.BsyncDocument("card")]
            public partial class Card : Bit.Bsync.BsyncEntity
            {
                [JsonInclude] public readonly int Fixed;
            }
            [JsonSerializable(typeof(Card))]
            public partial class CardJson : JsonSerializerContext;
            """);

        Assert.Contains(d => d.Id == "BSYNC003", diagnostics);
        Assert.DoesNotContain("SyncClone(", Assert.ContainsSingle(sources), StringComparison.Ordinal);
    }

    [TestMethod(DisplayName = "D4: a context with JsonSerializerDefaults.Web names merge members in camel case, unless it sets a policy")]
    [DataRow("[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]", "/labels")]
    [DataRow("[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, PropertyNamingPolicy = JsonKnownNamingPolicy.Unspecified)]", "/Labels")]
    [DataRow("[JsonSourceGenerationOptions(JsonSerializerDefaults.General)]", "/Labels")]
    public void WebDefaultsAreCamelCase(string options, string pointer)
    {
        var (diagnostics, sources) = Run($$"""
            using System.Collections.Generic;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            namespace App;
            [Bit.Bsync.BsyncDocument("card")]
            public partial class Card : Bit.Bsync.BsyncEntity
            {
                [Bit.Bsync.BsyncMergeAsSet] public List<string> Labels { get; set; } = [];
            }
            {{options}}
            [JsonSerializable(typeof(Card))]
            public partial class CardJson : JsonSerializerContext;
            """);

        Assert.DoesNotContain(d => d.Severity >= DiagnosticSeverity.Warning, diagnostics, string.Join("; ", diagnostics));
        Assert.Contains($"[\"{pointer}\"]", Assert.ContainsSingle(sources), StringComparison.Ordinal);
    }

    [TestMethod(DisplayName = "D4: a record class is a document too, and its generated code compiles and clones")]
    public void RecordClassIsSupported()
    {
        var assembly = Compile("""
            using System.Text.Json.Serialization;
            namespace App;
            [Bit.Bsync.BsyncDocument("card")]
            public partial record class Card
            {
                public string Id { get; set; } = "";
                public Bit.Bsync.BsyncHlcTimestamp UpdatedAt { get; set; }
                public bool Deleted { get; set; }
                public string Title { get; set; } = "";
            }
            """);
        var type = assembly.GetType("App.Card")!;
        var card = Activator.CreateInstance(type)!;
        type.GetProperty("Title")!.SetValue(card, "t");

        var copy = Clone(assembly, "App.Card", card);

        Assert.AreNotSame(card, copy);
        Assert.AreEqual(card, copy); // record equality: every member copied
        Assert.IsTrue(typeof(IBsyncEntity).IsAssignableFrom(type));
    }

    [TestMethod(DisplayName = "D4: a record struct is refused with BSYNC002")]
    public void RecordStructIsRefused()
    {
        var (diagnostics, _) = Run("[Bit.Bsync.BsyncDocument(\"point\")] public partial record struct Point(int X);");

        Assert.Contains(d => d.Id == "BSYNC002", diagnostics);
    }

    [TestMethod(DisplayName = "D4: declared IBsyncEntity members get the interface, and the generated code compiles")]
    public void DeclaredMembersCompile()
    {
        const string source = """
            using System.Text.Json.Serialization;
            namespace App;
            [Bit.Bsync.BsyncDocument("card")]
            public partial class Card
            {
                public string Id { get; set; } = "";
                public Bit.Bsync.BsyncHlcTimestamp UpdatedAt { get; set; }
                public bool Deleted { get; set; }
                [Bit.Bsync.BsyncIndexed] public string? Tag { get; set; }
            }
            [JsonSerializable(typeof(Card))]
            public partial class CardJson : JsonSerializerContext;
            """;
        var (diagnostics, sources) = Run(source);

        Assert.DoesNotContain(d => d.Severity >= DiagnosticSeverity.Warning, diagnostics, string.Join("; ", diagnostics));
        var generated = Assert.ContainsSingle(sources);
        Assert.Contains("partial class Card : global::Bit.Bsync.IBsyncEntity", generated, StringComparison.Ordinal);
        Assert.Contains("const string SyncCollection = \"card\"", generated, StringComparison.Ordinal);
        Assert.Contains("AddCard(this global::Bit.Bsync.BsyncClientBuilder", generated, StringComparison.Ordinal);
    }
}
