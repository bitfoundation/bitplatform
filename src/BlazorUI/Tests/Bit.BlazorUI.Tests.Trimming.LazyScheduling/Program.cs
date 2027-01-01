using Bit.BlazorUI;
using Bit.BlazorUI.Tests.Trimming.LazyScheduling;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.RootComponents.Add<App>("#app");

// The core's services alone: the Scheduling package has nothing to register, so nothing here names a type of it, which
// would load its assembly at startup.
builder.Services.AddBitBlazorUIServices();

await builder.Build().RunAsync();
