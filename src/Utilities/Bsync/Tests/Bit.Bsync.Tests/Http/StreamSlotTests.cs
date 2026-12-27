using System.Net;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>
/// P3 A6: a hint, multiplexed hint or page stream takes one of its caller's MaxStreamsPerCaller slots, gives it back
/// however it ends, and callers that cannot be told apart by user never share one budget.
/// </summary>
[TestClass]
public sealed class StreamSlotTests
{
    /// <summary>An authority whose hint principal the test can make throw, as application code may.</summary>
    private sealed class Faulty(IBsyncAuthority<Note> inner) : IBsyncAuthority<Note>, IBsyncCommitNotifier
    {
        public volatile bool Throw;

        /// <summary>Runs once, right before the next response starts: the client has seen nothing of it yet.</summary>
        public Func<Task>? Answering;

        public event Action<BsyncAuthorityCommit>? Committed
        {
            add { }
            remove { }
        }

        public BsyncAuthorityLimits Limits => inner.Limits;

        public string? HintPrincipal(BsyncCallContext caller) =>
            Throw ? throw new InvalidOperationException("The membership lookup failed.") : caller.Principal.Identity?.Name;

        public Task<BsyncPullResult<Note>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default) =>
            inner.PullAsync(context, request, cancellationToken);

        public Task<BsyncPushResult<Note>> PushAsync(BsyncCallContext context, BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) =>
            inner.PushAsync(context, request, cancellationToken);
    }

    private static async Task<(WebApplication App, Faulty Authority)> StartAsync(int maxStreams)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        var app = builder.Build();
        var authority = new Faulty(InMemorySyncServerRef.Create().Server);
        app.Use((http, next) =>
        {
            http.Response.OnStarting(() => Interlocked.Exchange(ref authority.Answering, null)?.Invoke() ?? Task.CompletedTask);
            return next(http);
        });

        // X-Principal names the caller; X-Unnamed signs in a principal that names no user.
        app.Use((http, next) =>
        {
            if (http.Request.Headers["X-Principal"].ToString() is { Length: > 0 } name)
            {
                http.User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity([new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, name)], "test"));
            }
            else if (http.Request.Headers.ContainsKey("X-Unnamed"))
            {
                http.User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity([new System.Security.Claims.Claim("role", "member")], "test"));
            }

            return next(http);
        });
        app.MapBitBsyncCollections(new BsyncEndpointOptions
        {
            SupportedSchemas = new HashSet<string>([SyncTestHost.SchemaId], StringComparer.Ordinal),
            ResolveScope = _ => "team",
            AllowAnonymous = true,
            MaxStreamsPerCaller = maxStreams,
        }, group => group.Add("notes", authority, SyncTestHost.Json));
        await app.StartAsync();
        return (app, authority);
    }

    /// <summary>Opens a stream of <paramref name="route"/> and returns the response once its headers arrived.</summary>
    private static Task<HttpResponseMessage> OpenAsync(WebApplication app, string route, Action<HttpRequestMessage>? caller = null)
    {
        var request = route switch
        {
            "hints" => new HttpRequestMessage(HttpMethod.Get, "sync/collections/notes/hints"),
            "multiplexed" => new HttpRequestMessage(HttpMethod.Get, "sync/hints?collections=notes"),
            _ => new HttpRequestMessage(HttpMethod.Post, "sync/stream")
            {
                Content = new StringContent("{\"collections\":{\"notes\":{\"checkpoint\":null,\"limit\":10}}}", System.Text.Encoding.UTF8, "application/json"),
            },
        };
        request.Headers.Add("Bsync-Protocol", "1");
        request.Headers.Add("Bsync-Schema", SyncTestHost.SchemaId);
        request.Headers.Add("X-Principal", "alice");
        caller?.Invoke(request);
        return app.GetTestServer().CreateClient().SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
    }

    [TestMethod(DisplayName = "P3 A6: a stream whose setup fails in application code answers 503 unavailable and gives its slot back")]
    [DataRow("hints")]
    [DataRow("multiplexed")]
    [DataRow("stream")]
    public async Task FailedSetupGivesTheSlotBack(string route)
    {
        var (app, authority) = await StartAsync(maxStreams: 1);
        await using var _ = app;

        // Reopens while the refusal is about to go out: a client may retry as soon as it sees the 503, so the slot must
        // be free by then, not only once the failed request has ended on the server.
        HttpStatusCode? reopened = null;
        authority.Answering = async () =>
        {
            authority.Throw = false;
            using var response = await OpenAsync(app, route);
            reopened = response.StatusCode;
        };
        authority.Throw = true;
        HttpStatusCode? failed;
        try
        {
            using var response = await OpenAsync(app, route);
            failed = response.StatusCode;
        }
        catch (Exception)
        {
            failed = null; // the exception reached the host
        }

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, failed);
        Assert.AreEqual(HttpStatusCode.OK, reopened, "The failed stream's slot was not given back.");
    }

    [TestMethod(DisplayName = "P3 A6: callers that name no user and have no remote address do not share one budget of streams")]
    [DataRow("unnamed")]
    [DataRow("anonymous")]
    public async Task CallersWithoutIdentityDoNotShareABudget(string caller)
    {
        var (app, _) = await StartAsync(maxStreams: 1);
        await using var __ = app;
        void Unidentified(HttpRequestMessage request)
        {
            request.Headers.Remove("X-Principal");
            if (caller == "unnamed")
            {
                request.Headers.Add("X-Unnamed", "1");
            }
        }

        using var first = await OpenAsync(app, "hints", Unidentified);
        using var second = await OpenAsync(app, "hints", Unidentified);

        Assert.AreEqual((HttpStatusCode.OK, HttpStatusCode.OK), (first.StatusCode, second.StatusCode));
    }

    [TestMethod(DisplayName = "C2: a page stream keeps no collection request above its size limit; that collection gets hints instead of pages")]
    public async Task OversizedStreamRequestGetsHints()
    {
        var (app, _) = await StartAsync(maxStreams: 4);
        await using var __ = app;
        async Task<string?> FirstEventAsync(string notes)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "sync/stream")
            {
                Content = new StringContent($"{{\"collections\":{{\"notes\":{notes}}}}}", System.Text.Encoding.UTF8, "application/json"),
            };
            request.Headers.Add("Bsync-Protocol", "1");
            request.Headers.Add("Bsync-Schema", SyncTestHost.SchemaId);
            request.Headers.Add("X-Principal", "alice");
            using var response = await app.GetTestServer().CreateClient().SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();
            using var reader = new StreamReader(await response.Content.ReadAsStreamAsync());
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (await reader.ReadLineAsync(deadline.Token) is { } line)
            {
                if (line.StartsWith("event: ", StringComparison.Ordinal))
                {
                    return line["event: ".Length..];
                }
            }

            return null;
        }

        var small = await FirstEventAsync("{\"checkpoint\":null,\"limit\":10}");
        var large = await FirstEventAsync($"{{\"checkpoint\":null,\"limit\":10,\"replica\":\"{new string('r', BsyncEndpoints.MaxStreamRequestBytes)}\"}}");

        Assert.AreEqual(("page", "hint"), (small, large));
    }
}
