# Migrating from CommunityToolkit.Datasync

This guide moves an application from CommunityToolkit.Datasync (a `TableController` on the server and an
`OfflineDbContext` on the client) to Bit.Bsync. The examples use the shape of the bit Boilerplate template's offline
to-do list: a server `TodoItem` entity owned by a user, a shared `TodoItemDto`, an EF Core offline database on the client
and a `SyncService` that pushes after every write and pulls when a page opens.

## What changes

| Datasync | Bit.Bsync |
|---|---|
| `ITableData`, `BaseDtoTableData` (`Id`, `Deleted`, `UpdatedAt`, `byte[] Version`) | `IBsyncEntity` or `BsyncEntity` (`Id`, `Deleted`, `UpdatedAt` as a hybrid logical clock). No version column: each write carries its base revision |
| `RepositoryControlledEntityTableData` on the server entity | Nothing: the entity stays a plain EF entity, and `BsyncEntitySet<TDocument, TEntity>` maps it |
| `TableController<T>` and `IRepository<T>` per table | `AddCollection<T>("todos", json, configure: c => c.WithEntityFramework(...))` and one `MapBitBsync` or `MapBitBsyncCollections` call for all collections |
| `AsQueryableAsync` filtered by the signed-in user | The collection's scope: `ScopeOf`/`AssignScope` on the entity set and `ResolveScope` on the endpoints |
| `OfflineDbContext`, its migrations and `bit migration --offline` | A replica the library owns (IndexedDB in the browser, SQLite on native hosts) with no application migrations |
| `dbContext.TodoItems.Add(...)` then `SaveChangesAsync`, then `PushAsync` | `todos.SaveAsync(item)`: one local transaction; replication follows in the background |
| `PullAsync` when a page opens | Nothing: the replica pulls continuously and pushes as soon as it is online. `SyncAsync(BsyncGoal.Complete, budget)` waits for both when a page needs it |
| `ClientWinsConflictResolver` | `BsyncLastWriteWinsConflictHandler<T>` (latest authoring time wins) or `BsyncClientWinsConflictHandler<T>` |
| Delta tokens per table | A checkpoint per collection, kept by the replica |
| `PushResult.FailedRequests`, `PullResult.LocalExceptions` | `IBsyncCollection<T>.Status`, `GetItemStatusAsync(id)`, `GetIssuesAsync()` and `GetConflictsAsync()` |

## Before you start

- **Server database.** The EF Core authority keeps the feed in the application's own `DbContext`, so it works on the
  provider the application already uses (SQLite, SQL Server, PostgreSQL; MySQL is untested). On SQL Server and
  PostgreSQL the dedicated authorities are faster and can be used instead.
- **Server schema.** The EF Core authority's tables come from the application's model (`modelBuilder.AddBitBsync()`), so
  `dotnet ef migrations add` creates them like any other table. The PostgreSQL and SQL Server authorities can do the
  same through `GetSchemaScript()` and `createSchema: false`.
