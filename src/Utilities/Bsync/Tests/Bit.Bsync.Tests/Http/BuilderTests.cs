using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>
/// D2, D3: one builder per side. A server registers storage and collections with <c>AddBitBsyncServerServices</c> and maps them
/// with <c>MapBitBsync</c> (fail-closed); a client registers server, storage and collections with <c>AddBitBsyncServices</c>.
/// </summary>
[TestClass]
public sealed class BuilderTests
{
    private static async Task<WebApplication> ServerAsync(bool allowAnonymous)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddBitBsyncServerServices(bsync => bsync
            .UseInMemory()
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: notes => notes with
            {
                Validator = (_, operation, _) => operation.Document.Title == "bad" ? "title-refused" : null,
            }));
        var app = builder.Build();
        app.MapBitBsync(_ => "tenant", allowAnonymous);
        await app.StartAsync();
        return app;
    }

    [TestMethod(DisplayName = "D2 D3: a client built with AddBitBsyncServices replicates with a server built with AddBitBsyncServerServices and MapBitBsync")]
    public async Task BuildersReplicate()
    {
        await using var server = await ServerAsync(allowAnonymous: true);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBitBsyncServices(bsync => bsync
            .UseHttp(server.GetTestServer().BaseAddress, _ => server.GetTestServer().CreateClient())
            .UseInMemory()
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: options => options with { Interval = TimeSpan.FromHours(1) }));
        await using var provider = services.BuildServiceProvider();
        var notes = provider.GetRequiredService<IBsyncCollection<Note>>();

        var saved = await notes.SaveAsync(new Note { Id = "n1", Title = "hello" });
        var refused = await notes.SaveAsync(new Note { Id = "n2", Title = "bad" });
        var session = provider.GetRequiredService<BsyncSession<Note>>();
        for (var attempt = 0; attempt < 250 && (session.Status.Pending > 0 || session.Status.Rejected == 0); attempt++)
        {
            await Task.Delay(20);
        }

        var authority = server.Services.GetRequiredService<IBsyncAuthority<Note>>();
        var stored = await ((IBsyncDocumentReader<Note>)authority).GetAsync(new BsyncCallContext(new(), "tenant"), "n1");
        Assert.AreEqual("hello", stored!.Document.Title);
        Assert.AreEqual(1, session.Status.Rejected); // the server's validator, configured through the builder
        Assert.AreEqual(BsyncConfirmation.SavedLocally, saved.Confirmation);
        Assert.AreEqual(BsyncConfirmation.SavedLocally, refused.Confirmation);
    }

    [TestMethod(DisplayName = "D3 A1: MapBitBsync fails closed: anonymous callers get 401 unless allowed")]
    public async Task MapBsyncFailsClosed()
    {
        await using var server = await ServerAsync(allowAnonymous: false);
        var client = server.GetTestServer().CreateClient();
        client.DefaultRequestHeaders.Add("Bsync-Protocol", "1");
        client.DefaultRequestHeaders.Add("Bsync-Schema", BsyncClientBuilder.DefaultSchemaId("notes"));

        var response = await client.PostAsync("sync/collections/notes/pull", new StringContent("""{"checkpoint":null,"limit":10}""", System.Text.Encoding.UTF8, "application/json"));

        Assert.AreEqual(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [TestMethod(DisplayName = "D6 D2: registering a local replica in an ASP.NET Core server project fails at registration")]
    public void LocalReplicaRefusedOnServer()
    {
        var services = WebApplication.CreateSlimBuilder().Services;

        var error = Assert.ThrowsExactly<InvalidOperationException>(() => services.AddBitBsyncServices(b => b
            .UseHttp(new Uri("http://localhost/"))
            .UseInMemory()
            .AddCollection<Note>("notes", NoteJsonContext.Default)));

        Assert.Contains("AddServerSyncCollection", error.Message);
    }

    [TestMethod(DisplayName = "D2: AddBitBsyncServices without a server or a storage fails at registration, naming what is missing")]
    public void MissingPiecesFailEarly()
    {
        var noServer = Assert.ThrowsExactly<InvalidOperationException>(() => new ServiceCollection().AddBitBsyncServices(b => b.UseInMemory().AddCollection<Note>("notes", NoteJsonContext.Default)));
        var noStorage = Assert.ThrowsExactly<InvalidOperationException>(() => new ServiceCollection().AddBitBsyncServices(b => b.UseHttp(new Uri("http://localhost/")).AddCollection<Note>("notes", NoteJsonContext.Default)));

        Assert.Contains("UseHttp", noServer.Message);
        Assert.Contains("UseIndexedDb", noStorage.Message);
    }
}
