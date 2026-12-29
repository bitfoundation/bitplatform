using System.Data.Common;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// D9 and O3 on the EF Core authority (O1) on SQLite: the authority's tables are in one context's model and the
/// application's notes in another, on the same database file.
/// </summary>
[TestClass]
public sealed class EntityFrameworkSqliteTests : EntityFrameworkConformance
{
    private EntityFrameworkSqliteFile _file = null!;

    protected override async Task CreateDatabaseAsync()
    {
        _file = new EntityFrameworkSqliteFile();
        await _file.CreateTablesAsync();
    }

    protected override Task DropDatabaseAsync()
    {
        _file.Dispose();
        return Task.CompletedTask;
    }

    protected override async Task<IBsyncAuthority<Note>> AuthorityAsync(IBsyncWriteHandler<Note>? handler) =>
        await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = _file.Create,
            DocumentType = NoteJsonContext.Default.Note,
            Collection = "notes",
            WriteHandler = handler,
        });

    protected override DbContextOptions<NoteDb> Options(DbConnection? connection = null) =>
        connection is null
            ? new DbContextOptionsBuilder<NoteDb>().UseSqlite(_file.ConnectionString).Options
            : new DbContextOptionsBuilder<NoteDb>().UseSqlite(connection).Options;

    [TestMethod(DisplayName = "#16054: the application's own saves are announced once they are committed, to this process and through the relay")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task OwnSavesAreRelayed(bool intercepted)
    {
        var relay = new RecordingRelay();
        await using var authority = await RelayedAsync(relay);
        var heard = new List<string>();
        authority.Committed += commit => heard.Add(commit.Scope);
        var projection = BsyncProjection.For(Rows, authority);
        await using var db = new NoteDb(intercepted ? Intercepted(new BsyncPublishingInterceptor(projection)) : Options());
        Task<int> Save() => intercepted ? db.SaveChangesAsync() : db.SaveChangesAndPublishAsync(projection);
        db.Notes.Add(new NoteRow { Id = "r", Tenant = "team", Title = "saved" });
        await Save();
        Assert.AreSequenceEqual(["notes/team"], relay.Published);
        Assert.AreSequenceEqual(["team"], heard);

        // In the application's own transaction only the application knows when it commits.
        await using var transaction = await db.Database.BeginTransactionAsync();
        db.Notes.Add(new NoteRow { Id = "s", Tenant = "team", Title = "not committed yet" });
        await Save();
        Assert.HasCount(1, relay.Published);
        await transaction.CommitAsync();
    }

    [TestMethod(DisplayName = "#16054: a commit relay that cannot subscribe leaves the poll running, and is tried again")]
    public async Task FailingRelayLeavesThePoll()
    {
        var relay = new RecordingRelay { Refuse = true };
        await using var authority = await RelayedAsync(relay, TimeSpan.FromMilliseconds(50));
        await using var other = await RelayedAsync(new RecordingRelay());
        var heard = new System.Collections.Concurrent.ConcurrentQueue<string>();
        authority.Committed += commit => heard.Enqueue(commit.Scope);
        for (var i = 0; heard.IsEmpty; i++)
        {
            Assert.IsLessThan(100, i, "The poll does not run.");
            await other.UpsertAsync("team", new Note { Id = "n" + i });
            await Task.Delay(50);
        }

        relay.Refuse = false;
        authority.Committed += _ => { };
        Assert.AreEqual(1, relay.Subscriptions);
    }

    [TestMethod(DisplayName = "#16054: a commit the application reports is relayed with or without ids; one from another process is not sent on")]
    public async Task ReportedCommitsAreRelayedByOrigin()
    {
        var relay = new RecordingRelay();
        await using var authority = await RelayedAsync(relay);
        var heard = new List<BsyncAuthorityCommit>();
        authority.Committed += heard.Add;
        authority.NotifyCommitted(new BsyncAuthorityCommit("rebuilt", []));
        authority.NotifyCommitted(new BsyncAuthorityCommit("written", ["n1"]));
        authority.NotifyCommitted(new BsyncAuthorityCommit("bridged", ["n2"]) { IsRemote = true });
        Assert.AreSequenceEqual(["notes/rebuilt", "notes/written"], relay.Published);

        // What the relay reports keeps its origin, so a subscriber that passes it to another authority does not send it on.
        relay.Committed!("elsewhere");
        Assert.AreSequenceEqual(["rebuilt", "written", "bridged", "elsewhere"], heard.Select(commit => commit.Scope));
        Assert.AreSequenceEqual([false, false, true, true], heard.Select(commit => commit.IsRemote));
        Assert.HasCount(2, relay.Published);
    }

    private Task<BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>> RelayedAsync(IBsyncCommitRelay relay, TimeSpan poll = default) =>
        BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = _file.Create,
            DocumentType = NoteJsonContext.Default.Note,
            Collection = "notes",
            CommitRelay = relay,
            CommitPollInterval = poll,
        });

    private sealed class RecordingRelay : IBsyncCommitRelay
    {
        public List<string> Published { get; } = [];

        public bool Refuse { get; set; }

        public int Subscriptions { get; private set; }

        public Action<string>? Committed { get; private set; }

        public void Publish(string collection, string scope) => Published.Add($"{collection}/{scope}");

        public IDisposable Subscribe(string collection, Action<string> committed)
        {
            if (Refuse)
            {
                throw new InvalidOperationException("The message bus is down.");
            }

            Subscriptions++;
            Committed = committed;
            return new MemoryStream();
        }
    }

    [TestMethod(DisplayName = "D8 A3: when computing the readers of a handler's canonical document fails, the handler's own writes roll back with the rejected operation")]
    public async Task RejectedCanonicalDocumentRollsBackHandlerWrites()
    {
        await using var connection = new SqliteConnection(_file.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE marker (id TEXT)";
        await command.ExecuteNonQueryAsync();
        var authority = await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = _file.Create,
            DocumentType = NoteJsonContext.Default.Note,
            WriteHandler = new MarkerHandler(),
            PrincipalKey = _ => "alice",
            Readers = n => n.Title == "canonical" ? throw new InvalidOperationException("Bad canonical projection") : ["alice"],
        });
        var document = new Note { Id = "d", Title = "input", UpdatedAt = new BsyncHlcTimestamp(1000, 0, "n") };

        var outcome = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("op", "d", null, document)]))).Outcomes.Single();

        Assert.AreEqual(BsyncPushOutcomeKind.Rejected, outcome.Kind);
        Assert.AreEqual(BsyncPushErrorCodes.ServerError, outcome.ErrorCode);
        Assert.IsEmpty(await authority.ListAsync(BsyncCallContext.Anonymous, 10));
        command.CommandText = "SELECT COUNT(*) FROM marker";
        Assert.AreEqual(0L, (long)(await command.ExecuteScalarAsync())!, "The handler's insert committed although the operation was rejected.");
    }

    [TestMethod(DisplayName = "D9 A3: SQLITE_BUSY and SQLITE_LOCKED while the write handler saves are transient, though the provider does not say so")]
    [DataRow(5)]
    [DataRow(6)]
    public async Task BusyDatabaseWhileTheHandlerSavesIsRetryable(int code)
    {
        var fault = new FailingInsert(new SqliteException("database is locked", code));
        var authority = await AuthorityAsync(new BsyncEntityFrameworkWriteHandler<Note, NoteRow, NoteDb>(connection => new NoteDb(new DbContextOptionsBuilder<NoteDb>(Options(connection)).AddInterceptors(fault).Options), Rows));
        await using var _ = (IAsyncDisposable)authority;
        var document = new Note { Id = "d", UpdatedAt = new BsyncHlcTimestamp(1000, 0, "n") };

        var error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("op", "d", null, document)])));

        Assert.AreEqual((BsyncErrorCodes.Unavailable, true), (error.ErrorCode, error.IsTransient));
    }

    private sealed class Folder
    {
        public string Id { get; set; } = string.Empty;

        public string Tenant { get; set; } = string.Empty;
    }

    /// <summary>A row whose scope is that of the folder it is in, which the document names (its body).</summary>
    private sealed class FiledRow
    {
        public string Id { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        public string Body { get; set; } = string.Empty;

        public Folder? Folder { get; set; }
    }

    private sealed class FiledDb(DbContextOptions<FiledDb> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Folder>().ToTable("folders");
            modelBuilder.Entity<FiledRow>(row =>
            {
                row.ToTable("filed_rows");
                row.HasOne(r => r.Folder).WithMany().HasForeignKey(r => r.Body);
                row.Navigation(r => r.Folder).AutoInclude();
            });
        }
    }

    [TestMethod(DisplayName = "D9: a scope read through a navigation is the one of the row as saved: moves within the scope are accepted, others refused")]
    public async Task ScopeOfANavigationIsChecked()
    {
        await using var db = new FiledDb(new DbContextOptionsBuilder<FiledDb>().UseSqlite(_file.ConnectionString).Options);
        await db.Database.ExecuteSqlRawAsync(db.Database.GenerateCreateScript());
        db.AddRange(new Folder { Id = "a", Tenant = "team" }, new Folder { Id = "b", Tenant = "team" }, new Folder { Id = "x", Tenant = "other" });
        await db.SaveChangesAsync();
        var set = new BsyncEntitySet<Note, FiledRow> { ScopeOf = row => row.Folder!.Tenant };
        var authority = await AuthorityAsync(new BsyncEntityFrameworkWriteHandler<Note, FiledRow, FiledDb>(connection => new FiledDb(new DbContextOptionsBuilder<FiledDb>().UseSqlite(connection).Options), set));
        await using var _ = (IAsyncDisposable)authority;
        var team = new BsyncCallContext(new System.Security.Claims.ClaimsPrincipal(), "team");
        async Task<BsyncPushOutcome<Note>> Push(string operation, string id, long? version, string folder) =>
            (await authority.PushAsync(team, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>(operation, id, version, new Note { Id = id, Body = folder, UpdatedAt = new BsyncHlcTimestamp(1000, 0, "n") })]))).Outcomes.Single();

        var planted = await Push("o1", "n1", null, "x");
        var created = await Push("o2", "n2", null, "a");
        var within = await Push("o3", "n2", created.Version, "b");
        var outside = await Push("o4", "n2", within.Version, "x");

        Assert.AreEqual((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.Forbidden), (planted.Kind, planted.ErrorCode));
        Assert.AreEqual((BsyncPushOutcomeKind.Accepted, null), (created.Kind, created.ErrorCode));
        Assert.AreEqual((BsyncPushOutcomeKind.Accepted, null), (within.Kind, within.ErrorCode));
        Assert.AreEqual((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.Forbidden), (outside.Kind, outside.ErrorCode));
        Assert.AreEqual("b", (await db.Set<FiledRow>().AsNoTracking().SingleAsync()).Body);
    }

    /// <summary>Writes a marker row in the authority's transaction and accepts a canonical document with another title.</summary>
    private sealed class MarkerHandler : IBsyncWriteHandler<Note>
    {
        public async ValueTask<BsyncWriteDecision<Note>> HandleAsync(BsyncWriteContext<Note> write, CancellationToken cancellationToken)
        {
            await using var command = write.Connection!.CreateCommand();
            command.Transaction = write.Transaction;
            command.CommandText = "INSERT INTO marker VALUES ('d')";
            await command.ExecuteNonQueryAsync(cancellationToken);
            write.Submitted.Title = "canonical";
            return BsyncWriteDecision<Note>.Accept(write.Submitted);
        }
    }
}
