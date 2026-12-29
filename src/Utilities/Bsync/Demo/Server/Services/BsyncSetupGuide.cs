using System.Text;
using System.Text.RegularExpressions;

namespace Bit.Bsync.Demo.Server.Services;

/// <summary>
/// Assembles the wiring for one host: a checklist, the docs' own sections on that host quoted verbatim, and -
/// where the demo is that host - the demo's real files.
/// <para>
/// Bsync is wired in two places that must agree - a client that keeps the replica and a server that keeps the feed
/// - and the mistakes that cost the most compile: a Blazor Web App that registers the browser's replica in the
/// server's container (it fails while prerendering) or no collection there at all, a collection name or schema id
/// that differs between the two sides, a JSON context missing one of the four protocol types, an EF Core authority
/// whose tables no migration created. The checklists name them; the quoted sections say the rest in the library's
/// own words.
/// </para>
/// </summary>
public static partial class BsyncSetupGuide
{
    public static readonly string[] Hosts = ["web-app", "standalone-wasm", "server", "hybrid", "postgresql", "sqlserver", "efcore"];

    /// <summary>The demo files that make up its wiring: a Blazor Web App on InteractiveWebAssembly, with the EF Core authority.</summary>
    private static readonly string[] _webAppFiles =
    [
        "Demo/Client/Models/LiveNote.cs",
        "Demo/Client/Models/LiveNotesJson.cs",
        "Demo/Client/Program.cs",
        "Demo/Client/Extensions/IServiceCollectionExtensions.cs",
        "Demo/Server/Program.cs",
        "Demo/Server/Data/BsyncDemoDbContext.cs",
        "Demo/Client/Pages/Live.razor",
    ];

    private static readonly string[] _efCoreFiles =
    [
        "Demo/Server/Data/BsyncDemoDbContext.cs",
        "Demo/Server/Program.cs",
    ];

    private sealed record Host(string Title, string Summary, string Checklist, (string Document, string Heading)[] Sections, string[] Files);

    /// <summary>The wiring for one host as Markdown, or null when the host is not one of <see cref="Hosts"/>.</summary>
    public static string? Get(string? host) => Describe(host) is { } described ? Compose(described) : null;

    /// <summary>The title of a host, for a listing.</summary>
    public static string Title(string host) => Describe(host)?.Title ?? host;

    /// <summary>What sets one host apart, in a paragraph - the line the search index ranks a setup guide by.</summary>
    public static string Summary(string host) => Describe(host) is { } described ? $"{described.Title}. {described.Summary.ReplaceLineEndings(" ")}" : string.Empty;

    /// <summary>The index GetBsyncSetupGuide answers with when it is called without a host.</summary>
    public static string RenderIndex()
    {
        var builder = new StringBuilder();

        builder.AppendLine("# Bit.Bsync setup guides").AppendLine();
        builder.AppendLine("Call `GetBsyncSetupGuide(hostingModel: \"...\")` for the complete wiring of one of them. An app has a client and a ")
               .AppendLine("server: pick the guide for each side (a Blazor Web App's `web-app` guide covers both halves of the app, and ")
               .AppendLine("one of `postgresql`, `sqlserver` or `efcore` says where the server keeps the feed).")
               .AppendLine();

        foreach (var host in Hosts)
        {
            builder.AppendLine($"- **{host}** - {Summary(host)}");
        }

        return builder.ToString();
    }

