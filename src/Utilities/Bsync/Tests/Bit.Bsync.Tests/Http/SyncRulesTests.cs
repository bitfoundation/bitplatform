using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>C1: a client subscribes to server-defined rules on demand, and unsubscribing evicts what no other subscription holds.</summary>
[TestClass]
public sealed class SyncRulesTests
{
    // Notes encode "projects|owner" in the body: rule "project" (authorized by project claims) and rule "mine" (the caller).
    private static readonly BsyncRules<Note> Rules = new BsyncRules<Note>()
        .Add("project", static note => note.Body.Split('|')[0].Split(',', StringSplitOptions.RemoveEmptyEntries), static (caller, project) => caller.Principal.HasClaim("project", project))
        .AddForCaller("mine", static note => note.Body.Split('|') is [_, var owner] && owner.Length > 0 ? owner : null, static caller => caller.Principal.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value);

    private static Note Note(string id, string body) =>
        new() { Id = id, Title = id, Body = body, UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "server") };

    private static async Task WaitUntil(Func<Task<bool>> condition, string what)
    {
        for (var attempt = 0; attempt < 300; attempt++)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.Fail($"Timed out waiting for: {what}");
    }

    [TestMethod(DisplayName = "C1: subscriptions download their documents on demand; unsubscribing evicts only what no other subscription holds")]
    public async Task SubscribeAndEvict()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
        builder.Services.AddAuthorization();
        builder.Services.AddBitBsyncServerServices(bsync => bsync.UseInMemory().AddCollection<Note>("notes", NoteJsonContext.Default, configure: notes => notes with { Rules = Rules }));
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapBitBsync(http => http.User.FindFirst("tenant")?.Value);
        await app.StartAsync();

        var authority = app.Services.GetRequiredService<IBsyncAuthority<Note>>();
        var admin = new BsyncCallContext(new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
            [new("project", "p1"), new("project", "p2"), new("project", "p3")], "test")), "team");
        var seeded = await authority.PushAsync(admin, new BsyncPushRequest<Note>(
            [.. new[] { ("plan", "p1|alice"), ("spec", "p1|bob"), ("todo", "p2|alice"), ("secret", "p3|bob") }
                .Select(n => new BsyncPushOperation<Note>("seed-" + n.Item1, n.Item1, null, Note(n.Item1, n.Item2)))]));
        AssertEx.All(seeded.Outcomes, o => Assert.AreEqual(BsyncPushOutcomeKind.Accepted, o.Kind));

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBitBsyncServices(bsync => bsync
            .UseHttp(app.GetTestServer().BaseAddress, _ =>
            {
                var client = app.GetTestServer().CreateClient();
                client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "alice");
                client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "team");
                client.DefaultRequestHeaders.Add(TestAuthHandler.ProjectsHeader, "p1,p2");
                return client;
            })
            .UseInMemory()
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: options => options with { Interval = TimeSpan.FromHours(1) }));
        await using var provider = services.BuildServiceProvider();
        var notes = provider.GetRequiredService<IBsyncCollection<Note>>();
        var subscriptions = provider.GetRequiredService<BsyncSubscriptions<Note>>();
        async Task<string[]> Local() => [.. (await notes.QueryAsync()).Select(n => n.Id).Order(StringComparer.Ordinal)];

        Assert.IsEmpty(await Local()); // nothing is replicated before subscribing
        subscriptions.Subscribe("project", "p1");
        subscriptions.Subscribe("mine");
        await WaitUntil(async () => (await Local()).SequenceEqual(["plan", "spec", "todo"]), "p1 and alice's notes");

        subscriptions.Unsubscribe("project", "p1");
        await WaitUntil(async () => (await Local()).SequenceEqual(["plan", "todo"]), "spec evicted, plan kept by 'mine'");

        subscriptions.Subscribe("project", "p3"); // not alice's project: refused, and the other subscriptions keep syncing
        await WaitUntil(() => Task.FromResult(subscriptions.Refused.Contains(new BsyncSubscription("project", "p3"))), "p3 refused");
        await authority.PushAsync(admin, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("seed-later", "later", null, Note("later", "p2|alice"))]));
        provider.GetRequiredService<BsyncSession<Note>>().RequestSync();
        await WaitUntil(async () => (await Local()).SequenceEqual(["later", "plan", "todo"]), "a later note of 'mine'");
        Assert.AreSequenceEqual([new BsyncSubscription("mine")], subscriptions.Current);
    }
}
