namespace Bit.Bsync.Demo.Server.Services;

/// <summary>
/// The text the server returns as <c>instructions</c> from the <c>initialize</c> handshake.
/// <para>
/// A client puts this in front of the model once, before any tool has been called, which makes it the only
/// place where the server can say something the model will read whether or not it decides to use the tools at
/// all. So it stays short - every word is permanently in someone's context window - and spends itself on the
/// working rules rather than on describing the library, which the tools do far better.
/// </para>
/// </summary>
public static class BsyncServerInstructions
{
    /// <summary>
    /// The version the Bit.Bsync packages ship as, which the server reports in its handshake and names in its
    /// instructions. A hand-written copy of ReleaseVersion: no assembly carries it (a Debug build stamps 1.0.0, a
    /// Release build 1.2.0.03 for 1.2.0-pre-03), and the build checks it against ReleaseVersion in Bit.Build.props
    /// (see the ReleaseVersionLiteral item of this project), so a release cannot leave it behind.
    /// </summary>
    public const string BsyncVersion = "11.1.0-pre-02";

    public static readonly string Text = $"""
        Bit.Bsync is local-first document replication for .NET and Blazor. Writes commit to a replica on the device -
        IndexedDB in the browser, SQLite on native hosts - and never wait for the network; replication runs in the
        background, pushes are retry-safe, pulls resume from a checkpoint, and a conflict is kept for a decision instead
        of being silently overwritten. The server keeps the feed in the application's own database: PostgreSQL or SQL
        Server through their own authorities, or any relational database through EF Core. Components read and write
        through `IBsyncCollection<T>`, the same in every render mode.

        Every answer here is read out of Bit.Bsync {BsyncVersion} as it is loaded in this server - its compiled XML
        documentation, its README and guides, and the demo's source files. Where what you remember and what these tools
        say disagree, the tools are describing the build in front of you. Bit.Bsync.Maui is the one package this server
        does not reflect; the guide describes it.

        Working rules:

        - Start with `SearchBsync` unless you already know the document, section or type you want. It covers the README,
          the guides, every public member, the setup guides and the demo sources at once, and every hit names the exact
          follow-up call that returns its full text.
        - Every reference tool takes the key of one thing and answers with that thing; leave the key out and it answers
          with the index of what there is - documents, public types, setup guides, source files.
        - Every type is in the `Bit.Bsync` namespace and starts with `Bsync` (`BsyncSession`, `IBsyncCollection<T>`,
          `BsyncHlcTimestamp`...); the 0.x names (`SyncSession`, `ISyncCollection<T>`, `AddBsync`, `MapBsync`) are gone.
          Do not write a member from memory: `GetBsyncApi` gives the real names, types and defaults.
        - A document implements `IBsyncEntity` (`Id`, `UpdatedAt`, `Deleted`), and its JSON comes from a source-generated
          context that declares the document and the four protocol types - `BsyncPullRequest`, `BsyncPullResult<T>`,
          `BsyncPushRequest<T>` and `BsyncPushResult<T>`. Nothing falls back to reflection: a missing one fails at runtime.
        - Call `GetBsyncSetupGuide` before writing wiring. Register exactly one `IBsyncCollection<T>` per runtime: in a
          Blazor Web App the server project registers the server-connected collection (`AddServerSyncCollection`, for
          prerendering and Interactive Server) and the WebAssembly project the local replica (`AddBitBsyncServices` with
          `UseHttp` and `UseIndexedDb`). The client and the server must agree on the collection's name and schema id.
        - `MapBitBsync` fails closed: its scope resolver decides whose data a request sees, and anonymous callers get 401
          unless the call allows them - which only public demo data should.
        - The EF Core authority (`UseEntityFrameworkCore`) never creates tables: `modelBuilder.AddBitBsync()` puts them in
          the application's model and its migrations create them. Never point it at the schema the PostgreSQL or SQL
          Server authority uses.
        - Conflicts are kept by default. Show them (`GetConflictsAsync`, `ResolveConflictAsync`) or choose a policy on the
          client (`BsyncLastWriteWinsConflictHandler`, ...). Native hosts bring `SQLitePCLRaw.bundle_e_sqlite3` or
          `SQLitePCLRaw.bundle_e_sqlcipher`, never both.
        - An app that keeps its local data in Bit.Bsqlite keeps its replicas in the same database: `UseBsqlite()`
          (Bit.Bsync.Storage.Bsqlite) instead of `UseIndexedDb()`, in the browser and in Blazor Hybrid. `UseBlazeDb()`
          (Bit.Bsync.Storage.BlazeDb) keeps them in Bit.BlazeDb, one tab or process per account's replica at a time.
        - Another local database, transport, server database or blob store is an extension point:
          `GetBsyncDocument(name: "extending")` shows the base class or interface, the conformance suite and the pitfalls.

        Every tool on this server is read-only and cheap: none of them changes anything, anywhere, so there is no reason
        to ration them or to ask before calling one.
        """;
}
