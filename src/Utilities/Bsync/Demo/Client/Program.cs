// The WebAssembly half of the demo: the services shared with the server through AddDemoServices, and the one
// registration only the browser makes - the live page's replica, in IndexedDB, replicated over HTTP.

using Bit.Bsync.Demo.Client.Models;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddDemoServices();

// The registration an application makes: an IndexedDB replica of the demo server's "notes" collection in this
// browser, replicated over HTTP to the routes MapBitBsync maps there. One tab of the browser replicates for all of
// them (Web Locks); the others follow. The server registers the server-connected IBsyncCollection<LiveNote> for
// prerendering instead (see Demo/Server/Program.cs), so a component injects the same interface on both sides.
builder.Services.AddBitBsyncServices(bsync => bsync
    .UseHttp(new Uri(builder.HostEnvironment.BaseAddress))
    .UseIndexedDb()
    .AddCollection<LiveNote>(LiveNotesJson.Collection, LiveNotesJson.Default,
        // Prompt updates come from the server's hint stream and the browser's online and visibility events; the
        // interval is only the safety net for a missed hint.
        configure: options => options with { Interval = TimeSpan.FromSeconds(30), MaxBackoff = TimeSpan.FromSeconds(10) }));

// No RootComponents are registered on purpose: the host page drives the app through
// blazor.web.js render-mode markers (<Routes @rendermode="InteractiveWebAssembly" />).
await builder.Build().RunAsync();
