using System.Data;
using System.Diagnostics;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.Data.SqlClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

/// <summary>Task C1 / ADR-015 on SQL Server: membership pulls at scale and the schema upgrade that adds them.</summary>
[TestClass]
public sealed class SqlServerMembershipTests(TestContext output)
{
    private SqlServerDatabase _database = null!;

    [TestMethod]
    public async Task DirectReadsApplyMembershipBeforePaginationAndRespectRevocation()
    {
        await using var authority = await AuthorityAsync();
        await MembershipReadContract.VerifyAsync(authority, authority);
    }

    [TestInitialize]

    public async Task InitializeAsync() => _database = await SqlServerDatabase.CreateAsync();

    [TestCleanup]

    public async Task DisposeAsync() => await _database.DisposeAsync();

    private static BsyncCallContext User(string name) => new(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, name)], "test")), "team");

    private Task<BsyncSqlServerSyncAuthority<Note>> AuthorityAsync() => _database.AuthorityAsync(configure: o => new()
    {
        ConnectionString = o.ConnectionString,
        DocumentType = o.DocumentType,
        Collection = o.Collection,
        PhysicalClock = o.PhysicalClock,
        Readers = note => note.Body.Split(',', StringSplitOptions.RemoveEmptyEntries),
        PrincipalKey = caller => caller.Principal.FindFirst(ClaimTypes.Name)?.Value,
    });

    [TestMethod(DisplayName = "C1 F2 I08: a filtered pull over 100,000 documents of which the caller sees 500 returns full pages")]
    public async Task FullPagesAtScale()
    {
        await using var authority = await AuthorityAsync();
        await BulkLoadAsync(100_000, aliceEvery: 200);

        var pages = new List<int>();
        var checkpoint = BsyncCheckpoint.Start;
        var watch = Stopwatch.StartNew();
        BsyncPullResult<Note> page;
        do
        {
            page = await authority.PullAsync(User("alice"), new BsyncPullRequest(checkpoint, 100) { Features = [BsyncFeatures.Removals] });
            pages.Add(page.Changes.Count);
            checkpoint = page.Checkpoint;
        }
        while (page.HasMore);
        output.WriteLine($"alice: {pages.Count} pages in {watch.ElapsedMilliseconds} ms");

        Assert.AreEqual(500, pages.Sum());
        AssertEx.All(pages.SkipLast(1), count => Assert.AreEqual(100, count)); // full pages, not sparse ones
        Assert.IsInRange(5, 6, pages.Count);
        Assert.AreEqual(1000, (await authority.PullAsync(User("bob"), new BsyncPullRequest(BsyncCheckpoint.Start, 1000))).Changes.Count);
    }

    [TestMethod(DisplayName = "C1 C5 I17: a schema 1 database upgrades in place to the current schema and keeps its documents and receipts")]
    public async Task SchemaOneUpgrades()
    {
        var operation = new BsyncPushOperation<Note>("o1", "n1", null, new Note { Id = "n1", Title = "kept", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") });
        await using (var first = await _database.AuthorityAsync())
        {
            await first.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]));
        }

        // Turn the database back into schema 1, as early 0.2.0 builds left it.
        await _database.ExecuteAsync("DROP TABLE bsync.document_access; ALTER TABLE bsync.receipts DROP COLUMN arguments; UPDATE bsync.meta SET value = '1' WHERE [key] = 'schema_version';");

        await using var upgraded = await _database.AuthorityAsync();
        var replay = await upgraded.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]));

        Assert.AreEqual(5, await _database.ScalarAsync("SELECT CAST(value AS int) FROM bsync.meta WHERE [key] = 'schema_version'"));
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT count(*) FROM sys.columns WHERE object_id = OBJECT_ID('bsync.receipts') AND name = 'arguments'"));
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT count(*) FROM sys.tables WHERE name = 'document_access'"));
        Assert.AreEqual("kept", (await upgraded.GetAsync(BsyncCallContext.Anonymous, "n1"))!.Document.Title);
        Assert.IsTrue(replay.Outcomes.Single().IsDuplicate); // the receipt survived the upgrade
    }

    [TestMethod(DisplayName = "C5 I17: a schema 2 database (0.2.0 pre-release) upgrades to the current schema; its receipts gain arguments and replay unchanged")]
    public async Task SchemaTwoUpgrades()
    {
        var operation = new BsyncPushOperation<Note>("o1", "n1", null, new Note { Id = "n1", Title = "kept", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") });
        await using (var first = await _database.AuthorityAsync())
        {
            await first.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]));
        }

        await _database.ExecuteAsync("ALTER TABLE bsync.receipts DROP COLUMN arguments; UPDATE bsync.meta SET value = '2' WHERE [key] = 'schema_version';");

        await using var upgraded = await _database.AuthorityAsync();
        var replay = await upgraded.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]));

        Assert.AreEqual(5, await _database.ScalarAsync("SELECT CAST(value AS int) FROM bsync.meta WHERE [key] = 'schema_version'"));
        Assert.IsTrue(replay.Outcomes.Single().IsDuplicate);
        Assert.IsNull(replay.Outcomes.Single().Arguments);
    }

    // Turns the tables of a current database back into schema 4 (int feed ids), as 0.5.0 and 0.6.0 previews created them.
    private const string SchemaFour = """
        ALTER TABLE bsync.feeds DROP CONSTRAINT feeds_pk;
        ALTER TABLE bsync.feeds ALTER COLUMN feed_id int NOT NULL;
        ALTER TABLE bsync.feeds ADD CONSTRAINT feeds_pk PRIMARY KEY (feed_id);
        DROP INDEX documents_feed ON bsync.documents;
        ALTER TABLE bsync.documents DROP CONSTRAINT documents_pk;
        ALTER TABLE bsync.documents ALTER COLUMN feed_id int NOT NULL;
        CREATE UNIQUE CLUSTERED INDEX documents_feed ON bsync.documents (feed_id, version);
        ALTER TABLE bsync.documents ADD CONSTRAINT documents_pk PRIMARY KEY NONCLUSTERED (feed_id, id_key);
        DROP INDEX receipts_accepted ON bsync.receipts;
        ALTER TABLE bsync.receipts DROP CONSTRAINT receipts_pk;
        ALTER TABLE bsync.receipts ALTER COLUMN feed_id int NOT NULL;
        ALTER TABLE bsync.receipts ADD CONSTRAINT receipts_pk PRIMARY KEY CLUSTERED (feed_id, operation_key);
        CREATE INDEX receipts_accepted ON bsync.receipts (feed_id, version) WHERE kind = 0;
        DROP INDEX document_access_document ON bsync.document_access;
        ALTER TABLE bsync.document_access DROP CONSTRAINT document_access_pk;
        ALTER TABLE bsync.document_access ALTER COLUMN feed_id int NOT NULL;
        ALTER TABLE bsync.document_access ADD CONSTRAINT document_access_pk PRIMARY KEY CLUSTERED (feed_id, principal_key, version);
        CREATE UNIQUE INDEX document_access_document ON bsync.document_access (feed_id, id_key, principal_key) INCLUDE (granted);
        ALTER TABLE bsync.head_samples DROP CONSTRAINT head_samples_pk;
        ALTER TABLE bsync.head_samples ALTER COLUMN feed_id int NOT NULL;
        ALTER TABLE bsync.head_samples ADD CONSTRAINT head_samples_pk PRIMARY KEY (feed_id, recorded_at);
        UPDATE bsync.meta SET value = '4' WHERE [key] = 'schema_version';
        """;

    [TestMethod(DisplayName = "Feed ids are bigint: a schema 4 database (int feed ids) upgrades in place, keeps its rows, and serves feeds above 2^31")]
    public async Task SchemaFourUpgradesFeedIds()
    {
        var operation = new BsyncPushOperation<Note>("o1", "n1", null, new Note { Id = "n1", Title = "kept", Body = "alice", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") });
        await using (var first = await _database.AuthorityAsync())
        {
            await first.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]));
        }

        // Turn the tables back into schema 4, as 0.5.0 and 0.6.0 previews created them.
        await _database.ExecuteAsync(SchemaFour);
        Assert.AreEqual(5, await _database.ScalarAsync("SELECT count(*) FROM sys.columns WHERE name = 'feed_id' AND system_type_id = 56 AND object_id IN (SELECT object_id FROM sys.tables WHERE schema_id = SCHEMA_ID('bsync'))"));

        await using var upgraded = await _database.AuthorityAsync();
        var replay = await upgraded.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]));
        await _database.ExecuteAsync("DBCC CHECKIDENT ('bsync.feeds', RESEED, 3000000000)");
        var elsewhere = new BsyncCallContext(new System.Security.Claims.ClaimsPrincipal(), "elsewhere");
        var pushed = await upgraded.PushAsync(elsewhere, new BsyncPushRequest<Note>([operation with { OperationId = "o2" }]));

        Assert.AreEqual(5, await _database.ScalarAsync("SELECT CAST(value AS int) FROM bsync.meta WHERE [key] = 'schema_version'"));
        Assert.AreEqual(5, await _database.ScalarAsync("SELECT count(*) FROM sys.columns WHERE name = 'feed_id' AND system_type_id = 127 AND object_id IN (SELECT object_id FROM sys.tables WHERE schema_id = SCHEMA_ID('bsync'))"));
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT count(*) FROM sys.identity_columns WHERE object_id = OBJECT_ID('bsync.feeds') AND name = 'feed_id'"));
        Assert.AreEqual(5, await _database.ScalarAsync("SELECT count(*) FROM sys.indexes WHERE name IN ('feeds_pk', 'documents_feed', 'documents_pk', 'receipts_accepted', 'document_access_document')"));
        Assert.IsTrue(replay.Outcomes.Single().IsDuplicate); // the receipt survived the upgrade
        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, pushed.Outcomes.Single().Kind);
        Assert.IsGreaterThan(3_000_000_000L, await _database.ScalarAsync("SELECT feed_id FROM bsync.feeds WHERE scope = 'elsewhere'"));
        Assert.AreEqual("kept", (await upgraded.GetAsync(elsewhere, "n1"))!.Document.Title);
        Assert.AreEqual("kept", (await upgraded.GetAsync(BsyncCallContext.Anonymous, "n1"))!.Document.Title);
    }

    [TestMethod(DisplayName = "Feed ids are bigint: the schema 5 upgrade waits as long as it must, and converts each table in a transaction of its own, so an interrupted upgrade keeps what it did and resumes")]
    public async Task SchemaFiveUpgradeHasNoTimeoutAndResumes()
    {
        var operation = new BsyncPushOperation<Note>("o1", "n1", null, new Note { Id = "n1", Title = "kept", Body = "alice", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") });
        await using (var first = await _database.AuthorityAsync())
        {
            await first.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]));
        }

        await _database.ExecuteAsync(SchemaFour);
        const string Converted = "SELECT count(*) FROM sys.columns WHERE name = 'feed_id' AND system_type_id = 127 AND object_id IN (SELECT object_id FROM sys.tables WHERE schema_id = SCHEMA_ID('bsync'))";

        // A connection whose commands time out after one second, as a busy table or a large rewrite would outlast.
        var impatient = new SqlConnectionStringBuilder(_database.ConnectionString) { CommandTimeout = 1, ApplicationName = "bsync-impatient" }.ConnectionString;

        // The last table is locked: the upgrade stops there (the start is cancelled), after the first four committed.
        await using (var blocker = await _database.OpenAsync())
        {
            await using var hold = new SqlCommand("BEGIN TRANSACTION; SELECT COUNT(*) FROM bsync.head_samples WITH (TABLOCKX, HOLDLOCK);", blocker);
            await hold.ExecuteNonQueryAsync();
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            var interrupted = await Assert.ThrowsAsync<Exception>(() => BsyncSqlServerSyncAuthority<Note>.CreateAsync(new BsyncSqlServerSyncAuthorityOptions<Note>
            {
                ConnectionString = impatient,
                DocumentType = NoteJsonContext.Default.Note,
                Collection = "notes",
                PhysicalClock = BsyncSystemPhysicalClock.Instance,
            }, stop.Token));
            Assert.IsTrue(stop.IsCancellationRequested, interrupted.ToString()); // cancelled, not timed out after a second
        }

        Assert.AreEqual(4, await _database.ScalarAsync(Converted));
        Assert.AreEqual(4, await _database.ScalarAsync("SELECT CAST(value AS int) FROM bsync.meta WHERE [key] = 'schema_version'"));

        // Locked again for three seconds: the next start waits, then converts the last table only.
        await using (var blocker = await _database.OpenAsync())
        {
            await using var hold = new SqlCommand("BEGIN TRANSACTION; SELECT COUNT(*) FROM bsync.head_samples WITH (TABLOCKX, HOLDLOCK);", blocker);
            await hold.ExecuteNonQueryAsync();
            var starting = _database.AuthorityAsync(connectionString: impatient);
            await Task.Delay(TimeSpan.FromSeconds(3));
            Assert.IsFalse(starting.IsCompleted);
            await using var rollback = new SqlCommand("ROLLBACK", blocker);
            await rollback.ExecuteNonQueryAsync();
            await using var upgraded = await starting;
            var replay = await upgraded.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]));
            Assert.IsTrue(replay.Outcomes.Single().IsDuplicate);
        }

        Assert.AreEqual(5, await _database.ScalarAsync(Converted));
        Assert.AreEqual(5, await _database.ScalarAsync("SELECT CAST(value AS int) FROM bsync.meta WHERE [key] = 'schema_version'"));
    }

    [TestMethod(DisplayName = "C1 I07: a write that commits between a pull reading an access row and reading its document never hands out the newer document under the older row")]
    public async Task DocumentChangedAfterItsAccessRowWasRead()
    {
        await using var authority = await AuthorityAsync();
        var stamp = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n");
        await authority.PushAsync(User("alice"), new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "n1", null, new Note { Id = "n1", Title = "shared", Body = "alice,bob", UpdatedAt = stamp })]));
        for (var batch = 0; batch < 4; batch++)
        {
            // More documents after it, so the pull reads bob's access rows in version order and joins each document.
            await authority.PushAsync(User("alice"), new BsyncPushRequest<Note>([.. Enumerable.Range(batch * 250, 250).Select(i => new BsyncPushOperation<Note>($"m{i}", $"m{i}", null, new Note { Id = $"m{i}", Title = "more", Body = "alice,bob", UpdatedAt = stamp }))]));
        }

        var secret = JsonSerializer.Serialize(new Note { Id = "n1", Title = "secret", Body = "alice", UpdatedAt = stamp }, NoteJsonContext.Default.Note);

        // A write in the authority's order, held open between its two steps: the document first (a new version, bob no longer
        // a reader), the access rows after.
        await using var writer = await _database.OpenAsync();
        await using var transaction = (SqlTransaction)await writer.BeginTransactionAsync();
        long spid;
        await using (var document = new SqlCommand("UPDATE bsync.documents SET [version] = 1002, [document] = @document WHERE [id] = N'n1'; SELECT CAST(@@SPID AS bigint);", writer, transaction))
        {
            document.Parameters.Add("@document", SqlDbType.NVarChar, -1).Value = secret;
            spid = (long)(await document.ExecuteScalarAsync())!;
        }

        // Bob's pull reads his access row (version 1, granted), then waits for the document the write holds.
        var pull = authority.PullAsync(User("bob"), new BsyncPullRequest(BsyncCheckpoint.Start, 10) { Features = [BsyncFeatures.Removals] });
        var watch = Stopwatch.StartNew();
        while (await _database.ScalarAsync($"SELECT COUNT(*) FROM sys.dm_exec_requests WHERE blocking_session_id = {spid}") == 0)
        {
            Assert.IsLessThan(TimeSpan.FromSeconds(30), watch.Elapsed, "The pull never waited for the write.");
            Assert.IsFalse(pull.IsCompleted, "The pull finished without waiting for the write.");
            await Task.Delay(20);
        }

        await using (var access = new SqlCommand(
            "UPDATE bsync.document_access SET [version] = 1002, [granted] = CASE WHEN [principal_key] = 0x0062006F0062 THEN 0 ELSE 1 END WHERE [id] = N'n1'; UPDATE bsync.feeds SET [sequence] = [sequence] + 1;", // 0x0062006F0062: "bob"
            writer,
            transaction))
        {
            await access.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
        var page = await pull;

        Assert.IsFalse(page.Changes.Any(c => c.Document.Title == "secret"), string.Join(", ", page.Changes.Select(c => $"{c.Document.Id}@{c.Version}")));
        Assert.IsEmpty(page.Removals ?? []); // a snapshot never mentions what bob cannot read
        Assert.AreEqual("secret", (await authority.GetAsync(User("alice"), "n1"))!.Document.Title);
    }

    /// <summary>Loads documents and access rows directly, as the authority would have written them: alice reads every nth, bob reads all.</summary>
    private async Task BulkLoadAsync(int count, int aliceEvery)
    {
        await using var connection = await _database.OpenAsync();
        await using (var feed = new SqlCommand(
            "INSERT INTO bsync.feeds (collection_key, scope_key, collection, scope, sequence, purged_through) VALUES (@c, @s, 'notes', 'team', @n, 0)",
            connection))
        {
            feed.Parameters.Add("@c", SqlDbType.VarBinary, 512).Value = Encoding.BigEndianUnicode.GetBytes("notes");
            feed.Parameters.Add("@s", SqlDbType.VarBinary, 512).Value = Encoding.BigEndianUnicode.GetBytes("team");
            feed.Parameters.Add("@n", SqlDbType.BigInt).Value = (long)count;
            await feed.ExecuteNonQueryAsync();
        }

        var feedId = (long)(await new SqlCommand("SELECT feed_id FROM bsync.feeds WHERE scope = 'team'", connection).ExecuteScalarAsync())!;
        var documents = new DataTable();
        foreach (var (name, type) in new[] { ("feed_id", typeof(long)), ("id_key", typeof(byte[])), ("id", typeof(string)), ("version", typeof(long)), ("deleted", typeof(bool)), ("document", typeof(string)) })
        {
            documents.Columns.Add(name, type);
        }

        var access = new DataTable();
        foreach (var (name, type) in new[] { ("feed_id", typeof(long)), ("principal_key", typeof(byte[])), ("version", typeof(long)), ("id_key", typeof(byte[])), ("id", typeof(string)), ("granted", typeof(bool)) })
        {
            access.Columns.Add(name, type);
        }

        var alice = Encoding.BigEndianUnicode.GetBytes("alice");
        var bob = Encoding.BigEndianUnicode.GetBytes("bob");
        for (var i = 1; i <= count; i++)
        {
            var id = $"d{i:000000}";
            var key = Encoding.BigEndianUnicode.GetBytes(id);
            var readers = i % aliceEvery == 0 ? "alice,bob" : "bob";
            var note = new Note { Id = id, Title = "t", Body = readers, UpdatedAt = new BsyncHlcTimestamp(1_000, 0, "n") };
            documents.Rows.Add(feedId, key, id, (long)i, false, JsonSerializer.Serialize(note, NoteJsonContext.Default.Note));
            access.Rows.Add(feedId, bob, (long)i, key, id, true);
            if (i % aliceEvery == 0)
            {
                access.Rows.Add(feedId, alice, (long)i, key, id, true);
            }
        }

        foreach (var (table, data) in new[] { ("bsync.documents", documents), ("bsync.document_access", access) })
        {
            using var copy = new SqlBulkCopy(connection, SqlBulkCopyOptions.TableLock, null) { DestinationTableName = table, BulkCopyTimeout = 300, BatchSize = 20_000 };
            foreach (DataColumn column in data.Columns)
            {
                copy.ColumnMappings.Add(column.ColumnName, column.ColumnName);
            }

            await copy.WriteToServerAsync(data);
        }
    }
}