    private static Host? Describe(string? host)
    {
        var key = (host ?? string.Empty).Trim().ToLowerInvariant().Replace(" ", "-", StringComparison.Ordinal);

        key = key switch
        {
            "blazor-web-app" or "webapp" or "wasm" or "webassembly" or "interactivewebassembly" or "auto" or "interactiveauto" => "web-app",
            "standalone" or "standalone-webassembly" or "blazor-wasm" or "blazorwasm" or "blazor-webassembly" or "pwa" => "standalone-wasm",
            "blazor-server" or "interactiveserver" or "prerendering" or "ssr" => "server",
            "maui" or "blazor-hybrid" or "native" or "wpf" or "winforms" or "avalonia" or "console" or "desktop" => "hybrid",
            "postgres" or "npgsql" => "postgresql",
            "sql-server" or "mssql" => "sqlserver",
            "ef-core" or "entityframeworkcore" or "entity-framework-core" or "ef" or "sqlite-server" => "efcore",
            _ => key
        };

        return key switch
        {
            "web-app" => new Host(
                "Blazor Web App (InteractiveWebAssembly or Auto)",
                """
                Two containers, one interface. The WebAssembly project keeps an IndexedDB replica in the browser and replicates it over
                HTTP (`AddBitBsyncServices` with `UseHttp` and `UseIndexedDb`); the server project maps the sync routes
                (`AddBitBsyncServerServices` and `MapBitBsync`) and registers the server-connected `IBsyncCollection<T>` that
                prerendering and Interactive Server components use (`AddServerSyncCollection`). Components inject
                `IBsyncCollection<T>` and work the same on both sides. This demo is built that way; its files are below.
                """,
                """
                ## Checklist

                1. A document type that implements `IBsyncEntity` (`Id`, `UpdatedAt`, `Deleted`), in a project both sides
                   reference, and a source-generated `JsonSerializerContext` declaring it and `BsyncPullRequest`,
                   `BsyncPullResult<T>`, `BsyncPushRequest<T>` and `BsyncPushResult<T>`.
                2. The WebAssembly project references `Bit.Bsync` and `Bit.Bsync.Storage.IndexedDb` and registers the replica:
                   `AddBitBsyncServices(bsync => bsync.UseHttp(new Uri(builder.HostEnvironment.BaseAddress)).UseIndexedDb().AddCollection<T>(name, json))`.
                3. The server references `Bit.Bsync.Server.AspNetCore`, `Bit.Bsync.Blazor` and a storage package, registers the
                   same collection - the same name, the same schema id (default `"{name}-v1"`) - with
                   `AddBitBsyncServerServices`, and maps it with `MapBitBsync(resolveScope)`.
                4. The server registers `AddServerSyncCollection<T>(sp => sp.GetRequiredService<IBsyncAuthority<T>>(), cloner, resolveScope)`
                   for prerendering - never `AddBitBsyncServices` with `UseIndexedDb`, which only works in the browser.
                   Exactly one `IBsyncCollection<T>` per container.
                5. The scope the server-connected collection resolves for a user is the scope `MapBitBsync` resolves for
                   that user's requests, or the prerendered page shows other data than the replica.
                6. Anonymous callers get 401 from the sync routes, and `unauthorized` from the server-connected collection,
                   unless `allowAnonymous: true` on each - only for public data.
                """,
                [("getting-started", "The document and its JSON"), ("getting-started", "Blazor WebAssembly"),
                 ("getting-started", "Blazor Server and the Auto render mode"), ("getting-started", "Blazor: one component, every render mode")],
                _webAppFiles),

            "standalone-wasm" => new Host(
                "standalone Blazor WebAssembly or a PWA",
                """
                One project, no prerendering: an IndexedDB replica per account, replicated over HTTP to a Bsync server by one tab of
                the browser for all of them (Web Locks); the others follow. Bsync registers no service worker: a PWA caches
                `_content/Bit.Bsync.Blazor/bit-bsync-*.js` and `_content/Bit.Bsync.Storage.IndexedDb/bit-bsync-*.js` with the rest of the app
                (with attachments, `_content/Bit.Bsync.Attachments.Browser/bit-bsync-*.js` too).
                """,
                """
                ## Checklist

                1. A document type that implements `IBsyncEntity`, and a source-generated `JsonSerializerContext` declaring it and
                   the four protocol types.
                2. Reference `Bit.Bsync` and `Bit.Bsync.Storage.IndexedDb`, and register
                   `AddBitBsyncServices(bsync => bsync.UseHttp(server).UseIndexedDb().AddCollection<T>(name, json))`.
                3. With sign-in, add `UseAccount(...)`, so each account has its own replica; see "Accounts on a shared device".
                4. The server must map the same collection name and schema id; see the `postgresql`, `sqlserver` or `efcore` guide.
                5. Components inject `IBsyncCollection<T>` for data and `BsyncSession<T>` for status.
                6. An app that already keeps its local data in Bit.Bsqlite (EF Core in the browser) references
                   `Bit.Bsync.Storage.Bsqlite` and registers `UseBsqlite()` instead of `UseIndexedDb()`: the replicas live in its
                   own Bsqlite database, in Bsync's `bs_*` tables next to its own.
                7. `Bit.Bsync.Storage.BlazeDb` and `UseBlazeDb()` keep each account's replicas in a Bit.BlazeDb database (in memory,
                   journaled to OPFS or IndexedDB). One tab holds an account's replica at a time and another gets `blocked`
                   until it closes, unless `UseBlazeDb(o => o.MultiTab = true)` lets every tab use it (the writer tab
                   replicates and applies the others' writes; another takes over when it closes). Neither of them needs
                   `Bit.Bsync.Storage.IndexedDb`: add `UseBrowserLifecycle()` (`Bit.Bsync.Blazor`) to sync when the network
                   returns or the tab is shown, and, with `UseBsqlite()`, `UseBrowserTabCoordination()` so one tab replicates
                   and `UseBrowserPersistence()` for the storage estimate and persistent storage (`UseBlazeDb()` reports both).
                   To encrypt the replica, with a passkey for example, set `EncryptionKey`: "Durable storage on Bit.BlazeDb".
                   `ShareEncryptionKey` is optional and only for `MultiTab`: a new tab then gets the key from an unlocked one, so
                   the user is asked once, but locking one tab does not lock the account while another is unlocked.
                8. Files attached to documents: reference `Bit.Bsync.Attachments.Browser` (it brings `Bit.Bsync.Attachments`) and
                   open `BsyncBrowserAttachments.OpenAsync(js, account, http)` per signed-in account; `Bit.Bsync.Storage.IndexedDb`
                   alone carries no attachment code.
                """,
                [("getting-started", "The document and its JSON"), ("getting-started", "Blazor WebAssembly"),
                 ("getting-started", "Durable storage in the browser (IndexedDB)"),
                 ("getting-started", "Durable storage on Bit.Bsqlite (one database with the app)"),
                 ("getting-started", "Durable storage on Bit.BlazeDb"), ("readme", "Accounts on a shared device"),
                 ("readme", "Where it runs")],
                []),

            "server" => new Host(
                "Blazor Server, prerendering and static SSR",
                """
                No replica: the server-connected `IBsyncCollection<T>` reads and writes the authority in-process, as the signed-in
                user of the circuit or request, with the same authorization the HTTP routes apply. Writes are confirmed by the
                server rather than saved offline.
                """,
                """
                ## Checklist

                1. Register the collection's authority with `AddBitBsyncServerServices` (a storage plus `AddCollection<T>`); each
                   collection's authority is also registered as `IBsyncAuthority<T>`.
                2. Register `AddServerSyncCollection<T>(sp => sp.GetRequiredService<IBsyncAuthority<T>>(), cloner, resolveScope)`.
                   The cloner can be `BsyncDocumentCloner.Json(json.Document)` or a hand-written copy.
                3. `resolveScope` (required) derives the scope from the authenticated user; return null to deny. A user who
                   is not signed in is refused with `unauthorized` unless `allowAnonymous: true`; `BitBsyncBlazor.SharedScope()`
                   puts every user in one scope and logs a warning - only for public data.
                4. If other devices replicate the same data, map it with `MapBitBsync` too.
                """,
                [("getting-started", "Blazor Server and the Auto render mode"), ("getting-started", "Blazor: one component, every render mode")],
                []),

            "hybrid" => new Host(
                ".NET MAUI (Blazor Hybrid), WPF, WinForms, Avalonia or a console app",
                """
                A SQLite replica on the device - plain, or encrypted with SQLCipher - replicated over HTTP. The app brings the native
                SQLite library. MAUI apps add the lifecycle and background-sync recipes from the guide.
                """,
                """
                ## Checklist

                1. Reference `Bit.Bsync` and `Bit.Bsync.Storage.Sqlite`, plus `SQLitePCLRaw.bundle_e_sqlite3` - or
                   `SQLitePCLRaw.bundle_e_sqlcipher` for encrypted replicas. Never both, and not next to EF Core SQLite's bundle.
                2. Register `AddBitBsyncServices(bsync => bsync.UseHttp(server, _ => authenticatedHttpClient).UseSqlite(directory).UseAccount(...).AddCollection<T>(name, json))`.
                3. The server must map the same collection name and schema id.
                4. MAUI: copy the `MauiSync` recipe of the MAUI sample (`UseMauiLifecycle`, `RunInBackgroundAsync`) and add
                   `Bit.Bsync.Maui` for background sync on Android, iOS and Mac Catalyst, wired into the app's startup as the
                   sample's `NotesBackgroundSync` does - this server does not reflect that package's API; the sections below
                   describe it ("Background sync in an existing MAUI app" in the guide's MAUI section).
                5. Without a native SQLite library: `Bit.Bsync.Storage.BlazeDb` and `UseBlazeDb(o => o.Directory = directory)` keep
                   each account's replicas in BlazeDb files (in memory, journaled; optionally AES-GCM encrypted at rest).
                """,
                [("getting-started", ".NET MAUI (Blazor Hybrid) and WPF, WinForms, Avalonia, console"),
                 ("getting-started", "Durable storage on native hosts (SQLite)"), ("getting-started", "Durable storage on Bit.BlazeDb"),
                 ("getting-started", "Native apps (WPF, .NET MAUI)"),
                 ("guide", "MAUI and native background")],
                []),

            "postgresql" => new Host(
                "an ASP.NET Core server on PostgreSQL",
                """
                The PostgreSQL authority keeps every collection's feeds in its own `bs_*` tables, which it creates itself unless told
                not to; any number of server processes may share the database, and commit hints reach clients of every process.
                """,
                """
                ## Checklist

                1. Reference `Bit.Bsync.Server.AspNetCore` and `Bit.Bsync.Server.PostgreSql`.
                2. `AddBitBsyncServerServices(bsync => bsync.UsePostgreSql(NpgsqlDataSource.Create(connectionString)).AddCollection<T>(name, json))`.
                3. `app.MapBitBsync(http => scopeOf(http.User))` after authentication and authorization; put the app's policies on
                   the route group it returns.
                4. When the application's migrations own the schema, apply `BitBsyncServerPostgreSql.GetSchemaScript()` with
                   `migrationBuilder.Sql(...)` and register the authority with `createSchema: false`.
                """,
                [("getting-started", "Server (ASP.NET Core)"), ("getting-started", "A durable server: PostgreSQL"),
                 ("readme", "Inside an application's HTTP pipeline")],
                []),

            "sqlserver" => new Host(
                "an ASP.NET Core server on SQL Server",
                """
                The SQL Server authority keeps its tables in a `bsync` schema of the application's own database, so the application's
                tables and the replication feed can commit together; a write handler runs in the authority's transaction.
                """,
                """
                ## Checklist

                1. Reference `Bit.Bsync.Server.AspNetCore` and `Bit.Bsync.Server.SqlServer`.
                2. `AddBitBsyncServerServices(bsync => bsync.UseSqlServer(connectionString).AddCollection<T>(name, json))`.
                3. `app.MapBitBsync(http => scopeOf(http.User))` after authentication and authorization.
                4. When the application's migrations own the schema, apply `BitBsyncServerSqlServer.GetSchemaScript()` with
                   `migrationBuilder.Sql(...)` and register the authority with `createSchema: false`.
                """,
                [("getting-started", "Server (ASP.NET Core)"), ("getting-started", "A durable server on your SQL Server database"),
                 ("readme", "Inside an application's HTTP pipeline")],
                []),

            "efcore" => new Host(
                "an ASP.NET Core server with the EF Core authority (any relational provider)",
                """
                The feed lives in tables of the application's own `DbContext`, added by `modelBuilder.AddBitBsync()` and created by the
                application's migrations, on SQLite, SQL Server or PostgreSQL (MySQL is untested). The authority never runs DDL and
                refuses to start without its tables. This demo's server runs it on a SQLite file; its files are below.
                """,
                """
                ## Checklist

                1. Reference `Bit.Bsync.Server.AspNetCore`, `Bit.Bsync.Server.EntityFrameworkCore` and the EF Core provider.
                2. Call `modelBuilder.AddBitBsync()` in `OnModelCreating`, then add a migration and apply it (`MigrateAsync`) before
                   the sync routes are mapped - the authority is created when `MapBitBsync` runs.
                3. Register a context factory (`AddDbContextFactory` or `AddPooledDbContextFactory`), then
                   `AddBitBsyncServerServices(bsync => bsync.UseEntityFrameworkCore<AppDbContext>().AddCollection<T>(name, json))`.
                4. `app.MapBitBsync(http => scopeOf(http.User))`.
                5. To publish the application's own EF changes to replicas, use `SaveChangesAndPublishAsync`, or a
                   `BsyncPublishingInterceptor` on the context so a plain `SaveChangesAsync` publishes them.
                6. Several server processes on one PostgreSQL database: add `.UsePostgreSqlCommitHints(dataSource)`
                   (`Bit.Bsync.Server.PostgreSql`), so a write through one reaches devices connected to another at once instead of
                   at the next poll.
                """,
                [("readme", "Entity Framework Core"), ("getting-started", "Server (ASP.NET Core)"),
                 ("readme", "Inside an application's HTTP pipeline")],
                _efCoreFiles),

            _ => null
        };
    }

