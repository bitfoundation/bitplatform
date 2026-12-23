using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>
/// Port plan O6: an application that keeps one <see cref="JsonSerializerOptions"/> chaining several source-generated
/// contexts (the document in its own context, the protocol types in another, camelCase names) registers collections from
/// those options on both sides, with no reflection fallback.
/// </summary>
[TestClass]
public sealed class JsonOptionsCollectionTests
{
    private static JsonSerializerOptions ChainedOptions() => new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        TypeInfoResolver = JsonTypeInfoResolver.Combine(DocumentContext.Default, ProtocolContext.Default),
    };

    [TestMethod(DisplayName = "O6: client and server built from a chained JsonSerializerOptions replicate")]
    public async Task ChainedOptionsReplicate()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddBitBsyncServerServices(bsync => bsync.UseInMemory().AddCollection<Note>("notes", ChainedOptions()));
        await using var server = builder.Build();
        server.MapBitBsync(_ => "tenant", allowAnonymous: true);
        await server.StartAsync();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBitBsyncServices(bsync => bsync
            .UseHttp(server.GetTestServer().BaseAddress, _ => server.GetTestServer().CreateClient())
            .UseInMemory()
            .AddCollection<Note>("notes", ChainedOptions(), configure: options => options with { Interval = TimeSpan.FromHours(1) }));
        await using var provider = services.BuildServiceProvider();
        var notes = provider.GetRequiredService<IBsyncCollection<Note>>();
        await notes.SaveAsync(new Note { Id = "n1", Title = "from chained options" });
        var session = provider.GetRequiredService<BsyncSession<Note>>();
        for (var attempt = 0; attempt < 250 && session.Status.Pending > 0; attempt++)
        {
            await Task.Delay(20);
        }

        var authority = server.Services.GetRequiredService<IBsyncAuthority<Note>>();
        var stored = await ((IBsyncDocumentReader<Note>)authority).GetAsync(new BsyncCallContext(new(), "tenant"), "n1");
        Assert.AreEqual("from chained options", stored!.Document.Title);
    }

    [TestMethod(DisplayName = "O6: a resolver chain without the protocol types fails at registration and names the missing type")]
    public void MissingProtocolTypesFailEarly()
    {
        var options = new JsonSerializerOptions { TypeInfoResolver = DocumentContext.Default };

        var error = Assert.ThrowsExactly<InvalidOperationException>(() => BsyncJsonTypes<Note>.From(options));

        Assert.Contains(nameof(BsyncPullRequest), error.Message);
    }

    [TestMethod(DisplayName = "O6: a resolver chain without the document fails at registration")]
    public void MissingDocumentFailsEarly()
    {
        // The protocol context alone would do: its generic protocol types generate the document's metadata too.
        var options = new JsonSerializerOptions { TypeInfoResolver = UnrelatedContext.Default };
        var services = new ServiceCollection();

        var error = Assert.ThrowsExactly<ArgumentException>(() => services.AddBitBsyncServerServices(b => b.UseInMemory().AddCollection<Note>("notes", options)));

        Assert.Contains(nameof(Note), error.Message);
    }
}

/// <summary>The application's own document context.</summary>
[JsonSerializable(typeof(Note))]
internal sealed partial class DocumentContext : JsonSerializerContext;

/// <summary>A second context with the protocol types, chained with the first.</summary>
[JsonSerializable(typeof(BsyncPullRequest))]
[JsonSerializable(typeof(BsyncPullResult<Note>))]
[JsonSerializable(typeof(BsyncPushRequest<Note>))]
[JsonSerializable(typeof(BsyncPushResult<Note>))]
internal sealed partial class ProtocolContext : JsonSerializerContext;

/// <summary>A context that knows nothing about notes.</summary>
[JsonSerializable(typeof(int))]
internal sealed partial class UnrelatedContext : JsonSerializerContext;
