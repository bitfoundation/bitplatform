using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

[TestClass]
public sealed class MultipartRouteTests
{
    [TestMethod]
    public async Task AuthenticatedControlProtocolUsesCurrentScopeAndExplicitUnsupportedNegotiation()
    {
        var builder = WebApplication.CreateSlimBuilder(); builder.WebHost.UseTestServer(); builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
        builder.Services.AddAuthorization();
        await using var app = builder.Build(); app.UseAuthentication(); app.UseAuthorization();
        var provider = new Provider(); var calls = 0;
        app.MapBitBsyncMultipartUploads((http, _) =>
        {
            calls++; Assert.AreEqual("alice", http.User.Identity!.Name);
            return Task.FromResult<IBsyncMultipartUploadProtocol?>(http.User.FindFirst("tenant")?.Value == "supported" ? provider : null);
        });
        await app.StartAsync();
        using var client = app.GetTestClient();
        var protocol = new BsyncHttpMultipartUploadProtocol(client, new("http://localhost/sync/multipart/"));
        var id = Guid.NewGuid().ToString("N"); var hash = new string('a', 64);
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await Assert.ThrowsExactlyAsync<HttpRequestException>(() => protocol.StartAsync(id, hash, 7, default))).StatusCode);
        Assert.AreEqual(0, calls);
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "alice");
        Assert.IsNull(await protocol.StartAsync(id, hash, 7, default));
        client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "supported");
        Assert.AreEqual(7, (await protocol.StartAsync(id, hash, 7, default))!.Size);
        var ticket = await protocol.AuthorizePartAsync(id, hash, 1, default); Assert.AreEqual(7, ticket.Length);
        Assert.IsTrue((await protocol.CompleteAsync(id, hash, default)).VerifiedComplete);
        await protocol.AbortAsync(id, hash, default); Assert.IsTrue(provider.Aborted);
        Assert.AreEqual(5, calls);

        // A12: a request without Bsync-Protocol (a simple cross-site POST could be one) or with another version never
        // reaches the provider.
        using var response = await client.PostAsync($"sync/multipart/{hash}/start/{id}?size=7", null);
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(BsyncErrorCodes.InvalidRequest, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.IsTrue(response.Headers.CacheControl!.NoStore);
        using var other = new HttpRequestMessage(HttpMethod.Post, $"sync/multipart/{hash}/{id}/abort");
        other.Headers.Add("Bsync-Protocol", "2");
        using var upgrade = await client.SendAsync(other);
        Assert.AreEqual(HttpStatusCode.BadRequest, upgrade.StatusCode);
        Assert.Contains(BsyncErrorCodes.UpgradeRequired, await upgrade.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.AreEqual(5, calls);

        // An operation or session the provider no longer holds is 410 Gone on every route, so the client starts over.
        provider.Collected = true;
        Assert.AreEqual(HttpStatusCode.Gone, (await Assert.ThrowsExactlyAsync<HttpRequestException>(() => protocol.StartAsync(id, hash, 7, default))).StatusCode);
        Assert.AreEqual(HttpStatusCode.Gone, (await Assert.ThrowsExactlyAsync<HttpRequestException>(() => protocol.AuthorizePartAsync(id, hash, 1, default))).StatusCode);
        Assert.AreEqual(HttpStatusCode.Gone, (await Assert.ThrowsExactlyAsync<HttpRequestException>(() => protocol.CompleteAsync(id, hash, default))).StatusCode);
        Assert.AreEqual(HttpStatusCode.Gone, (await Assert.ThrowsExactlyAsync<HttpRequestException>(() => protocol.AbortAsync(id, hash, default))).StatusCode);
    }
    private sealed class Provider : IBsyncMultipartUploadProtocol
    {
        public Uri Endpoint => new("https://authority.test/multipart/");
        public bool Aborted, Collected;
        private void Check() { if (Collected) throw new KeyNotFoundException("Swept multipart session."); }
        public Task<BsyncMultipartUploadSession?> StartAsync(string operationId, string sha256, long size, CancellationToken cancellationToken) { Check(); return Task.FromResult<BsyncMultipartUploadSession?>(new(1, operationId, sha256, size, 5242880, [], false)); }
        public Task<BsyncMultipartPartTicket> AuthorizePartAsync(string sessionId, string sha256, int number, CancellationToken cancellationToken) { Check(); return Task.FromResult(new BsyncMultipartPartTicket(new("https://object.test/part?signature=secret"), number, 0, 7)); }
        public Task<BsyncMultipartUploadSession> CompleteAsync(string sessionId, string sha256, CancellationToken cancellationToken) { Check(); return Task.FromResult(new BsyncMultipartUploadSession(1, sessionId, sha256, 7, 5242880, [], true)); }
        public Task AbortAsync(string sessionId, string sha256, CancellationToken cancellationToken) { Check(); Aborted = true; return Task.CompletedTask; }
    }
}
