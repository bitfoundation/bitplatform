using Bit.Bsync.Tests.TestSupport;
using Microsoft.Data.SqlClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

/// <summary>
/// ADR-014: the write handler runs in the authority's transaction next to the application's own table, and writes
/// enlist in a caller's transaction.
/// </summary>
[TestClass]
public sealed class SqlServerWriteHandlerTests
{
    private SqlServerDatabase _database = null!;

    [TestInitialize]

    public async Task InitializeAsync()
    {
        _database = await SqlServerDatabase.CreateAsync();
        await _database.ExecuteAsync("CREATE TABLE dbo.notes_domain (id nvarchar(256) NOT NULL PRIMARY KEY, title nvarchar(max) NOT NULL, title_length int NOT NULL, deleted bit NOT NULL)");
    }

    [TestCleanup]

    public async Task DisposeAsync() => await _database.DisposeAsync();

    private Task<BsyncSqlServerSyncAuthority<Note>> AuthorityAsync(DomainHandler handler) =>
        _database.AuthorityAsync(configure: o => new()
        {
            ConnectionString = o.ConnectionString,
            DocumentType = o.DocumentType,
            Collection = o.Collection,
            PhysicalClock = o.PhysicalClock,
            WriteHandler = handler,
        });

    private static Note Stamped(string id, string title) =>
        new() { Id = id, Title = title, UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") };

    private static TestReplica Replica(IBsyncAuthority<Note> authority, string node) =>
        new(InMemorySyncServerRef.Create(), node, physicalClock: BsyncSystemPhysicalClock.Instance, transport: _ => new BsyncInProcessTransport<Note>(authority));

    private Task<long> DomainRowsAsync() => _database.ScalarAsync("SELECT count(*) FROM dbo.notes_domain");

    [TestMethod(DisplayName = "D8 A3: when computing the readers of the handler's canonical document fails, the handler's domain write rolls back with the rejected operation")]
    public async Task RejectedCanonicalDocumentRollsBackHandlerWrites()
    {
        await using var authority = await _database.AuthorityAsync(configure: o => new()
        {
            ConnectionString = o.ConnectionString,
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
        Assert.AreEqual(0, await _database.ScalarAsync("SELECT count(*) FROM bsync.documents"));
    }

    [TestMethod(DisplayName = "ADR-014 I18: the handler writes the application's table and returns a canonical document in the same transaction")]
    public async Task HandlerWritesDomainAndCanonicalDocument()
    {
        var handler = new DomainHandler();
        await using var authority = await AuthorityAsync(handler);

        var outcome = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "n1", null, Stamped("n1", "hello"))]))).Outcomes.Single();

        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, outcome.Kind);
        Assert.AreEqual("length 5", outcome.Document!.Body); // recomputed by the server
        Assert.AreEqual("length 5", (await authority.GetAsync(BsyncCallContext.Anonymous, "n1"))!.Document.Body);
        Assert.AreEqual(5, await _database.ScalarAsync("SELECT title_length FROM dbo.notes_domain WHERE id = 'n1'"));
    }

    [TestMethod(DisplayName = "ADR-014 I01: a caller's transaction commits the domain write and the feed together, or rolls back both")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task CallerTransactionDecidesBoth(bool commit)
    {
        await using var authority = await AuthorityAsync(new DomainHandler());
        await using var connection = await _database.OpenAsync();
        await using var transaction = connection.BeginTransaction();
        await using (var audit = new SqlCommand("INSERT INTO dbo.notes_domain (id, title, title_length, deleted) VALUES ('audit', 'by the app', 0, 0)", connection, transaction))
        {
            await audit.ExecuteNonQueryAsync(); // the application's own write in its transaction (for example EF Core SaveChanges)
        }

        var outcome = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "n1", null, Stamped("n1", "hi"))]), transaction)).Outcomes.Single();
        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, outcome.Kind);
        Assert.IsNotNull(transaction.Connection); // the authority did not end the caller's transaction

        if (commit)
        {
            transaction.Commit();
        }
        else
        {
            transaction.Rollback();
        }

        Assert.AreEqual(commit ? 2 : 0, await DomainRowsAsync());
        Assert.AreEqual(commit, await authority.GetAsync(BsyncCallContext.Anonymous, "n1") is not null);
        Assert.AreEqual(commit ? 1 : 0, await _database.ScalarAsync("SELECT count(*) FROM bsync.receipts"));
        Assert.AreEqual(commit ? 1 : 0, await authority.GetHighestVersionAsync("default"));
    }

    [TestMethod(DisplayName = "ADR-014 I01 I04: a failure after the handler wrote leaves no feed row, receipt or domain write, and the retry applies once")]
    public async Task FailureAfterHandlerCommitsNothing()
    {
        var handler = new DomainHandler { FailAfterWriting = true };
        await using var authority = await AuthorityAsync(handler);
        var client = Replica(authority, "c");
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "once" });

        await Assert.ThrowsExactlyAsync<IOException>(() => client.Engine.SyncAsync());
        Assert.AreEqual(0, await DomainRowsAsync());
        Assert.AreEqual(0, await _database.ScalarAsync("SELECT count(*) FROM bsync.documents"));
        Assert.AreEqual(0, await _database.ScalarAsync("SELECT count(*) FROM bsync.receipts"));

        handler.FailAfterWriting = false;
        var result = await client.Engine.SyncAsync();

        Assert.IsTrue(result.IsComplete);
        Assert.AreEqual(1, await DomainRowsAsync());
        Assert.AreEqual(1, await authority.GetHighestVersionAsync("default"));
    }

    [TestMethod(DisplayName = "A3: a handler that throws rejects its operation with server-error and keeps none of its writes; the rest of the batch commits")]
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

    [TestMethod(DisplayName = "ADR-014 I04 I11: a duplicate operation id replays the stored outcome without calling the handler again")]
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

    [TestMethod(DisplayName = "ADR-014 I02: a canonical document reaches the replica; a local edit made during the round trip stays pending on the new base")]
    public async Task CanonicalDocumentReachesReplica()
    {
        await using var authority = await AuthorityAsync(new DomainHandler());
        var client = new TestReplica(InMemorySyncServerRef.Create(), "c", options: new BsyncOptions<Note> { MaxPushBatches = 1 }, physicalClock: BsyncSystemPhysicalClock.Instance, transport: _ => new BsyncInProcessTransport<Note>(authority));
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "first" });
        client.Transport.AfterPush = async result =>
        {
            client.Transport.AfterPush = null;
            await client.Engine.WriteAsync(new Note { Id = "n1", Title = "edited meanwhile" });
            return result;
        };

        await client.Engine.PushAsync();
        var during = await client.RecordAsync("n1");

        Assert.AreEqual("length 5", during.Base!.Body); // the server's canonical state is the new base
        Assert.IsTrue(during.IsDirty);
        Assert.AreEqual("edited meanwhile", during.Current.Title);

        await client.Engine.SyncAsync();
        var settled = await client.RecordAsync("n1");
        Assert.AreEqual(during.BaseVersion, client.Transport.PushLog[^1].Operations.Single().BaseVersion); // sent on the new base
        Assert.IsFalse(settled.IsDirty);
        Assert.AreEqual("length 16", settled.Current.Body);
        Assert.AreEqual(16, await _database.ScalarAsync("SELECT title_length FROM dbo.notes_domain WHERE id = 'n1'"));
    }

    [TestMethod(DisplayName = "ADR-014 I19 C5: a handler rejection parks only that record, keeps its code and arguments (also on replay), and undoes its domain write")]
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
        Assert.AreEqual("forbidden", (await client.RecordAsync("bad")).Rejection!.Arguments!["title"]);
        Assert.AreEqual(2, handler.Calls);
    }

    [TestMethod(DisplayName = "A3: a handler answering an error code longer than 256 characters rejects with server-error, keeps none of its writes, and the rest of the batch commits")]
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

    [TestMethod(DisplayName = "ADR-014 I04: retry-later stores no receipt, so the same operation is decided once the condition clears")]
    public async Task RetryLaterStoresNoReceipt()
    {
        var handler = new DomainHandler { Busy = true };
        await using var authority = await AuthorityAsync(handler);
        var operation = new BsyncPushOperation<Note>("o1", "n1", null, Stamped("n1", "x"));

        var later = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]))).Outcomes.Single();
        Assert.AreEqual(0, await _database.ScalarAsync("SELECT count(*) FROM bsync.receipts"));
        Assert.AreEqual(0, await DomainRowsAsync());
        handler.Busy = false;
        var accepted = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]))).Outcomes.Single();

        Assert.AreEqual((BsyncPushOutcomeKind.RetryLater, "busy"), (later.Kind, later.ErrorCode));
        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, accepted.Kind);
        Assert.IsFalse(accepted.IsDuplicate);
        Assert.AreEqual(1, accepted.Version); // the undecided attempt used no version
    }

    [TestMethod(DisplayName = "ADR-014 I05 I19: when a group member is rejected by the handler, the other members' domain writes roll back too")]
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

    [TestMethod(DisplayName = "ADR-014 I10: a delete becomes the application's soft delete and a tombstone in the feed")]
    public async Task DeleteIsSoft()
    {
        await using var authority = await AuthorityAsync(new DomainHandler());
        var client = Replica(authority, "c");
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "x" });
        await client.Engine.SyncAsync();

        await client.Engine.DeleteAsync("n1");
        await client.Engine.SyncAsync();

        Assert.AreEqual(1, await _database.ScalarAsync("SELECT CAST(deleted AS int) FROM dbo.notes_domain WHERE id = 'n1'"));
        var feed = await authority.PullAsync(BsyncCallContext.Anonymous, new BsyncPullRequest(BsyncCheckpoint.Start, 10));
        Assert.IsTrue(feed.Changes.Single().Document.Deleted);
    }

    /// <summary>Recomputes <see cref="Note.Body"/>, mirrors the note into dbo.notes_domain, and rejects one title.</summary>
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
            await using (var upsert = new SqlCommand(
                """
                UPDATE dbo.notes_domain SET title = @title, title_length = @length, deleted = @deleted WHERE id = @id;
                IF @@ROWCOUNT = 0 INSERT INTO dbo.notes_domain (id, title, title_length, deleted) VALUES (@id, @title, @length, @deleted);
                """,
                (SqlConnection)write.Connection!,
                (SqlTransaction)write.Transaction!))
            {
                upsert.Parameters.AddWithValue("@id", note.Id);
                upsert.Parameters.AddWithValue("@title", note.Title);
                upsert.Parameters.AddWithValue("@length", note.Title.Length);
                upsert.Parameters.AddWithValue("@deleted", note.Deleted);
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
