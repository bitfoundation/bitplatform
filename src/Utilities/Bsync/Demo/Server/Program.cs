// The host of the demo: a Blazor Web App that prerenders the client's pages and then runs them in the browser on
// WebAssembly (InteractiveWebAssembly). The playground, the conflict lab and the clock explorer run the engine in the
// browser's own memory; the live page keeps a real replica in the browser's IndexedDB and replicates it through the
// sync routes mapped here, to a feed this server keeps with the EF Core authority in a SQLite file. It also serves the
// MCP server at /mcp.

using Bit.Bsync;
using Bit.Bsync.Demo.Client.Models;
using Bit.Bsync.Demo.Server.Components;
using Bit.Bsync.Demo.Server.Controllers;
using Bit.Bsync.Demo.Server.Data;
using Bit.Bsync.Demo.Server.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveWebAssemblyComponents();

// The same registration as the WebAssembly client, so the components get the same services while they are
// prerendered here.
builder.Services.AddDemoServices();

// The live page's feed: a SQLite file in App_Data (the folder a deployment keeps), holding the tables
// modelBuilder.AddBitBsync() adds to the demo's DbContext. Demo:Database overrides the path, which the MCP tests use
// to keep their database out of the source tree.
var databasePath = builder.Configuration["Demo:Database"] is { Length: > 0 } configured
    ? configured
    : Path.Combine(builder.Environment.ContentRootPath, "App_Data", "bsync-demo.db");
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(databasePath))!);
var connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = true }.ToString();

builder.Services.AddDbContextFactory<BsyncDemoDbContext>(options => options.UseSqlite(connectionString));

// The server side of the live page, as an application registers it: the EF Core authority keeps the "notes"
// collection's feed in BsyncDemoDbContext's tables. The demo's data is public - everyone who opens the page shares
// one feed - so a note is kept short; the database is also started over when it grows past a few megabytes.
builder.Services.AddBitBsyncServerServices(bsync => bsync
    .UseEntityFrameworkCore<BsyncDemoDbContext>()
    .AddCollection<LiveNote>(LiveNotesJson.Collection, LiveNotesJson.Default, configure: collection => collection with
    {
        // The text comes from the request: a client may send null, which is invalid rather than a server error.
        Validator = (_, operation, _) => operation.Document.Text is not { } text ? BsyncPushErrorCodes.Invalid
            : text.Length > LiveNote.MaxTextLength ? "text-too-long" : null,
    }));

// The live page is prerendered here, before it runs in the browser: on the server IBsyncCollection<LiveNote> is the
// server-connected collection, which reads and writes the authority in-process. Its shared scope, "default", for
// visitors without a sign-in is the one MapBitBsync's shared scope below gives the browser's replicas.
builder.Services.AddServerSyncCollection<LiveNote>(
    services => services.GetRequiredService<IBsyncAuthority<LiveNote>>(),
    static note => note.Clone(),
    resolveScope: BitBsyncBlazor.SharedScope(),
    allowAnonymous: true);

// The MCP server (Controllers/McpController.cs) and the plain HTTP endpoints that mirror it. A member with nothing in
// it is left out of the JSON, exactly as the MCP transport leaves it out, so the browser view of a tool is the answer
// an agent gets rather than that answer plus a column of nulls.
builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull);

builder.Services.AddMcpServer(options =>
{
    // The name a person sees in their client's server list, and the version they would quote in a bug report - the
    // library's, not this web app's, because the library is what the answers are about.
    options.ServerInfo = new Implementation
    {
        Name = "bit-bsync",
        Title = "Bit.Bsync",
        Version = BsyncServerInstructions.BsyncVersion,
        Description = "Documentation, public API, setup guides and source for Bit.Bsync, local-first document replication for .NET and Blazor: replicas in IndexedDB and SQLite, a server authority in your own database, and IBsyncCollection<T> for the UI.",
        WebsiteUrl = "https://github.com/bitfoundation/bitplatform/tree/develop/src/Utilities/Bsync"
    };

    // Returned from `initialize` and put in front of the model before it has called anything.
    options.ServerInstructions = BsyncServerInstructions.Text;
})
    .WithHttpTransport()
    // A member with nothing in it is left out of a tool's answer: the SDK's default options would write it as null.
    .WithToolsFromAssembly(serializerOptions: new(McpJsonUtilities.DefaultOptions) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull })
    .WithResourcesFromAssembly()
    .WithPromptsFromAssembly()
    // Every key this server takes - a document name, a type name, a host, a source path - comes from a closed set
    // nothing on the wire spells out; completions let a client type ahead into it.
    .WithCompleteHandler((request, cancellationToken) => ValueTask.FromResult(new CompleteResult
    {
        Completion = BsyncCompletions.Complete(request.Params?.Argument?.Name, request.Params?.Argument?.Value)
    }))
    // Additive to the attributed resources, not a replacement for them: a template cannot be listed as something to
    // click, so the documents are enumerated one by one as well.
    .WithListResourcesHandler((request, cancellationToken) => ValueTask.FromResult(new ListResourcesResult
    {
        Resources = [.. McpResources.ListDocuments()]
    }));

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.All;
    options.ForwardedHostHeaderName = "X-Host";
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
    options.ForwardLimit = 1;
});

var app = builder.Build();

// The demo's data is public and may be reset: a database that has grown past its budget is started over (the
// replicas see a new epoch, reset, and push what they still have pending). Then the tables are created from the
// model - this demo has no migrations, because the Bsync tables are the only ones it has; an application creates
// them with its own migrations, and the authority refuses to start without them.
const long maxDatabaseBytes = 32 * 1024 * 1024;
if (File.Exists(databasePath) && new FileInfo(databasePath).Length > maxDatabaseBytes)
{
    SqliteConnection.ClearAllPools();
    foreach (var file in new[] { databasePath, databasePath + "-wal", databasePath + "-shm" })
    {
        File.Delete(file);
    }
}

await using (var db = await app.Services.GetRequiredService<IDbContextFactory<BsyncDemoDbContext>>().CreateDbContextAsync())
{
    await db.Database.EnsureCreatedAsync();
    // Readers never wait for the writer, so the live page's pulls are not held up by another visitor's push.
    await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");
}

if (app.Environment.IsDevelopment() is false)
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

// A deep link to an unknown route matches no Razor component endpoint, so routing answers with an empty 404.
// Re-execute it through the app to get the page the router shows for the same miss during client-side navigation -
// keeping the status code at 404.
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseForwardedHeaders();

app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();

// The sync routes the browser's replicas use (pull, push, the hint stream), under /sync. A demo without sign-in:
// every visitor shares one scope. An application resolves the scope from a user or tenant claim and keeps anonymous
// callers out (allowAnonymous is false by default).
app.MapBitBsync(BsyncEndpointOptions.SharedScope(), allowAnonymous: true);

// Both are literal routes, so they are matched before any component route regardless of order; declaring them first
// says so out loud.
app.MapControllers();
app.MapMcp("/mcp");

app.MapRazorComponents<App>()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Bit.Bsync.Demo.Client._Imports).Assembly);

app.Run();

/// <summary>
/// Named so the MCP tests can host this exact file in-memory. Top-level statements compile to an internal Program,
/// which WebApplicationFactory cannot reach from another assembly on its own.
/// </summary>
public partial class Program;
