using Bit.Bsync;
using Bit.Bsync.Samples.Core;

var builder = WebApplication.CreateBuilder(args);

// Server data stays in memory: it is lost when the server restarts. The passkey encrypts the notes on the device only; the
// server receives them over HTTPS as they are.
builder.Services.AddBitBsyncServerServices(bsync => bsync
    .UseInMemory()
    .AddCollection<Note>("notes", NotesJson.Default, NotesJson.SchemaId));

var app = builder.Build();
app.UseBlazorFrameworkFiles();
app.UseStaticFiles();

// A demo without sign-in: every visitor shares one data set. Real apps resolve the scope from a tenant or user claim
// and keep anonymous callers out (D3, A1).
app.MapBitBsync(BsyncEndpointOptions.SharedScope(), allowAnonymous: true);
app.MapFallbackToFile("index.html");

app.Run();
