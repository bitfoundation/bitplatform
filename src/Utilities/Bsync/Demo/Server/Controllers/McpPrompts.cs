using ModelContextProtocol.Server;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Bit.Bsync.Demo.Server.Controllers;

/// <summary>
/// Ready-made workflows for the things people actually ask a replication library for: add it to an app, build a
/// feature on it, work out why replication does not behave, and move off CommunityToolkit.Datasync.
/// <para>
/// Each prompt spends its words on the order to call the tools in and on the mistakes that are expensive to make -
/// the ones that produce an app that silently never syncs, a prerender that throws, or one tenant's data in another's
/// replica, rather than a compiler error - because the failure mode of an agent with a handful of tools is not
/// ignorance, it is calling them in a sequence that skips the check which would have caught the bug.
/// </para>
/// </summary>
[McpServerPromptType]
public static class McpPrompts
{
    [McpServerPrompt(Name = "add-bsync-to-app", Title = "Add Bit.Bsync to an app")]
    [Description("Walks through adding local-first replication with Bit.Bsync to an existing app, in the right order for its hosting model.")]
    public static string AddBsyncToApp(
        // The values go into the prompt's own argument schema, which is what a client offers as completions - so picking
        // the hosting model is a choice from a list rather than a spelling test.
        [AllowedValues("unknown", "web-app", "standalone-wasm", "server", "hybrid")]
        [Description("The app's hosting model: web-app, standalone-wasm, server or hybrid. Pass 'unknown' to have it determined from the project first.")] string hostingModel = "unknown")
    {
        return $"""
            Add local-first replication with Bit.Bsync to this app. Its hosting model is: {hostingModel}.

            Work in this order:

            1. If the hosting model is 'unknown', determine it from the project first: a separate .Client project and
               AddInteractiveWebAssemblyComponents mean 'web-app'; AddInteractiveServerComponents alone means 'server'; a
               WebAssemblyHostBuilder with no server means 'standalone-wasm'; a BlazorWebView, WPF, WinForms or a console app means
               'hybrid'. Then continue with what you find.
            2. Call `GetBsyncSetupGuide` with that hosting model and follow it, and call it again for the server side: 'efcore' when
               the server already keeps its data with EF Core, otherwise 'postgresql' or 'sqlserver'.
            3. Model each synchronized type as a document that implements `IBsyncEntity`, with a source-generated
               `JsonSerializerContext` that declares it and `BsyncPullRequest`, `BsyncPullResult<T>`, `BsyncPushRequest<T>` and
               `BsyncPushResult<T>`. Nothing falls back to reflection, so a missing one fails at runtime, not at build time.
            4. Register the collection on the client and on the server with the same name and schema id. In a Blazor Web App
               the server registers `AddServerSyncCollection` for prerendering and the browser `AddBitBsyncServices` with
               `UseIndexedDb` - exactly one `IBsyncCollection<T>` per container.
            5. Decide the scope before mapping: `MapBitBsync` resolves it from the authenticated request, and anonymous
               callers get 401 unless they are allowed - which only public demo data should be.
            6. With the EF Core authority, call `modelBuilder.AddBitBsync()` and add a migration: the authority creates no
               tables and refuses to start without them.
            7. Add `@using Bit.Bsync` to `_Imports.razor`, inject `IBsyncCollection<T>` in the components, and build.

            Show me the diff for each file you change, and say explicitly which containers you registered which collection
            in, the collection's name and schema id, and how the server resolves the scope.
            """;
    }

