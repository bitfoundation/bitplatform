using Bit.BlazorUI;
using Bit.BlazorUI.Demo.Client.Core.Services.HttpMessageHandlers;
using Bit.BlazorUI.Demo.Client.Core.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Configuration.AddClientConfigurations();

Uri.TryCreate(builder.Configuration.GetApiServerAddress(), UriKind.RelativeOrAbsolute, out var apiServerAddress);

if (apiServerAddress!.IsAbsoluteUri is false)
{
    apiServerAddress = new Uri($"{builder.HostEnvironment.BaseAddress}{apiServerAddress}");
}

builder.Services.AddTransient(sp => new HttpClient(sp.GetRequiredService<RequestHeadersDelegationHandler>()) { BaseAddress = apiServerAddress });

builder.Services.AddClientWebServices();

var host = builder.Build();

// Opened at a page showing a lazy-loaded package, the app has it before it takes the prerendered page over.
if (LazyPackages.OfFirstPage(host.Services.GetRequiredService<NavigationManager>().Uri) is { Length: > 0 } assemblies)
{
    try
    {
        await BitLazyLoad.LoadAsync(host.Services, assemblies);
    }
    catch
    {
        // The page's own BitLazyLoad asks for it again, and says so when it fails.
    }
}

await host.RunAsync();
