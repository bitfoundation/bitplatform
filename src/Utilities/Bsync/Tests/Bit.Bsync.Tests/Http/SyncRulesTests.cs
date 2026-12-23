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

    [TestMethod(DisplayName = "C1: a pull authorizes a subscription its also names twice once, and refuses more distinct ones than it authorizes at a pull instead of ignoring some")]
    public async Task PullAlsoIsDedupedAndBounded()
    {
        var authorized = 0;
        var rules = new BsyncRules<Note>().Add("project", static note => note.Body.Split('|')[0].Split(','), (caller, project) =>
        {
            Interlocked.Increment(ref authorized);
            return true;
        });
        var server = new BsyncInMemorySyncServer<Note>(NoteJsonServerOptions(rules));
        var caller = BsyncCallContext.Anonymous;
        var p1 = new BsyncSubscription("project", "p1");
        BsyncPullRequest Pull(params BsyncSubscription[] also) => new(BsyncCheckpoint.Start, 10) { Features = [BsyncFeatures.Removals], Subscription = p1, Also = also };

        await server.PullAsync(caller, Pull([.. Enumerable.Repeat(new BsyncSubscription("project", "p2"), 1000), p1, p1]));
        var once = authorized;
        await server.PullAsync(caller, Pull([.. Enumerable.Range(0, BsyncRules<Note>.MaxAlso).Select(i => new BsyncSubscription("project", $"q{i}"))]));
        authorized = 0;
        var refused = await Assert.ThrowsExactlyAsync<BsyncProtocolException>(() => server.PullAsync(caller, Pull([.. Enumerable.Range(0, BsyncRules<Note>.MaxAlso + 1).Select(i => new BsyncSubscription("project", $"q{i}"))])));

        Assert.AreEqual(2, once); // p1 for the subscription itself, p2 once
        Assert.AreEqual(0, authorized, "Nothing is authorized for a refused pull.");
        Assert.Contains("256", refused.Message, StringComparison.Ordinal);
    }

    [TestMethod(DisplayName = "C1: a page stream's pull request names its distinct subscriptions; one naming more than the stream may still authorize names none")]
    public void PageStreamSubscriptionsAreDedupedAndBounded()
    {
        static System.Text.Json.JsonElement Request(int distinct, int repeats) => System.Text.Json.JsonDocument.Parse(
            "{\"checkpoint\":null,\"limit\":10,\"subscription\":{\"rule\":\"project\",\"parameter\":\"p1\"},\"also\":["
            + string.Join(",", Enumerable.Range(0, repeats).SelectMany(_ => Enumerable.Range(0, distinct)).Select(i => $"{{\"rule\":\"project\",\"parameter\":\"q{i}\"}}"))
            + "]}").RootElement;

        Assert.HasCount(4, BsyncHintSubscriptions.FromPullRequest(Request(3, 500))!);
        Assert.HasCount(64, BsyncHintSubscriptions.FromPullRequest(Request(63, 2))!);
        Assert.IsNull(BsyncHintSubscriptions.FromPullRequest(Request(64, 1)));
        Assert.IsNull(BsyncHintSubscriptions.FromPullRequest(Request(3, 1), budget: 3));
    }

    private static BsyncInMemorySyncServerOptions<Note> NoteJsonServerOptions(BsyncRules<Note> rules) => new()
    {
        Cloner = BsyncDocumentCloner.Json(NoteJsonContext.Default.Note),
        Fingerprint = BsyncDocumentCloner.JsonFingerprint(NoteJsonContext.Default.Note),
        Rules = rules,
    };
}