    private static string Compose(Host host)
    {
        var builder = new StringBuilder();

        builder.AppendLine($"# Setting Bsync up - {host.Title}").AppendLine();
        builder.AppendLine(host.Summary).AppendLine();
        builder.AppendLine(host.Checklist).AppendLine();
        builder.AppendLine("Every type is in the `Bit.Bsync` namespace: add `using Bit.Bsync;` (or `@using Bit.Bsync`) and nothing more.").AppendLine();

        var files = host.Files.Select(path => (Path: path, Content: BsyncSourceCatalog.GetSourceFile(path)))
                              .Where(file => file.Content is not null)
                              .ToArray();

        if (files.Length > 0)
        {
            builder.AppendLine("## The files, from this demo").AppendLine();
            builder.AppendLine("Everything below is the demo's own code, running at https://bsync.bitplatform.dev; rename the projects and ")
                   .AppendLine("namespaces to your own. Inside this repository the demo references the Bsync projects; from NuGet, the packages.")
                   .AppendLine();

            foreach (var (path, content) in files) AppendFile(builder, path, content!);
        }

        // The docs' own words on the host, so the caveats are the library's rather than a paraphrase of them that can drift.
        builder.AppendLine("## From the docs").AppendLine();

        foreach (var (document, heading) in host.Sections)
        {
            var section = BsyncSourceCatalog.GetDocumentSection(document, heading);
            if (section is null) continue;

            builder.AppendLine(Demote(section)).AppendLine();
        }

        builder.AppendLine(Next);

        return builder.ToString();
    }

