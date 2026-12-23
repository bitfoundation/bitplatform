using System.Security.Claims;
using Bit.Bsync.Tests.Conformance;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>The authority contract observed through the real HTTP endpoints and client.</summary>
[TestClass]
public sealed class HttpAuthorityConformanceTests : AuthorityConformanceTests
{
    protected override IBsyncAuthorityConformanceDriver Driver { get; } = new BsyncHttpAuthorityDriver(new BsyncInMemoryAuthorityDriver(), TestServerHost.StartAsync);

    [TestMethod]
    [DynamicData(nameof(CaseNames))]
    public Task Conformance(string name) => RunAsync(name);

    /// <summary>Serves one authority with the real endpoints; the caller's scope travels as an authenticated claim.</summary>
    private sealed class TestServerHost(WebApplication app) : BsyncHttpConformanceServer
    {
        public static async Task<BsyncHttpConformanceServer> StartAsync(IBsyncAuthority<BsyncConformanceDocument> authority, CancellationToken cancellationToken)
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.WebHost.UseTestServer();
            builder.Logging.ClearProviders();
            builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
            builder.Services.AddAuthorization();
            var app = builder.Build();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapBitBsyncCollection(BsyncHttpAuthorityDriver.Collection, authority, BsyncHttpAuthorityDriver.Json, new BsyncEndpointOptions
            {
                SupportedSchemas = new HashSet<string>([BsyncHttpAuthorityDriver.SchemaId], StringComparer.Ordinal),
                ResolveScope = http => http.User.FindFirst("tenant")?.Value,
            }).RequireAuthorization();
            await app.StartAsync(cancellationToken);
            return new TestServerHost(app);
        }

        public override HttpClient CreateClient(BsyncCallContext caller)
        {
            var client = app.GetTestServer().CreateClient();
            // Escaped, so the ordinal identifier cases keep their trailing spaces.
            client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, Uri.EscapeDataString(caller.Principal.FindFirst(ClaimTypes.Name)?.Value ?? "anonymous"));
            client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, Uri.EscapeDataString(caller.Scope));
            client.DefaultRequestHeaders.Add(TestAuthHandler.ProjectsHeader, string.Join(',', caller.Principal.FindAll("project").Select(c => c.Value)));
            return client;
        }

        public override async ValueTask DisposeAsync() => await app.DisposeAsync();
    }
}
