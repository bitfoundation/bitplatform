using Bit.Bsqlite;
using Bit.Bsync;
using Bit.Bsync.SizeProbes;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");

builder.Services.AddBitBsqliteServices(sqlite => sqlite
    .AddStorageProvider<BsqliteOpfsStorageProvider>()
    .AddStorageProvider<BsqliteIndexedDbStorageProvider>()
    .UseStorage(s => s.Prefer(BsqliteOpfsStorageProvider.ProviderName).Fallback(BsqliteIndexedDbStorageProvider.ProviderName))
    .AddDatabase("app.db"));
builder.Services.AddBitBsqliteDbContext<ProbeDbContext>();

builder.Services.AddBitBsyncServices(bsync => bsync
    .UseHttp(new Uri(builder.HostEnvironment.BaseAddress))
    .UseBsqlite()
    .AddCollection<ProbeNote>("notes", ProbeJson.Default, ProbeJson.SchemaId));

await builder.Build().RunAsync();
