using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;

namespace Bit.Bsync.Tests.PostgreSql;

/// <summary>
/// D8 (ADR-014 on PostgreSQL): the write handler runs in the authority's transaction next to the application's own table,
/// with the same contract as on SQL Server, and pushes enlist in a caller's transaction.
/// </summary>
[TestClass]
public sealed class PostgreSqlWriteHandlerTests
{
    private PostgresDatabase _database = null!;

    [TestInitialize]

    public async Task InitializeAsync()
    {
        _database = await PostgresDatabase.CreateAsync();
        await ExecuteAsync("CREATE TABLE notes_domain (id text NOT NULL PRIMARY KEY, title text NOT NULL, title_length int NOT NULL, deleted boolean NOT NULL)");
    }

    [TestCleanup]

    public async Task DisposeAsync() => await _database.DisposeAsync();

    private Task<BsyncPostgreSqlSyncAuthority<Note>> AuthorityAsync(DomainHandler? handler) =>
        _database.AuthorityAsync(configure: o => new()
        {
            DataSource = o.DataSource,
            DocumentType = o.DocumentType,
            Collection = o.Collection,
            PhysicalClock = o.PhysicalClock,
            WriteHandler = handler,
        });

    private static Note Stamped(string id, string title) =>
        new() { Id = id, Title = title, UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") };

    private static TestReplica Replica(IBsyncAuthority<Note> authority, string node) =>
        new(InMemorySyncServerRef.Create(), node, physicalClock: BsyncSystemPhysicalClock.Instance, transport: _ => new BsyncInProcessTransport<Note>(authority));

    private Task<long> DomainRowsAsync() => ScalarAsync("SELECT count(*) FROM notes_domain");

    [TestMethod(DisplayName = "D8 A3: when computing the readers of the handler's canonical document fails, the handler's domain write rolls back with the rejected operation")]
    public async Task RejectedCanonicalDocumentRollsBackHandlerWrites()
    {
        await using var authority = await _database.AuthorityAsync(configure: o => new()
        {
            DataSource = o.DataSource,
            DocumentType = o.DocumentType,
            Collection = o.Collection,
            PhysicalClock = o.PhysicalClock,
            WriteHandler = new DomainHandler(),
            PrincipalKey = _ => "alice",
            Readers = n => n.Body.StartsWith("length", StringComparison.Ordinal) ? throw new InvalidOperationException("Bad canonical projection") : ["alice"],
        });

        var outcomes = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>(
        [
            new BsyncPushOperation<Note>("o1", "n1", null, Stamped("n1", "rejected")),
        ]))).Outcomes;

