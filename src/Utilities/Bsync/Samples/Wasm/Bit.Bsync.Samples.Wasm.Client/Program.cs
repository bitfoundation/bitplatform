using Bit.Bsync;
using Bit.Bsync.Samples.Wasm.Client;
using Bit.Bsync.Samples.Core;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");
builder.Services.AddScoped<IContentLibraryFactory, BrowserContentLibraryFactory>();

// An IndexedDB replica for this browser, replicated over HTTP by whichever tab holds the lease (D2). The sample has no
// sign-in, so every visitor uses the default account; a real app adds .UseAccount(...).
builder.Services.AddBitBsyncServices(bsync => bsync
    .UseHttp(new Uri(builder.HostEnvironment.BaseAddress))
    .UseIndexedDb()
    .AddCollection<Note>("notes", NotesJson.Default, NotesJson.SchemaId,
        configure: options => options with { Interval = TimeSpan.FromSeconds(5), MaxBackoff = TimeSpan.FromSeconds(10) }));

await builder.Build().RunAsync();
