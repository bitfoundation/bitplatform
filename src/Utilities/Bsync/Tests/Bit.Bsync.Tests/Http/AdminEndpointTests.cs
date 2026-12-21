using System.Net;
using System.Text.Json;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>O2: the operator API shows each collection's feeds per scope and lists replicas that stopped syncing.</summary>
[TestClass]
public sealed class AdminEndpointTests
{
    [TestMethod(DisplayName = "O2: the admin API reports feed heads, horizons and kept receipts per scope, lists quiet replicas, and refuses anonymous callers")]
    public async Task AdminApi()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
        builder.Services.AddAuthorization(options => options.AddPolicy("operators", policy => policy.RequireClaim("tenant", "ops")));
        builder.Services.AddBitBsyncServerServices(bsync => bsync.UseInMemory().AddCollection<Note>("notes", NoteJsonContext.Default, configure: notes => notes with
        {
            Validator = (_, operation, _) => operation.Document.Title == "bad" ? "refused" : null,
        }));
        var audit = new BsyncInMemorySyncReplicaAudit();
        await audit.RecordAsync(new BsyncReplicaAcknowledgement("tablet", "alice", "notes", "team-1", "c1", DateTimeOffset.UtcNow.AddDays(-30)));
        await audit.RecordAsync(new BsyncReplicaAcknowledgement("phone", "bob", "notes", "team-1", "c2", DateTimeOffset.UtcNow));
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapBitBsync(http => http.User.FindFirst("tenant")?.Value);
        app.MapBitBsyncAdmin(audit).RequireAuthorization("operators");
        await app.StartAsync();

