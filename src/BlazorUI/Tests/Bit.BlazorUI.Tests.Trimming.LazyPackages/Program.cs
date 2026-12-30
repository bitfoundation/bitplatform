using Bit.BlazorUI;
using Bit.BlazorUI.Tests.Trimming.LazyPackages;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.RootComponents.Add<App>("#app");

// The core's services alone: the split packages have nothing to register.
builder.Services.AddBitBlazorUIServices();

await builder.Build().RunAsync();
