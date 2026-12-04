// The host of the demo: a Blazor Web App that prerenders the client's pages and then runs them in the
// browser on WebAssembly (InteractiveWebAssembly), where every replica of every demo is a document in the
// browser's own memory. It also relays the live page's traffic between browser tabs, through the
// Bit.Bcrdt.Server SignalR hub and WebSocket endpoint, and serves the MCP server at /mcp.

using Bit.Bcrdt.Demo.Server.Components;
using Bit.Bcrdt.Demo.Server.Controllers;
using Bit.Bcrdt.Demo.Server.Services;
using Bit.Bcrdt;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.SignalR;
using ModelContextProtocol.Protocol;
using System.Text.Json.Serialization;
using ModelContextProtocol;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveWebAssemblyComponents();

// The same registration as the WebAssembly client, so the components get the same services while
// they are prerendered here.
builder.Services.AddDemoServices();

// The relays the live page's tabs talk through, and a document host behind them: one more replica of
// every live document, always present, so a document outlives every tab that had it open and a tab
// that joins an empty room is handed the document by the server alone. Its store is in memory and
// bounded - this server is public, and anyone can make a room - so the least recently used rooms are
// forgotten first; an application would give it a durable store instead.
// For the same reason the hub takes at most 4 MB from a client rather than 16 - still room for the
// largest message a provider sends (1 MB) once the JSON protocol has base64-encoded it. It is sized for
// LiveHub, the hub mapped below: SignalR applies the limit per hub type.
builder.Services.AddBitBcrdtHub<LiveHub>(4 * 1024 * 1024);
builder.Services.AddBitBcrdtDocumentHost(_ => new BcrdtDocumentHostOptions
{
    Store = new BcrdtInMemoryDocumentStore(maxDocuments: 500),
    UnloadDelay = TimeSpan.FromMinutes(1),
});

// The MCP server (Controllers/McpController.cs) and the plain HTTP endpoints that mirror it. A
// member with nothing in it is left out of the JSON, exactly as the MCP transport leaves it out, so
// the browser view of a tool is the answer an agent gets rather than that answer plus a column of nulls.
builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull);

builder.Services.AddMcpServer(options =>
{
    // The name a person sees in their client's server list, and the version they would quote in a
    // bug report - the library's, not this web app's, because the library is what the answers are about.
    options.ServerInfo = new Implementation
    {
        Name = "bit-bcrdt",
        Title = "Bit.Bcrdt",
        Version = BcrdtServerInstructions.BcrdtVersion,
        Description = "Documentation, public API, setup guides, a merge lab running the real CRDT engine and an update decoder for the Bit.Bcrdt real-time collaboration library for .NET and Blazor.",
        WebsiteUrl = "https://github.com/bitfoundation/bitplatform/tree/develop/src/Utilities/Bcrdt"
    };

    // Returned from `initialize` and put in front of the model before it has called anything.
    options.ServerInstructions = BcrdtServerInstructions.Text;
})
    .WithHttpTransport()
    // A member with nothing in it is left out of a tool's answer: the SDK's default options would write it as null.
    .WithToolsFromAssembly(serializerOptions: new(McpJsonUtilities.DefaultOptions) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull })
    .WithResourcesFromAssembly()
    .WithPromptsFromAssembly()
    // Every key this server takes - a guide heading, a type name, a source path - comes from a
    // closed set nothing on the wire spells out; completions let a client type ahead into it.
    .WithCompleteHandler((request, cancellationToken) => ValueTask.FromResult(new CompleteResult
    {
        Completion = BcrdtCompletions.Complete(request.Params?.Argument?.Name, request.Params?.Argument?.Value)
    }))
    // Additive to the attributed resources, not a replacement for them: a template cannot be listed
    // as something to click, so the guide's top-level sections are enumerated one by one as well.
    .WithListResourcesHandler((request, cancellationToken) => ValueTask.FromResult(new ListResourcesResult
    {
        Resources = [.. McpResources.ListGuideSections()]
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

if (app.Environment.IsDevelopment() is false)
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseForwardedHeaders();

app.UseHttpsRedirection();

app.UseWebSockets();

app.UseAntiforgery();

app.MapStaticAssets();

// The hub picks the registered host up by itself; the WebSocket endpoint is given it, so both relays
// share one replica of each live document. Both grant access the same way - see LiveHub below.
app.MapHub<LiveHub>("/hub/bcrdt");
app.MapBitBcrdtWebSocket("/ws/bcrdt/{documentId}", options: new BcrdtWebSocketEndpointOptions
{
    DocumentHost = app.Services.GetRequiredService<BcrdtDocumentHost>(),
    AuthorizeAccess = (context, documentId) => ValueTask.FromResult(LiveHub.AccessOf(context)),
    // Binary frames, so the largest message a provider sends arrives at its own size.
    MaxMessageSize = BcrdtSyncProtocol.DefaultMaxMessageSize,
});

// Both are literal routes, so they are matched before any component route regardless of order;
// declaring them first says so out loud.
app.MapControllers();
app.MapMcp("/mcp");

app.MapRazorComponents<App>()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Bit.Bcrdt.Demo.Client._Imports).Assembly);

app.Run();

/// <summary>
/// Named so the MCP tests can host this exact file in-memory. Top-level statements compile to an
/// internal Program, which WebApplicationFactory cannot reach from another assembly on its own.
/// </summary>
public partial class Program;

/// <summary>
/// The live page's SignalR relay: <see cref="BcrdtHub"/> with the demo's access policy, which the WebSocket
/// endpoint applies too - a link that asks for read-only access (<c>?access=read</c>) gets it. An application
/// decides from the signed-in user (<c>Context.User</c>) instead; either way the relay enforces the grant.
/// </summary>
public sealed class LiveHub : BcrdtHub
{
    /// <summary>What a request may do with a live document, read from its address.</summary>
    public static BcrdtDocumentAccess AccessOf(HttpContext? context) =>
        context is not null && string.Equals(context.Request.Query["access"], "read", StringComparison.Ordinal)
            ? BcrdtDocumentAccess.ReadOnly
            : BcrdtDocumentAccess.ReadWrite;

    protected override ValueTask<BcrdtDocumentAccess> AuthorizeAccessAsync(string documentId) =>
        ValueTask.FromResult(AccessOf(Context.GetHttpContext()));
}