        var authority = app.Services.GetRequiredService<IBsyncAuthority<Note>>();
        var stamp = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n");
        foreach (var (scope, id, title) in new[] { ("team-1", "a", "good"), ("team-1", "b", "bad"), ("team-2", "c", "good") })
        {
            await authority.PushAsync(new BsyncCallContext(new(), scope), new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("op-" + id, id, null, new Note { Id = id, Title = title, UpdatedAt = stamp })]));
        }

        var operator_ = app.GetTestServer().CreateClient();
        operator_.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "operator");
        operator_.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "ops");
        using var collections = JsonDocument.Parse(await operator_.GetStringAsync("sync/admin/collections"));
        var quiet = JsonDocument.Parse(await operator_.GetStringAsync($"sync/admin/replicas?quietSince={Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(-7).ToString("O"))}"));
        var anonymous = await app.GetTestServer().CreateClient().GetAsync("sync/admin/collections");
        var tenantUser = app.GetTestServer().CreateClient();
        tenantUser.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "alice");
        tenantUser.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "team-1");
        var refused = await tenantUser.GetAsync("sync/admin/collections");

        var notes = collections.RootElement.EnumerateArray().Single();
        Assert.AreEqual("notes", notes.GetProperty("name").GetString());
        var feeds = notes.GetProperty("feeds").EnumerateArray().ToDictionary(f => f.GetProperty("scope").GetString()!);
        Assert.AreEqual((1L, 1L), (feeds["team-1"].GetProperty("accepted").GetInt64(), feeds["team-1"].GetProperty("rejections").GetInt64()));
        Assert.AreEqual(1L, feeds["team-2"].GetProperty("head").GetInt64());
        Assert.AreSequenceEqual(["tablet"], quiet.RootElement.EnumerateArray().Select(a => a.GetProperty("replica").GetString()));
        Assert.AreEqual(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode);
    }

    [TestMethod(DisplayName = "O2: the admin API mapped without an operator policy refuses every signed-in caller")]
    [DataRow(false)]
    [DataRow(true)]
    public async Task AdminApiFailsClosed(bool requireAuthenticatedOnly)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
        builder.Services.AddAuthorization();
        builder.Services.AddBitBsyncServerServices(bsync => bsync.UseInMemory().AddCollection<Note>("notes", NoteJsonContext.Default));
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        var admin = app.MapBitBsyncAdmin();
        if (requireAuthenticatedOnly)
        {
            admin.RequireAuthorization(); // signed in is not an operator
        }

        await app.StartAsync();
        var client = app.GetTestServer().CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "alice");
        client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "team-1");

        using var collections = await client.GetAsync("sync/admin/collections");
        using var epoch = await client.PostAsync("sync/admin/epoch", new StringContent("{\"versionFloor\":5}", System.Text.Encoding.UTF8, "application/json"));

        Assert.AreEqual(HttpStatusCode.Forbidden, collections.StatusCode);
        Assert.Contains("RequireAuthorization", await collections.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.AreEqual(HttpStatusCode.Forbidden, epoch.StatusCode);
    }

    [TestMethod(DisplayName = "O2: the admin API mapped in a group that allows anonymous callers refuses every caller, though it names an operator policy")]
    [DataRow("alice", "team-1")]
    [DataRow("operator", "ops")]
    public async Task AdminApiUnderAllowAnonymousFailsClosed(string user, string tenant)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
        builder.Services.AddAuthorization(options => options.AddPolicy("operators", policy => policy.RequireClaim("tenant", "ops")));
        builder.Services.AddBitBsyncServerServices(bsync => bsync.UseInMemory().AddCollection<Note>("notes", NoteJsonContext.Default));
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        var open = app.MapGroup("").AllowAnonymous(); // e.g. a public area the operator API was put in by mistake
        open.MapBitBsyncAdmin().RequireAuthorization("operators");
        await app.StartAsync();
        var client = app.GetTestServer().CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, user);
        client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, tenant);

        using var collections = await client.GetAsync("sync/admin/collections");
        using var epoch = await client.PostAsync("sync/admin/epoch", new StringContent("{\"versionFloor\":5}", System.Text.Encoding.UTF8, "application/json"));

        Assert.AreEqual(HttpStatusCode.Forbidden, collections.StatusCode);
        Assert.Contains("AllowAnonymous", await collections.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.AreEqual(HttpStatusCode.Forbidden, epoch.StatusCode);
    }

    [TestMethod(DisplayName = "O2: a policy that requires only a signed-in user is not an operator policy")]
    [DataRow("named")]
    [DataRow("object")]
    [DataRow("builder")]
    [DataRow("default-named")]
    public async Task SignedInPolicyIsNotAnOperatorPolicy(string guard)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
        builder.Services.AddAuthorization(options =>
        {
            options.AddPolicy("signed-in", policy => policy.RequireAuthenticatedUser());
            options.AddPolicy("default-named", options.DefaultPolicy);
            options.AddPolicy("operators", policy => policy.RequireAuthenticatedUser().RequireClaim("tenant", "ops"));
        });
        builder.Services.AddBitBsyncServerServices(bsync => bsync.UseInMemory().AddCollection<Note>("notes", NoteJsonContext.Default));
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        var admin = app.MapBitBsyncAdmin(prefix: "sync/admin");
        _ = guard switch
        {
            "named" => admin.RequireAuthorization("signed-in"),
            "object" => admin.RequireAuthorization(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build()),
            "builder" => admin.RequireAuthorization(policy => policy.RequireAuthenticatedUser()),
            _ => admin.RequireAuthorization("default-named"),
        };
        var operators = app.MapBitBsyncAdmin(prefix: "sync/operators").RequireAuthorization("signed-in", "operators");
        await app.StartAsync();

        var user = app.GetTestServer().CreateClient();
        user.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "alice");
        user.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "team-1");
        var operator_ = app.GetTestServer().CreateClient();
        operator_.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "operator");
        operator_.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "ops");

        using var signedIn = await user.GetAsync("sync/admin/collections");
        using var guarded = await operator_.GetAsync("sync/operators/collections");

        Assert.AreEqual(HttpStatusCode.Forbidden, signedIn.StatusCode);
        Assert.Contains("RequireAuthorization", await signedIn.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.AreEqual(HttpStatusCode.OK, guarded.StatusCode); // the same "signed-in" policy combined with a claim requirement
    }

    [TestMethod(DisplayName = "O2 protocol 6.1: starting a new epoch needs an explicit version floor; a body without one is refused")]
    [DataRow("{}")]
    [DataRow("{\"versionFloor\":null}")]
    [DataRow("{\"versionFloor\":-1}")]
    public async Task EpochNeedsAnExplicitFloor(string body)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
        builder.Services.AddAuthorization(options => options.AddPolicy("operators", policy => policy.RequireClaim("tenant", "ops")));
        builder.Services.AddBitBsyncServerServices(bsync => bsync.UseInMemory().AddCollection<Note>("notes", NoteJsonContext.Default));
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapBitBsyncAdmin().RequireAuthorization("operators");
        await app.StartAsync();
        var client = app.GetTestServer().CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "operator");
        client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "ops");

        using var epoch = await client.PostAsync("sync/admin/epoch", new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        Assert.AreEqual(HttpStatusCode.BadRequest, epoch.StatusCode);
        Assert.AreEqual(0L, JsonSerializer.Deserialize("{\"versionFloor\":0}", BsyncAdminJson.Default.BsyncAdminEpochRequest)!.VersionFloor); // an explicit 0 is a choice
    }
}
