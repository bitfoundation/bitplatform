using System.Diagnostics;
using System.Security.Claims;
using System.Text.Json;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;

namespace Bit.Bsync.Tests.PostgreSql;

/// <summary>Task C1 / ADR-015 on PostgreSQL: membership pulls at scale and the schema upgrade that adds them.</summary>
[TestClass]
public sealed class PostgreSqlMembershipTests(TestContext output)
{
    private PostgresDatabase _database = null!;

    [TestMethod]
    public async Task DirectReadsApplyMembershipBeforePaginationAndRespectRevocation()
    {
        await using var authority = await AuthorityAsync();
        await MembershipReadContract.VerifyAsync(authority, authority);
    }

    [TestInitialize]

    public async Task InitializeAsync() => _database = await PostgresDatabase.CreateAsync();

    [TestCleanup]

    public async Task DisposeAsync() => await _database.DisposeAsync();

    private static BsyncCallContext User(string name) => new(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, name)], "test")), "team");

    private Task<BsyncPostgreSqlSyncAuthority<Note>> AuthorityAsync() => _database.AuthorityAsync(configure: o => new()
    {
        DataSource = o.DataSource,
        DocumentType = o.DocumentType,
        Collection = o.Collection,
        PhysicalClock = o.PhysicalClock,
        Readers = note => note.Body.Split(',', StringSplitOptions.RemoveEmptyEntries),
        PrincipalKey = caller => caller.Principal.FindFirst(ClaimTypes.Name)?.Value,
    });

    private async Task ExecuteAsync(string sql)
    {
        await using var command = _database.DataSource.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<long> ScalarAsync(string sql)
    {
        await using var command = _database.DataSource.CreateCommand(sql);
        return Convert.ToInt64(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
    }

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

    [TestMethod(DisplayName = "C1 P5 I17: a schema 1 or 2 database upgrades in place to the current schema, rewriting no table twice, and keeps its feeds, documents, receipts and access rows")]
    [DataRow(1)]
    [DataRow(2)]
    public async Task OlderSchemasUpgrade(int from)
    {
        // The tables as 0.1.0 (schema 1) and 0.5.0 (schema 2) created them, with one accepted write and its receipt.
        var note = new Note { Id = "n1", Title = "kept", Body = "alice", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") };
        var json = JsonSerializer.Serialize(note, NoteJsonContext.Default.Note);
        var fingerprint = (string)typeof(BsyncPostgreSqlSyncAuthority<Note>)
            .GetMethod("LegacyFingerprint", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
            .Invoke(null, [new BsyncPushOperation<Note>("o1", "n1", null, note), json])!;
        await ExecuteAsync(
            """
            CREATE TABLE bs_meta (key text PRIMARY KEY, value text NOT NULL);
            CREATE TABLE bs_feeds (collection text NOT NULL, scope text NOT NULL, sequence bigint NOT NULL, purged_through bigint NOT NULL, PRIMARY KEY (collection, scope));
            CREATE TABLE bs_documents (collection text NOT NULL, scope text NOT NULL, id text NOT NULL, id_key bytea NOT NULL, version bigint NOT NULL, deleted boolean NOT NULL, document text NOT NULL, PRIMARY KEY (collection, scope, id));
            CREATE UNIQUE INDEX bs_documents_feed ON bs_documents (collection, scope, version);
            CREATE INDEX bs_documents_list ON bs_documents (collection, scope, id_key) WHERE NOT deleted;
            CREATE TABLE bs_receipts (collection text NOT NULL, scope text NOT NULL, operation_id text NOT NULL, fingerprint text NOT NULL, kind smallint NOT NULL, version bigint, error_code text, message text, document text, PRIMARY KEY (collection, scope, operation_id));
            INSERT INTO bs_meta VALUES ('schema_version', '1'), ('epoch', 'pg-old');
            INSERT INTO bs_feeds VALUES ('notes', 'team', 1, 0), ('other', 'team', 5, 0);
            """);
        await using (var connection = await _database.DataSource.OpenConnectionAsync())
        {
            await using var document = new NpgsqlCommand("INSERT INTO bs_documents VALUES ('notes', 'team', 'n1', $1, 1, false, $2)", connection);
            document.Parameters.Add(new() { Value = System.Text.Encoding.BigEndianUnicode.GetBytes("n1") });
            document.Parameters.Add(new() { Value = json });
            await document.ExecuteNonQueryAsync();
            await using var receipt = new NpgsqlCommand("INSERT INTO bs_receipts VALUES ('notes', 'team', 'o1', $1, 0, 1, NULL, NULL, $2)", connection);
            receipt.Parameters.Add(new() { Value = fingerprint });
            receipt.Parameters.Add(new() { Value = json });
            await receipt.ExecuteNonQueryAsync();
        }

        if (from == 2)
        {
            await ExecuteAsync(
                """
                CREATE TABLE bs_document_access (collection text NOT NULL, scope text NOT NULL, principal_key text NOT NULL, version bigint NOT NULL, id text NOT NULL, granted boolean NOT NULL, PRIMARY KEY (collection, scope, principal_key, version));
                CREATE UNIQUE INDEX bs_document_access_document ON bs_document_access (collection, scope, id, principal_key) INCLUDE (granted);
                INSERT INTO bs_document_access VALUES ('notes', 'team', 'alice', 1, 'n1', true);
                UPDATE bs_meta SET value = '2' WHERE key = 'schema_version';
                """);
        }

        // Every table rewrite of the upgrade is logged: schema 3 creates bigint feed ids, so schema 4 rewrites nothing.
        await ExecuteAsync(
            """
            CREATE TABLE rewrite_log (tbl text NOT NULL);
            CREATE FUNCTION log_rewrite() RETURNS event_trigger LANGUAGE plpgsql AS $$ BEGIN INSERT INTO rewrite_log VALUES (pg_event_trigger_table_rewrite_oid()::regclass::text); END $$;
            CREATE EVENT TRIGGER log_rewrite ON table_rewrite EXECUTE FUNCTION log_rewrite();
            """);

        await using var upgraded = await AuthorityAsync();
        var replay = await upgraded.PushAsync(User("alice"), new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "n1", null, note)]));
        Assert.AreEqual(1, await ScalarAsync("SELECT count(*) FROM rewrite_log")); // bs_feeds gains its identity column
        Assert.AreEqual(1, await ScalarAsync("SELECT count(*) FROM rewrite_log WHERE tbl = 'bs_feeds'"));

        Assert.AreEqual(4, await ScalarAsync("SELECT CAST(value AS int) FROM bs_meta WHERE key = 'schema_version'"));
        Assert.AreEqual(5, await ScalarAsync("SELECT count(*) FROM information_schema.columns WHERE column_name = 'feed_id' AND data_type = 'bigint'"));
        Assert.IsTrue(replay.Outcomes.Single().IsDuplicate, $"{replay.Outcomes.Single().Kind} {replay.Outcomes.Single().ErrorCode} {replay.Outcomes.Single().Message}"); // the receipt survived the upgrade
        Assert.AreEqual("kept", replay.Outcomes.Single().Document!.Title);
        Assert.AreEqual(1L, await upgraded.GetHighestVersionAsync("team"));
        if (from == 2)
        {
            // The access row came along: alice still reads her document, with the version it had.
            Assert.AreEqual(("kept", 1L), ((await upgraded.GetAsync(User("alice"), "n1"))!.Document.Title, (await upgraded.GetAsync(User("alice"), "n1"))!.Version));
        }

        var page = await upgraded.PullAsync(User("alice"), new BsyncPullRequest(BsyncCheckpoint.Start, 10));
        Assert.AreSequenceEqual(from == 2 ? ["n1"] : [], page.Changes.Select(c => c.Document.Id));
    }

    /// <summary>Loads documents and access rows directly, as the authority would have written them: alice reads every nth, bob reads all.</summary>
    private async Task BulkLoadAsync(int count, int aliceEvery)
    {
        var feed = await ScalarAsync($"INSERT INTO bs_feeds (collection, scope, sequence, purged_through) VALUES ('notes', 'team', {count}, 0) RETURNING feed_id");
        await using var connection = await _database.DataSource.OpenConnectionAsync();
        await using (var documents = await connection.BeginBinaryImportAsync("COPY bs_documents (feed_id, id, id_key, version, deleted, document) FROM STDIN (FORMAT BINARY)"))
        {
            for (var i = 1; i <= count; i++)
            {
                var id = $"d{i:000000}";
                var note = new Note { Id = id, Title = "t", Body = i % aliceEvery == 0 ? "alice,bob" : "bob", UpdatedAt = new BsyncHlcTimestamp(1_000, 0, "n") };
                await documents.StartRowAsync();
                await documents.WriteAsync(feed);
                await documents.WriteAsync(id);
                await documents.WriteAsync(System.Text.Encoding.BigEndianUnicode.GetBytes(id));
                await documents.WriteAsync((long)i);
                await documents.WriteAsync(false);
                await documents.WriteAsync(JsonSerializer.Serialize(note, NoteJsonContext.Default.Note));
            }

            await documents.CompleteAsync();
        }

        await using (var access = await connection.BeginBinaryImportAsync("COPY bs_document_access (feed_id, principal_key, version, id, granted) FROM STDIN (FORMAT BINARY)"))
        {
            for (var i = 1; i <= count; i++)
            {
                var id = $"d{i:000000}";
                foreach (var principal in i % aliceEvery == 0 ? new[] { "alice", "bob" } : ["bob"])
                {
                    await access.StartRowAsync();
                    await access.WriteAsync(feed);
                    await access.WriteAsync(principal);
                    await access.WriteAsync((long)i);
                    await access.WriteAsync(id);
                    await access.WriteAsync(true);
                }
            }

            await access.CompleteAsync();
        }
    }
}
