using Bit.Bsync;
using Bit.Bsync.Samples.Core;
using Bit.Bsync.Samples.Server.Components;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Interactive Server only: components run in the server circuit and call the authority in-process, so there is no
// local replica and no HTTP sync endpoint. In-memory for the sample: data is lost when the server restarts. The Auto
// sample shows the same collection next to WebAssembly replicas syncing over HTTP.
var authority = new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
{
    Cloner = BsyncDocumentCloner.Json(NotesJson.Default.Note),
    Fingerprint = BsyncDocumentCloner.JsonFingerprint(NotesJson.Default.Note),
});

// Server-side IBsyncCollection<Note> for Interactive Server circuits and prerendering. A sample without sign-in: every
// visitor shares one data set. Real apps resolve the scope from a tenant or user claim and keep allowAnonymous off.
builder.Services.AddServerSyncCollection<Note>(_ => authority, BsyncDocumentCloner.Json(NotesJson.Default.Note),
    resolveScope: BitBsyncBlazor.SharedScope(), allowAnonymous: true);

var app = builder.Build();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