    [McpServerPrompt(Name = "implement-bsync-feature", Title = "Implement a feature on Bit.Bsync")]
    [Description("Implements an offline-capable feature with Bit.Bsync - local reads and writes, conflicts, sync status, accounts, attachments - using its real API and the guarantees it really makes.")]
    public static string ImplementBsyncFeature(
        [Description("What the feature should do, in your own words - e.g. 'a notes list that works offline' or 'show conflicts and let the user choose'.")] string feature)
    {
        return $"""
            Implement this with Bit.Bsync: {feature}

            Work in this order:

            1. Call `SearchBsync` with the request above. It searches the README, the guides, every public member, the setup
               guides and the demo's sources at once, and every hit tells you the exact follow-up call to make.
            2. Read the best hit in full with the call it hands you, before writing any code. For what is guaranteed - local
               writes, push, pull, receipts, conflicts - read `GetBsyncDocument(name: "concepts")`.
            3. Decide what happens when two devices change the same document: by default the conflict is kept for the app to
               resolve (`GetConflictsAsync`, `ResolveConflictAsync`, `DiscardConflictAsync`); a handler on the client's
               collection options (`BsyncLastWriteWinsConflictHandler`, `BsyncClientWinsConflictHandler`,
               `BsyncServerWinsConflictHandler`, `BsyncThreeWayMergeConflictHandler`) resolves it by policy instead.
            4. Call `GetBsyncApi` for every Bsync type you are about to use, and match the member names, types and defaults
               exactly. Every public type is prefixed `Bsync` - do not use the 0.x names.
            5. Write through `IBsyncCollection<T>` (`SaveAsync`, `DeleteAsync`, `QueryAsync`, `Subscribe`) so the code works in
               every render mode, and show its `Status` and `GetItemStatusAsync` where the user needs to know what is synced.
            6. Write the code, then say which tool call each non-obvious choice came from.

            If the demo already contains a working example, fetch it with `GetBsyncSourceFile` (the index lists them;
            `Demo/Client/Pages/Live.razor` is a real replica replicating to the demo server) and follow its shape.
            """;
    }

    [McpServerPrompt(Name = "debug-bsync-sync", Title = "Debug replication")]
    [Description("Diagnoses a Bit.Bsync problem - changes that never reach the server, a 401 from the sync routes, a prerender that throws, an edit overwritten, a rejected push, a replica that resets.")]
    public static string DebugBsyncSync(
        [Description("What goes wrong, with the host, the collection and the server storage involved if you know them.")] string symptom)
    {
        return $"""
            Diagnose this Bit.Bsync problem: {symptom}

            Work in this order:

            1. Check the wiring against `GetBsyncSetupGuide` for the client's hosting model and for the server's storage first: the
               same collection name and schema id on both sides, a JSON context that declares the four protocol types,
               exactly one `IBsyncCollection<T>` per container (the browser's IndexedDB replica is never registered in the
               server's container), a scope resolver that returns a scope for the caller, and - with the EF Core authority -
               tables created by a migration before `MapBitBsync` runs. Most "nothing syncs" reports end here.
            2. If an edit is lost rather than late, read `GetBsyncDocument(name: "concepts", section: "Conflict handlers")`:
               conflicts are kept unless a handler resolves them, and a client-wins or last-writer-wins policy overwrites
               the other side on purpose.
            3. Call `SearchBsync` with the symptom, and read what it points to - the guide's "Disaster recovery and stuck
               replicas" runbook for resets, restores, retention and stuck queues, the protocol's "Error codes" for a
               rejection, "Inside an application's HTTP pipeline" for 401s and handlers.
            4. Confirm the API you are relying on with `GetBsyncApi` before concluding it is a bug - check the actual default
               of the option involved.

            Tell me the cause and the fix, and cite the tool call that established it.
            """;
    }

    [McpServerPrompt(Name = "migrate-from-datasync", Title = "Migrate from CommunityToolkit.Datasync")]
    [Description("Replaces CommunityToolkit.Datasync with Bit.Bsync in an existing app: the table controllers, the offline database and the data already on devices.")]
    public static string MigrateFromDatasync(
        [Description("Anything the migration has to keep, e.g. 'tenant-scoped entities' or 'existing offline data must not be lost'. Optional.")] string? constraints = null)
    {
        var also = string.IsNullOrWhiteSpace(constraints) ? string.Empty : $" It has to keep this in mind: {constraints}";

        return $"""
            Move this app from CommunityToolkit.Datasync to Bit.Bsync.{also}

            Work in this order:

            1. Read `GetBsyncDocument(name: "migrating-from-datasync")` in full: it maps each Datasync piece to its Bsync
               replacement and says what happens to data already on devices and servers.
            2. Call `GetBsyncSetupGuide` with 'efcore' for the server - Datasync apps keep their data with EF Core - and with
               the client's hosting model.
            3. Follow the guide's steps in order, calling `GetBsyncApi` for every Bsync type before using it, and keep its
               checklist as the definition of done.

            Show me the diff for each file you change, and list what you removed.
            """;
    }
}
