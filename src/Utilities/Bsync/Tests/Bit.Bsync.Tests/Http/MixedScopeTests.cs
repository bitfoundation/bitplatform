using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>
/// Port plan O7: one application maps a user-scoped group (personal notes) and a tenant-scoped group (shared documents)
/// with their own scope resolvers and route prefixes; a client registers each collection under its group's prefix.
/// </summary>
[TestClass]
public sealed class MixedScopeTests
{
    [TestMethod(DisplayName = "O7: user-scoped and tenant-scoped collections coexist; each scope sees only its own documents")]
    public async Task UserAndTenantScopesCoexist()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddBitBsyncServerServices(bsync => bsync
            .UseInMemory()
            .AddCollection<Note>("notes", NoteJsonContext.Default)
            .AddCollection<BsyncConformanceDocument>("shared", BsyncConformanceJsonContext.Default));
        await using var server = builder.Build();
        // The caller's identity comes from headers here; an application reads its claims (user id, tenant id).
        server.MapBitBsyncCollections(
            new BsyncEndpointOptions { SupportedSchemas = new HashSet<string> { "notes-v1" }, ResolveScope = http => "user:" + Header(http, "x-user"), AllowAnonymous = true },
            group => group.Add<Note>("notes"),
            "sync/user");
        server.MapBitBsyncCollections(
            new BsyncEndpointOptions { SupportedSchemas = new HashSet<string> { "shared-v1" }, ResolveScope = http => "tenant:" + Header(http, "x-tenant"), AllowAnonymous = true },
            group => group.Add<BsyncConformanceDocument>("shared"),
            "sync/tenant");
        await server.StartAsync();

        await using var alice = Client(server, "alice", "t1");
        await using var bob = Client(server, "bob", "t1");
        await using var carol = Client(server, "carol", "t2");
        await alice.GetRequiredService<IBsyncCollection<Note>>().SaveAsync(new Note { Id = "n-alice", Title = "alice's own" });
        await alice.GetRequiredService<IBsyncCollection<BsyncConformanceDocument>>().SaveAsync(new BsyncConformanceDocument { Id = "s-t1", Title = "team one" });
        await carol.GetRequiredService<IBsyncCollection<BsyncConformanceDocument>>().SaveAsync(new BsyncConformanceDocument { Id = "s-t2", Title = "team two" });
        await DrainAsync(alice, carol);

        var notes = (IBsyncDocumentReader<Note>)server.Services.GetRequiredService<IBsyncAuthority<Note>>();
        var shared = (IBsyncDocumentReader<BsyncConformanceDocument>)server.Services.GetRequiredService<IBsyncAuthority<BsyncConformanceDocument>>();
        Assert.AreEqual("alice's own", (await notes.GetAsync(Context("user:alice"), "n-alice"))!.Document.Title);
        Assert.IsNull(await notes.GetAsync(Context("user:bob"), "n-alice"));
        Assert.AreEqual("team one", (await shared.GetAsync(Context("tenant:t1"), "s-t1"))!.Document.Title);
        Assert.IsNull(await shared.GetAsync(Context("tenant:t1"), "s-t2"));
        Assert.AreEqual("team two", (await shared.GetAsync(Context("tenant:t2"), "s-t2"))!.Document.Title);

        // Bob pulls his tenant's shared documents and none of Alice's notes.
        await bob.GetRequiredService<BsyncSession<BsyncConformanceDocument>>().SyncAsync("default", BsyncGoal.Complete, TimeSpan.FromSeconds(15));
        await bob.GetRequiredService<BsyncSession<Note>>().SyncAsync("default", BsyncGoal.Complete, TimeSpan.FromSeconds(15));
        Assert.AreEqual("team one", (await bob.GetRequiredService<IBsyncCollection<BsyncConformanceDocument>>().GetAsync("s-t1"))?.Title);
        Assert.IsNull(await bob.GetRequiredService<IBsyncCollection<BsyncConformanceDocument>>().GetAsync("s-t2"));
        Assert.IsNull(await bob.GetRequiredService<IBsyncCollection<Note>>().GetAsync("n-alice"));
    }

    private static string? Header(HttpContext http, string name) =>
        http.Request.Headers.TryGetValue(name, out var value) && value.Count == 1 ? value[0] : null;

    private static BsyncCallContext Context(string scope) => new(new(), scope);

    private static ServiceProvider Client(WebApplication server, string user, string tenant)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBitBsyncServices(bsync => bsync
            .UseHttp(server.GetTestServer().BaseAddress, _ =>
            {
                var http = server.GetTestServer().CreateClient();
                http.DefaultRequestHeaders.Add("x-user", user);
                http.DefaultRequestHeaders.Add("x-tenant", tenant);
                return http;
            })
            .UseInMemory()
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: o => o with { Interval = TimeSpan.FromHours(1) }, routePrefix: "sync/user")
            .AddCollection<BsyncConformanceDocument>("shared", BsyncConformanceJsonContext.Default, configure: o => o with { Interval = TimeSpan.FromHours(1) }, routePrefix: "sync/tenant"));
        return services.BuildServiceProvider();
    }

    private static async Task DrainAsync(params ServiceProvider[] clients)
    {
        foreach (var client in clients)
        {
            await client.GetRequiredService<BsyncSession<Note>>().SyncAsync("default", BsyncGoal.Complete, TimeSpan.FromSeconds(15));
            await client.GetRequiredService<BsyncSession<BsyncConformanceDocument>>().SyncAsync("default", BsyncGoal.Complete, TimeSpan.FromSeconds(15));
        }
    }
}