        Assert.AreEqual(BsyncPushOutcomeKind.Rejected, outcomes.Single().Kind);
        Assert.AreEqual(BsyncPushErrorCodes.ServerError, outcomes.Single().ErrorCode);
        Assert.AreEqual(0, await DomainRowsAsync(), "The handler's domain write committed although the operation was rejected.");
        Assert.AreEqual(0, await ScalarAsync("SELECT count(*) FROM bs_documents"));
    }

    [TestMethod(DisplayName = "D8 ADR-014 I18: the handler writes the application's table and returns a canonical document in the same transaction")]
    public async Task HandlerWritesDomainAndCanonicalDocument()
    {
        await using var authority = await AuthorityAsync(new DomainHandler());

        var outcome = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "n1", null, Stamped("n1", "hello"))]))).Outcomes.Single();

        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, outcome.Kind);
        Assert.AreEqual("length 5", outcome.Document!.Body); // recomputed by the server
        Assert.AreEqual("length 5", (await authority.GetAsync(BsyncCallContext.Anonymous, "n1"))!.Document.Body);
        Assert.AreEqual(5, await ScalarAsync("SELECT CAST(title_length AS bigint) FROM notes_domain WHERE id = 'n1'"));
    }

    [TestMethod(DisplayName = "D8 ADR-014 I01: a caller's transaction commits the domain write and the feed together, or rolls back both")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task CallerTransactionDecidesBoth(bool commit)
    {
        await using var authority = await AuthorityAsync(new DomainHandler());
        await using var connection = await _database.DataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var audit = new NpgsqlCommand("INSERT INTO notes_domain (id, title, title_length, deleted) VALUES ('audit', 'by the app', 0, false)", connection, transaction))
        {
            await audit.ExecuteNonQueryAsync(); // the application's own write in its transaction (for example EF Core SaveChanges)
        }

        var outcome = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "n1", null, Stamped("n1", "hi"))]), transaction)).Outcomes.Single();
        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, outcome.Kind);
        Assert.IsNotNull(transaction.Connection); // the authority did not end the caller's transaction

        if (commit)
        {
            await transaction.CommitAsync();
        }
        else
        {
            await transaction.RollbackAsync();
        }

        Assert.AreEqual(commit ? 2 : 0, await DomainRowsAsync());
        Assert.AreEqual(commit, await authority.GetAsync(BsyncCallContext.Anonymous, "n1") is not null);
        Assert.AreEqual(commit ? 1 : 0, await ScalarAsync("SELECT count(*) FROM bs_receipts"));
        Assert.AreEqual(commit ? 1 : 0, await authority.GetHighestVersionAsync("default"));
    }

    [TestMethod(DisplayName = "D8 ADR-014 I01 I04: an infrastructure failure after the handler wrote leaves no feed row, receipt or domain write, and the retry applies once")]
    public async Task FailureAfterHandlerCommitsNothing()
    {
        var handler = new DomainHandler { FailAfterWriting = true };
        await using var authority = await AuthorityAsync(handler);
        var client = Replica(authority, "c");
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "once" });

        await Assert.ThrowsExactlyAsync<IOException>(() => client.Engine.SyncAsync());
        Assert.AreEqual(0, await DomainRowsAsync());
        Assert.AreEqual(0, await ScalarAsync("SELECT count(*) FROM bs_documents"));
        Assert.AreEqual(0, await ScalarAsync("SELECT count(*) FROM bs_receipts"));

        handler.FailAfterWriting = false;
        var result = await client.Engine.SyncAsync();

        Assert.IsTrue(result.IsComplete);
        Assert.AreEqual(1, await DomainRowsAsync());
        Assert.AreEqual(1, await authority.GetHighestVersionAsync("default"));
    }

    [TestMethod(DisplayName = "D8 A3: a handler that throws rejects its operation with server-error and keeps none of its writes; the rest of the batch commits")]
    public async Task ThrowingHandlerRejectsOneOperation()
    {
        await using var authority = await AuthorityAsync(new DomainHandler { ThrowOnBug = true });

        var outcomes = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>(
        [
            new BsyncPushOperation<Note>("o1", "n1", null, Stamped("n1", "first")),
            new BsyncPushOperation<Note>("o2", "n2", null, Stamped("n2", "bug")),
            new BsyncPushOperation<Note>("o3", "n3", null, Stamped("n3", "third")),
        ]))).Outcomes;

        Assert.AreSequenceEqual([BsyncPushOutcomeKind.Accepted, BsyncPushOutcomeKind.Rejected, BsyncPushOutcomeKind.Accepted], outcomes.Select(o => o.Kind));
        Assert.AreEqual(BsyncPushErrorCodes.ServerError, outcomes[1].ErrorCode);
        Assert.AreEqual(2, await DomainRowsAsync()); // n2's domain write was rolled back with its savepoint
        Assert.IsNull(await authority.GetAsync(BsyncCallContext.Anonymous, "n2"));
    }

    [TestMethod(DisplayName = "D8 ADR-014 I04 I11: a duplicate operation id replays the stored outcome without calling the handler again")]
    public async Task ReplayDoesNotCallHandler()
    {
        var handler = new DomainHandler();
        await using var authority = await AuthorityAsync(handler);
        var operation = new BsyncPushOperation<Note>("o1", "n1", null, Stamped("n1", "x"));

        var first = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]))).Outcomes.Single();
        var replay = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]))).Outcomes.Single();

        Assert.AreEqual(1, handler.Calls);
        Assert.IsTrue(replay.IsDuplicate);
        Assert.AreEqual(first.Version, replay.Version);
        Assert.AreEqual("length 1", replay.Document!.Body); // the canonical document, from the receipt
    }

    [TestMethod(DisplayName = "D8 ADR-014 I19 C5: a handler rejection parks only that record, keeps its code and arguments (also on replay), and undoes its domain write")]
    public async Task RejectionParksOnlyThatRecord()
    {
        var handler = new DomainHandler();
        await using var authority = await AuthorityAsync(handler);
        var client = Replica(authority, "c");
        await client.Engine.WriteAsync(new Note { Id = "bad", Title = "forbidden" });
        await client.Engine.WriteAsync(new Note { Id = "good", Title = "fine" });

        var result = await client.Engine.SyncAsync();
        var replayed = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([client.Transport.PushLog.SelectMany(p => p.Operations).Single(o => o.DocumentId == "bad")]))).Outcomes.Single();

        Assert.AreEqual(1, result.Rejected);
        Assert.AreEqual("title-forbidden", (await client.RecordAsync("bad")).Rejection!.ErrorCode);
        Assert.IsFalse((await client.RecordAsync("good")).IsDirty);
        Assert.AreEqual(1, await DomainRowsAsync()); // the rejected write's domain row was rolled back
        Assert.AreEqual(("title-forbidden", true), (replayed.ErrorCode, replayed.IsDuplicate));
        Assert.AreEqual("forbidden", replayed.Arguments!["title"]); // from the receipt
        Assert.AreEqual(2, handler.Calls);
    }

    [TestMethod(DisplayName = "D8 A3: a handler answering an error code longer than 256 characters rejects with server-error, keeps none of its writes, and the rest of the batch commits")]
    public async Task OverlongErrorCodeRejectsWithServerError()
    {
        var handler = new DomainHandler();
        await using var authority = await AuthorityAsync(handler);
        var operations = new[]
        {
            new BsyncPushOperation<Note>("o1", "n1", null, Stamped("n1", "fine")),
            new BsyncPushOperation<Note>("o2", "n2", null, Stamped("n2", "long-code")),
            new BsyncPushOperation<Note>("o3", "n3", null, Stamped("n3", "long-retry")),
        };

        var outcomes = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>(operations))).Outcomes;
        var replay = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operations[1]]))).Outcomes.Single();

        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, outcomes[0].Kind);
        Assert.AreEqual((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.ServerError), (outcomes[1].Kind, outcomes[1].ErrorCode));
        Assert.AreEqual((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.ServerError), (outcomes[2].Kind, outcomes[2].ErrorCode));
        Assert.AreEqual((BsyncPushErrorCodes.ServerError, true), (replay.ErrorCode, replay.IsDuplicate));
        Assert.AreEqual(1, await DomainRowsAsync()); // only the accepted write's domain row
        Assert.AreEqual(3, handler.Calls);
    }

    [TestMethod(DisplayName = "D8 ADR-014 I04: retry-later stores no receipt, so the same operation is decided once the condition clears")]
    public async Task RetryLaterStoresNoReceipt()
    {
        var handler = new DomainHandler { Busy = true };
        await using var authority = await AuthorityAsync(handler);
        var operation = new BsyncPushOperation<Note>("o1", "n1", null, Stamped("n1", "x"));

        var later = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]))).Outcomes.Single();
        Assert.AreEqual(0, await ScalarAsync("SELECT count(*) FROM bs_receipts"));
        Assert.AreEqual(0, await DomainRowsAsync());
        handler.Busy = false;
        var accepted = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]))).Outcomes.Single();

        Assert.AreEqual((BsyncPushOutcomeKind.RetryLater, "busy"), (later.Kind, later.ErrorCode));
        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, accepted.Kind);
        Assert.IsFalse(accepted.IsDuplicate);
        Assert.AreEqual(1, accepted.Version); // the undecided attempt used no version
    }

    [TestMethod(DisplayName = "D8 ADR-014 I05 I19: when a group member is rejected by the handler, the other members' domain writes roll back too")]
    public async Task GroupRollsBackHandlerWrites()
    {
        await using var authority = await AuthorityAsync(new DomainHandler());

        var outcomes = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>(
        [
            new BsyncPushOperation<Note>("g1", "order", null, Stamped("order", "fine")) { Group = "grp", GroupSize = 2 },
            new BsyncPushOperation<Note>("g2", "line", null, Stamped("line", "forbidden")) { Group = "grp", GroupSize = 2 },
        ]))).Outcomes;

        Assert.AreEqual((BsyncPushOutcomeKind.RetryLater, BsyncPushErrorCodes.GroupAborted), (outcomes[0].Kind, outcomes[0].ErrorCode));
        Assert.AreEqual("title-forbidden", outcomes[1].ErrorCode);
        Assert.AreEqual(0, await DomainRowsAsync());
        Assert.AreEqual(0, await authority.GetHighestVersionAsync("default"));
    }

    [TestMethod(DisplayName = "P5: an accepted receipt keeps no copy of a document stored as submitted; the replay still returns it")]
    public async Task AcceptedReceiptKeepsNoDocumentCopy()
    {
        await using var authority = await AuthorityAsync(null);
        var operation = new BsyncPushOperation<Note>("o1", "n1", null, Stamped("n1", "plain"));

        await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]));
        var replay = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]))).Outcomes.Single();

        Assert.AreEqual(1, await ScalarAsync("SELECT count(*) FROM bs_receipts WHERE document IS NULL"));
        Assert.IsTrue(replay.IsDuplicate);
        Assert.AreEqual("plain", replay.Document!.Title);
    }

    [TestMethod(DisplayName = "O5: AcquirePublicationLockAsync holds the feed in the caller's transaction, so a push waits for it")]
    public async Task PublicationLockBlocksPush()
    {
        await using var authority = await AuthorityAsync(null);
        await using var connection = await _database.DataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await authority.AcquirePublicationLockAsync("default", transaction);

        var push = authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "n1", null, Stamped("n1", "x"))]));
        await Task.Delay(300);
        Assert.IsFalse(push.IsCompleted);

        await transaction.CommitAsync();
        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, (await push).Outcomes.Single().Kind);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = await _database.DataSource.OpenConnectionAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<long> ScalarAsync(string sql)
    {
        await using var connection = await _database.DataSource.OpenConnectionAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Recomputes <see cref="Note.Body"/>, mirrors the note into notes_domain, and rejects one title.</summary>
    private sealed class DomainHandler : IBsyncWriteHandler<Note>
    {
        private int _calls;

        public int Calls => _calls;

        /// <summary>An infrastructure-like failure (I/O): the whole push fails and is retried.</summary>
        public bool FailAfterWriting { get; set; }

        /// <summary>A bug in the handler for titles "bug" (A3): that operation is rejected, the rest commits.</summary>
        public bool ThrowOnBug { get; set; }

        public bool Busy { get; set; }

        public async ValueTask<BsyncWriteDecision<Note>> HandleAsync(BsyncWriteContext<Note> write, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _calls);
            var note = write.Submitted;
            await using (var upsert = new NpgsqlCommand(
                """
                INSERT INTO notes_domain (id, title, title_length, deleted) VALUES ($1, $2, $3, $4)
                ON CONFLICT (id) DO UPDATE SET title = excluded.title, title_length = excluded.title_length, deleted = excluded.deleted
                """,
                (NpgsqlConnection)write.Connection!,
                (NpgsqlTransaction)write.Transaction!))
            {
                upsert.Parameters.Add(new() { Value = note.Id });
                upsert.Parameters.Add(new() { Value = note.Title });
                upsert.Parameters.Add(new() { Value = note.Title.Length });
                upsert.Parameters.Add(new() { Value = note.Deleted });
                await upsert.ExecuteNonQueryAsync(cancellationToken);
            }

            if (FailAfterWriting)
            {
                throw new IOException("The connection failed after the handler wrote.");
            }

            if (ThrowOnBug && note.Title == "bug")
            {
                throw new InvalidOperationException("A bug in the handler, after it wrote.");
            }

            if (Busy)
            {
                return BsyncWriteDecision<Note>.RetryLater("busy");
            }

            if (note.Title == "long-code")
            {
                return BsyncWriteDecision<Note>.Reject(new string('x', 300));
            }

            if (note.Title == "long-retry")
            {
                return BsyncWriteDecision<Note>.RetryLater(new string('y', 300));
            }

            if (note.Title == "forbidden")
            {
                return BsyncWriteDecision<Note>.Reject("title-forbidden", new Dictionary<string, string> { ["title"] = note.Title }, "This title is not allowed.");
            }

            note.Body = $"length {note.Title.Length}";
            return BsyncWriteDecision<Note>.Accept(note);
        }
    }
}
