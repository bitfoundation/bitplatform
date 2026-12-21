using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Bit.Bsync.Tests.Http;

/// <summary>An in-memory ASP.NET Core server exposing one collection through the real endpoints.</summary>
public sealed class SyncTestHost : IAsyncDisposable
{
    public const string SchemaId = "notes-v1";

    private readonly WebApplication _app;

    private SyncTestHost(WebApplication app) => _app = app;

    public static BsyncJsonTypes<Note> Json { get; } = BsyncJsonTypes<Note>.From(NoteJsonContext.Default);

    /// <summary>Starts a host. With <paramref name="requireAuthentication"/>, the scope is the caller's tenant claim.</summary>
    public static async Task<SyncTestHost> StartAsync(
        IBsyncAuthority<Note> authority,
        bool requireAuthentication = false,
        long maxRequestBodyBytes = 4 * 1024 * 1024,
        IReadOnlyCollection<string>? supportedSchemas = null,
        ILoggerProvider? logs = null,
        IBsyncReplicaAudit? replicaAudit = null,
        TimeProvider? time = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        if (logs is not null)
        {
            builder.Logging.AddProvider(logs);
        }
        builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
        builder.Services.AddAuthorization();
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();

        var group = app.MapBitBsyncCollection("notes", authority, Json, new BsyncEndpointOptions
        {
            SupportedSchemas = new HashSet<string>(supportedSchemas ?? [SchemaId], StringComparer.Ordinal),
            ResolveScope = requireAuthentication ? http => http.User.FindFirst("tenant")?.Value : BsyncEndpointOptions.SharedScope(),
            AllowAnonymous = !requireAuthentication,
            MaxRequestBodyBytes = maxRequestBodyBytes,
            ReplicaAudit = replicaAudit,
            TimeProvider = time ?? TimeProvider.System,
        });
        if (requireAuthentication)
        {
            group.RequireAuthorization();
        }

        await app.StartAsync();
        return new SyncTestHost(app);
    }

    /// <summary>An HTTP client authenticated as <paramref name="user"/> in <paramref name="tenant"/> (anonymous when null).</summary>
    public HttpClient Client(string? user = null, string? tenant = null)
    {
        var client = _app.GetTestServer().CreateClient();
        if (user is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, user);
        }

        if (tenant is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, tenant);
        }

        return client;
    }

    /// <summary>The server's base address, for a client built over <see cref="Handler"/>.</summary>
    public Uri BaseAddress => _app.GetTestServer().BaseAddress;

    /// <summary>A handler that reaches the server, to put under an application's own handlers.</summary>
    public HttpMessageHandler Handler() => _app.GetTestServer().CreateHandler();

    public BsyncHttpSyncTransport<Note> Transport(string? user = null, string? tenant = null, TimeSpan? timeout = null, string schemaId = SchemaId) =>
        new(Client(user, tenant), new BsyncHttpSyncTransportOptions { Collection = "notes", SchemaId = schemaId, RequestTimeout = timeout ?? TimeSpan.FromSeconds(30) }, Json);

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();
}