- **Writes from the server.** Replicas receive a server-side change only when it is published: with
  `BsyncPublishingInterceptor` on the context, a plain `SaveChangesAsync` does it (see
  [step 3](#3-publish-the-servers-own-writes)).
- **Client database.** An app on Bit.Bsqlite keeps its replicas in the same Bsqlite database as its EF Core model:
  `UseBsqlite()` (package `Bit.Bsync.Storage.Bsqlite`) puts Bsync's own `bs_*` tables next to the app's, in the browser
  and in Blazor Hybrid, so the app keeps one local database and one wipe path. They are Bsync's tables, not `DbSet`s:
  queries run over the collection (`QueryAsync` with a predicate, an order and an index). Apps without Bsqlite use
  `UseIndexedDb()` in the browser and `UseSqlite(directory)` on native hosts. See the getting-started guide's
  [Durable storage on Bit.Bsqlite](getting-started.md#durable-storage-on-bitbsqlite-one-database-with-the-app).

## 1. Make the DTO a document

Replace the Datasync base class with `IBsyncEntity` (or derive from `BsyncEntity`), and add the document and the four
protocol messages to the application's source-generated JSON context:

```csharp
public partial class TodoItemDto : IBsyncEntity
{
    public string Id { get; set; } = BsyncIds.NewGuid("D");
    public BsyncHlcTimestamp UpdatedAt { get; set; }
    public bool Deleted { get; set; }

    public string? Title { get; set; }
    public bool IsDone { get; set; }
}

[JsonSerializable(typeof(TodoItemDto))]
[JsonSerializable(typeof(BsyncPullRequest))]
[JsonSerializable(typeof(BsyncPullResult<TodoItemDto>))]
[JsonSerializable(typeof(BsyncPushRequest<TodoItemDto>))]
[JsonSerializable(typeof(BsyncPushResult<TodoItemDto>))]
public partial class AppJsonContext : JsonSerializerContext;
```

An application that chains several contexts into one `JsonSerializerOptions` passes those options to `AddCollection`
instead of a context. The document's `UpdatedAt` is Bsync's clock, not an audit column: keep an application timestamp
under another name if the UI shows one.

## 2. Replace the table controller

Remove the `TableController`, the repository and `AddDatasyncServices`. Give the entity back its own key (Boilerplate's
entities use Guid keys) and map it:

```csharp
public partial class TodoItem
{
    public Guid Id { get; set; }
    [Required] public string? Title { get; set; }
    public bool IsDone { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
}

var todos = new BsyncEntitySet<TodoItemDto, TodoItem>
{
    ScopeOf = t => "user:" + t.UserId,
    AssignScope = (t, scope) => t.UserId = Guid.Parse(scope["user:".Length..]),
    GuidFormat = "D",
};

// AppDbContext.OnModelCreating calls modelBuilder.AddBitBsync(); the next migration adds the bs_* tables.
builder.Services.AddBitBsyncServerServices(bsync => bsync
    .UseEntityFrameworkCore<AppDbContext>()  // or UseSqlServer(connectionString) / UsePostgreSql(dataSource)
    .AddCollection<TodoItemDto>("todos", AppJsonContext.Default, configure: c => c.WithEntityFramework(
        connection => new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options), todos)));

app.MapBitBsyncCollections(new BsyncEndpointOptions
{
    SupportedSchemas = new HashSet<string> { "todos-v1" },
    ResolveScope = http => "user:" + http.User.GetUserId(),
}, group => group.Add<TodoItemDto>("todos"), "api/v1/sync/user")
   .RequireAuthorization(AuthPolicies.PRIVILEGED_ACCESS, AppFeatures.Todo.Todo_Manage_Self);
```

The write handler only reads and writes rows of the caller's scope, and removes the row when a document is deleted.
`AssignScope` sets the scope of new rows, and runs again when a document changed the scope of a new or existing row, so it
should set the scope and nothing else; a write that would still leave the row in another scope is `forbidden`. Members are
copied by name; the key, values generated on updates and concurrency tokens (such as Boilerplate's `long Version`) are never
written from a document. List members the application maintains itself, such as `TenantId` or audit timestamps, in
`IgnoredMembers`. The handler creates its `DbContext` from the connection with the factory above, so give that context what
its tenant query filters need, and leave out filters that hide archived or soft-deleted rows. Tenant-scoped collections map under their own prefix
with their own `ResolveScope` (see the README's [Collections, scopes and JSON](../README.md#collections-scopes-and-json)).

## 3. Publish the server's own writes

`TodoItemController` and any other server code that changes `TodoItems` keeps calling `SaveChangesAsync`. Add the
publishing interceptor to the application's context once, and replicas receive each change in the save's transaction:

```csharp
services.AddDbContextFactory<AppDbContext>((sp, options) => options
    .UseSqlite(connectionString)
    .AddInterceptors(new BsyncPublishingInterceptor(() =>
        [BsyncProjection.For(todos, (IBsyncPublisher<TodoItemDto>)sp.GetRequiredService<IBsyncAuthority<TodoItemDto>>())])));
```

Replicated writes and explicit `SaveChangesAndPublishAsync` calls are not published a second time. Publishing is
asynchronous, so a synchronous `SaveChanges` of a synchronized row throws. With a retrying execution strategy, save
inside `dbContext.Database.CreateExecutionStrategy().ExecuteAsync`.

## 4. Replace the offline database on the client

Remove `AppOfflineDbContext`, its migrations, its compiled model and the Datasync client package. Keep the app's
Bit.Bsqlite registration (`AddBitBsqliteServices(... .AddDatabase("app.db"))`) for its own data, and register the
collection in that database:

```csharp
builder.Services.AddBitBsyncServices(bsync => bsync
    .UseHttp(serverAddress, sp => sp.GetRequiredService<HttpClient>())   // the app's handler chain: auth refresh, retry
    .UseBsqlite()                                                         // the app's Bsqlite database, browser and Hybrid
    .UseAccount((sp, ct) => GetSignedInUserIdAsync(sp, ct))
    .AddCollection<TodoItemDto>("todos", AppJsonContext.Default, schemaId: "todos-v1",
        configure: o => o with { ConflictHandler = new BsyncLastWriteWinsConflictHandler<TodoItemDto>() },
        routePrefix: "api/v1/sync/user"));
```

An app without Bit.Bsqlite uses `.UseIndexedDb()` (Bit.Bsync.Storage.IndexedDb) in the browser and `.UseSqlite(appDataDirectory)`
(Bit.Bsync.Storage.Sqlite) on native hosts instead. With `UseBsqlite`, Bsync's tables are named `bs_*` and keep their schema
version in a row of their own (`PRAGMA user_version` stays the app's): the app's EF Core model must not name tables `bs_*`, and should create its schema with
migrations (Bsqlite's default) rather than `EnsureCreatedAsync`, which does nothing in a database that already has tables.

Pages inject `IBsyncCollection<TodoItemDto>`:

```csharp
var items = await todos.QueryAsync(new BsyncQuery<TodoItemDto> { Where = t => !t.IsDone, Limit = 500 });
await todos.SaveAsync(item);          // add or edit; works offline
await todos.DeleteAsync(item.Id);
```

`SyncService`, its timeouts and the push after every write go away. To show progress or wait for the server (before
sign-out, for example), call `todos.SyncAsync(BsyncGoal.Complete, TimeSpan.FromSeconds(10))`. A write the server
refused, or a conflict a handler could not settle, shows up in `GetIssuesAsync` and `GetConflictsAsync` rather than as
an exception; the snack bar that reported pushed operations can read `Status`.

On Blazor Server and during prerendering there is no replica: register the server-connected collection
(`AddServerSyncCollection`), which reads and writes the authority as each circuit's own user. It replaces the single
`App_Data/AppOffline.db` file that every circuit shared.

## 5. Data already on devices and servers

- **Server rows.** Datasync's columns (`byte[] Version`, `UpdatedAt`, `Deleted`) are no longer used. Delete the rows it
  soft-deleted (`Deleted = true`) and drop the columns in a migration, or keep them and list them in `IgnoredMembers`.
  Then publish the existing rows once, per scope, so replicas can pull them:

  ```csharp
  foreach (var owner in await db.TodoItems.Select(t => t.UserId).Distinct().ToListAsync())
  {
      var rows = await db.TodoItems.Where(t => t.UserId == owner).ToListAsync();
      await publisher.ReplaceScopeAsync("user:" + owner, rows.Select(t => todos.Document(db, t)).ToList());
  }
  ```

- **Ids.** Bsync keeps a Guid key's string form in `GuidFormat`. Choose the form the existing ids already use (Datasync
  ids written as 32 digits are `"N"`); a replica that sends another form is refused, so a row never appears under two
  ids.
- **Devices.** A device that upgrades has a Datasync offline database and an empty Bsync replica. Rows that were
  pushed come back with the first pull. Rows still in the toolkit's operations queue were never pushed: before deleting
  the old database, read those rows and save them into the collection (`SaveAsync`), which queues them for upload under
  Bsync. If the old database cannot be opened, deleting it loses only those unpushed changes.
- **`bit migration --offline`.** Not needed any more: the replica's schema belongs to the library and upgrades in place
  on first open. A change to the document's shape is a schema change of the collection: see the guide's
  [Schema roll-outs](guide.md#7-schema-roll-outs).
- **Clearing app files.** Replace the `AppOfflineDbContext` deletion in DevTools' "clear app files" with
  `session.DeleteReplicaAsync(account)` (one collection) or the coordinator's `DeleteReplicasAsync(account)` (every
  collection of the account), after an attempt to finish the upload with `SyncAsync(BsyncGoal.Complete, budget)`. With
  `UseBsqlite`, deleting the app's whole database (`BsqliteDatabase.DeleteAsync()`) also removes every replica, once
  the sessions are stopped (`StopAsync`) so Bsync has let go of the file.

## 6. Sign-in and sign-out

Datasync kept one offline database per device; Bsync keeps a replica per account (`UseAccount`). When a user signs out,
finish the upload, then keep the replica (other accounts never see it) or delete it. When another user signs in on the
same device, the collection switches to that user's replica, and any sync still running for the previous user is
abandoned. See [Accounts on a shared device](../README.md#accounts-on-a-shared-device).

## Checklist

- [ ] The authority's tables exist (a migration after `modelBuilder.AddBitBsync()`, or the authority's schema script).
- [ ] Every DTO is an `IBsyncEntity` in the JSON context with its four protocol messages.
- [ ] Every table controller is a collection with an entity set; the endpoints have the app's authorization policies.
- [ ] Every context that writes a synchronized entity has `BsyncPublishingInterceptor` (or saves with `SaveChangesAndPublishAsync`).
- [ ] Existing rows are published per scope; soft-deleted rows are purged.
- [ ] The offline `DbContext`, its migrations and `SyncService` are removed; pages use `IBsyncCollection<T>`.
- [ ] Unpushed Datasync operations are imported or knowingly dropped on upgrade.
- [ ] Sign-out finishes the upload and keeps or deletes the account's replica.
