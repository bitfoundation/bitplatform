using Bit.Bsync;
using Bit.Bsync.Samples.Core;

var builder = WebApplication.CreateBuilder(args);

// By default the sample keeps server data in memory: it is lost when the server restarts. Replicas notice (new
// epoch), reset, and push their pending notes again. With a connection string in Bsync:PostgreSql (for example
// the environment variable Bsync__PostgreSql), data lives in PostgreSQL and several server processes can share
// it; commit hints reach clients of every process. A production server also authenticates callers (ADR-010).
builder.Services.AddBitBsyncServerServices(bsync =>
{
    if (builder.Configuration["Bsync:PostgreSql"] is { Length: > 0 } connectionString)
    {
        bsync.UsePostgreSql(Npgsql.NpgsqlDataSource.Create(connectionString));
    }
    else
    {
        bsync.UseInMemory();
    }

    bsync.AddCollection<Note>("notes", NotesJson.Default, NotesJson.SchemaId);
});

var app = builder.Build();
app.UseBlazorFrameworkFiles();
app.UseStaticFiles();

// A demo without sign-in: every visitor shares one data set. Real apps resolve the scope from a tenant or user claim
// and keep anonymous callers out (D3, A1).
app.MapBitBsync(BsyncEndpointOptions.SharedScope(), allowAnonymous: true);
app.MapFallbackToFile("index.html");

app.Run();
