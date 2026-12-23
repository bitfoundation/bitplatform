using Bit.Bsync;
using Bit.Bsync.Samples.Core;
using Bit.Bsync.Samples.Auto.Components;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();

// One authority serves both paths: WebAssembly replicas over HTTP, and server-rendered components in-process
// (same authorization, I18). In-memory for the sample: data is lost when the server restarts.
var authority = new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
{
    Cloner = BsyncDocumentCloner.Json(NotesJson.Default.Note),
    Fingerprint = BsyncDocumentCloner.JsonFingerprint(NotesJson.Default.Note),
});

// Server-side IBsyncCollection<Note> for Interactive Server circuits, prerendering and static SSR. The same shared scope
// and anonymous access as the sync route below, so server-rendered and WebAssembly components see the same notes.
builder.Services.AddServerSyncCollection<Note>(_ => authority, BsyncDocumentCloner.Json(NotesJson.Default.Note),
    resolveScope: BitBsyncBlazor.SharedScope(), allowAnonymous: true);

var app = builder.Build();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapBitBsyncCollection("notes", authority, BsyncJsonTypes<Note>.From(NotesJson.Default), new BsyncEndpointOptions
{
    SupportedSchemas = new HashSet<string>(StringComparer.Ordinal) { NotesJson.SchemaId },

    // A demo without sign-in: every visitor shares one data set. Real apps resolve the scope from a tenant or user
    // claim and keep AllowAnonymous off.
    ResolveScope = BsyncEndpointOptions.SharedScope(),
    AllowAnonymous = true,
});
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Bit.Bsync.Samples.Auto.Client._Imports).Assembly);

app.Run();
