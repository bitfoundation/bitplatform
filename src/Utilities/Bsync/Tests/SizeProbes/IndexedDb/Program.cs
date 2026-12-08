using Bit.Bsync;
using Bit.Bsync.SizeProbes;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");

builder.Services.AddBitBsyncServices(bsync => bsync
    .UseHttp(new Uri(builder.HostEnvironment.BaseAddress))
    .UseIndexedDb()
    .AddCollection<ProbeNote>("notes", ProbeJson.Default, ProbeJson.SchemaId));

await builder.Build().RunAsync();
