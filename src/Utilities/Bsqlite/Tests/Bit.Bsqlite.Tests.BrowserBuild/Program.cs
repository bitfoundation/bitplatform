using Bit.Bsqlite;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.EntityFrameworkCore;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddBitBsqliteServices(sqlite => sqlite
    .AddStorageProvider<BsqliteInMemoryStorageProvider>()
    .UseStorage(s => s.Prefer(BsqliteInMemoryStorageProvider.ProviderName).AllowNonPersistentFallback())
    .AddDatabase("app.db"));

builder.Services.AddBitBsqliteDbContext<ProbeDbContext>();

await builder.Build().RunAsync();

class ProbeDbContext(DbContextOptions<ProbeDbContext> options) : DbContext(options);