    private const string Next = """
        ## Next

        `GetBsyncApi(typeName: "...")` for any type above, `GetBsyncDocument(name: "concepts")` for what is guaranteed and how
        replication works, `GetBsyncDocument(name: "guide")` for attachments, recovery and operations, or `GetBsyncSourceFile()`
        for the index of the demo's working pages.
        """;

    /// <summary>
    /// Pushes a quoted section two heading levels down, so it nests under "From the docs" instead of competing with
    /// the headings of this document.
    /// </summary>
    private static string Demote(string section)
    {
        var lines = section.Split('\n');
        var fenced = false;

        for (int i = 0; i < lines.Length; i++)
        {
            var trimmed = lines[i].TrimStart();

            if (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal))
            {
                fenced = fenced is false;
                continue;
            }

            if (fenced is false && lines[i].StartsWith('#')) lines[i] = $"#{lines[i]}";
        }

        return string.Join('\n', lines);
    }

    private static void AppendFile(StringBuilder builder, string path, string content)
    {
        content = content.TrimStart('﻿').TrimEnd();
        var fence = Fence(content);

        builder.AppendLine($"### `{path}`").AppendLine()
               .AppendLine($"{fence}{Language(path)}")
               .AppendLine(content)
               .AppendLine(fence)
               .AppendLine();
    }

    /// <summary>
    /// The fence for a file's code block. It has to outrun the longest run of backticks in the file itself - a file
    /// that shows Markdown would otherwise end the block in the middle of its own content.
    /// </summary>
    private static string Fence(string content)
    {
        var longest = BacktickRunRegex().Matches(content).Select(match => match.Length).DefaultIfEmpty(0).Max();

        return new string('`', Math.Max(3, longest + 1));
    }

    private static string Language(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".razor" => "razor",
        ".cs" => "csharp",
        ".csproj" => "xml",
        _ => string.Empty
    };

    [GeneratedRegex("`+")]
    private static partial Regex BacktickRunRegex();
}
