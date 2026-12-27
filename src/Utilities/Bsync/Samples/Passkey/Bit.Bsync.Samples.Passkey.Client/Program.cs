using Bit.Bsync;
using Bit.Bsync.Samples.Core;
using Bit.Bsync.Samples.Passkey.Client;
using Bit.Butil;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddBitButilServices();
builder.Services.AddSingleton<ReplicaKey>();
builder.Services.AddBitBsyncServices(bsync => bsync
    .UseHttp(new Uri(builder.HostEnvironment.BaseAddress))
    .UseBlazeDb(options =>
    {
        // Every tab opens the notes, and a new one gets the key from a tab that is unlocked instead of prompting again.
        options.MultiTab = true;
        options.ShareEncryptionKey = true;

        // Never prompts: it returns the key the Unlock button fetched, or throws, and the notes report the state Locked.
        options.EncryptionKey = (services, _, _) => Task.FromResult<byte[]?>(services.GetRequiredService<ReplicaKey>().Get());
    })
    .UseAccount((_, _) => Task.FromResult(ReplicaKey.Account))
    .AddCollection<Note>("notes", NotesJson.Default, NotesJson.SchemaId,
        configure: options => options with { Interval = TimeSpan.FromSeconds(5), MaxBackoff = TimeSpan.FromSeconds(10) }));

await builder.Build().RunAsync();
