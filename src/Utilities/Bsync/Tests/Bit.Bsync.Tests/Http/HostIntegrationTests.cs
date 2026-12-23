using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>
/// Port plan O9: Bsync inside an application's own HTTP conventions: a versioned route prefix, the application's
/// authorization policy on the route group, the scope taken from the caller's claims, and the application's own HTTP
/// handler chain on the client, which refreshes an expired access token after a 401 and sends the same request again.
/// </summary>
[TestClass]
public sealed class HostIntegrationTests
{
    private const string Prefix = "api/v1/sync";

    [TestMethod(DisplayName = "O9: a versioned prefix, a policy and the client's token-refresh handler work together")]
    public async Task VersionedPrefixPolicyAndRefreshingHandler()
    {
        await using var server = await ServerAsync();
        var tokens = new TokenStore { Current = "expired" };
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBitBsyncServices(bsync => bsync
            .UseHttp(server.GetTestServer().BaseAddress, _ => new HttpClient(new RefreshingHandler(tokens) { InnerHandler = server.GetTestServer().CreateHandler() })
            {
                BaseAddress = server.GetTestServer().BaseAddress,
            })
            .UseInMemory()
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: o => o with { Interval = TimeSpan.FromHours(1) }, routePrefix: Prefix));
        await using var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<IBsyncCollection<Note>>().SaveAsync(new Note { Id = "n1", Title = "pushed after a refresh" });
        var result = await provider.GetRequiredService<BsyncSession<Note>>().SyncAsync("default", BsyncGoal.Complete, TimeSpan.FromSeconds(15));

        Assert.IsTrue(tokens.Refreshes >= 1, "The 401 reached the application's handler, which refreshed the token.");
        Assert.AreEqual(0, provider.GetRequiredService<BsyncSession<Note>>().Status.Pending, result.ToString());
        var reader = (IBsyncDocumentReader<Note>)server.Services.GetRequiredService<IBsyncAuthority<Note>>();
        Assert.AreEqual("pushed after a refresh", (await reader.GetAsync(new BsyncCallContext(new(), "tenant:t1"), "n1"))!.Document.Title);
    }

    [TestMethod(DisplayName = "O9: the group's policy refuses a caller the application does not authorize")]
    public async Task PolicyRefusesUnauthorizedCallers()
    {
        await using var server = await ServerAsync();
        var client = server.GetTestServer().CreateClient();
        client.DefaultRequestHeaders.Add("Bsync-Protocol", "1");
        client.DefaultRequestHeaders.Add("Bsync-Schema", "notes-v1");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "no-feature");

        var response = await client.PostAsync($"{Prefix}/collections/notes/pull", new StringContent("""{"checkpoint":null,"limit":10}""", System.Text.Encoding.UTF8, "application/json"));

        Assert.AreEqual(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static async Task<WebApplication> ServerAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, TestBearer>("Test", null);
        builder.Services.AddAuthorization(options => options.AddPolicy("notes", policy => policy.RequireClaim("feature", "notes")));
        builder.Services.AddBitBsyncServerServices(bsync => bsync.UseInMemory().AddCollection<Note>("notes", NoteJsonContext.Default));
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        // The scope comes from the caller's tenant claim, as an application reads its own claims.
        app.MapBitBsync(http => http.User.FindFirst("tenant")?.Value is { } tenant ? "tenant:" + tenant : null, prefix: Prefix)
            .RequireAuthorization("notes");
        await app.StartAsync();
        return app;
    }

    private sealed class TokenStore
    {
        public required string Current { get; set; }

        public int Refreshes { get; set; }
    }

    /// <summary>An application's handler: attaches the access token, and after a 401 refreshes it and sends again.</summary>
    private sealed class RefreshingHandler(TokenStore tokens) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.Current);
            var response = await base.SendAsync(request, cancellationToken);
            if (response.StatusCode != HttpStatusCode.Unauthorized)
            {
                return response;
            }

            response.Dispose();
            tokens.Current = "valid";
            tokens.Refreshes++;
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.Current);
            return await base.SendAsync(request, cancellationToken);
        }
    }

    /// <summary>Bearer tokens for the test: "valid" is a tenant user with the feature, "no-feature" one without it.</summary>
    private sealed class TestBearer(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var header = Request.Headers.Authorization.ToString();
            Claim[]? claims = header switch
            {
                "Bearer valid" => [new("tenant", "t1"), new("feature", "notes")],
                "Bearer no-feature" => [new("tenant", "t1")],
                _ => null,
            };
            return Task.FromResult(claims is null
                ? AuthenticateResult.NoResult()
                : AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")), "Test")));
        }
    }
}
