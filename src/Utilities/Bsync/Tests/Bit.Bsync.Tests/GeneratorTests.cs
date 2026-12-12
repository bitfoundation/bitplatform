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
    [DataRow("[Bit.Bsync.BsyncDocument] public class Plain : Bit.Bsync.BsyncEntity { }", "BSYNC002")]
    [DataRow("[Bit.Bsync.BsyncDocument] public partial class Bare { public string Text { get; set; } = \"\"; }", "BSYNC005")]
    [DataRow("[Bit.Bsync.BsyncDocument] public partial class Lonely : Bit.Bsync.BsyncEntity { }", "BSYNC001")]
    [DataRow("[Bit.Bsync.BsyncDocument] public partial class Odd : Bit.Bsync.BsyncEntity { public System.Collections.Generic.List<Odd> Children { get; set; } = []; }", "BSYNC003")]
    public void Diagnostics(string source, string id)
    {
        var (diagnostics, _) = Run(source);

        Assert.Contains(d => d.Id == id, diagnostics);
    }

    [TestMethod(DisplayName = "D4: declared IBsyncEntity members get the interface, and the generated code compiles")]
    public void DeclaredMembersCompile()
    {
        const string source = """
            using System.Text.Json.Serialization;
            namespace App;
            [Bit.Bsync.BsyncDocument]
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
