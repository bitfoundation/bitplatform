using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using Bit.Bsync.Samples.Tasks;
using Bit.Bsync.Samples.Tasks.Console;
using Bit.Bsync.Samples.Tasks.Server;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

/// <summary>Task B5: the relational sample end to end, with a real SQL Server, Kestrel and SQLite replicas.</summary>
[TestClass]
public sealed class TasksSampleTests
{
    private readonly string _data = Directory.CreateTempSubdirectory("bsync-tasks-").FullName;
    private SqlServerDatabase _database = null!;

    [TestInitialize]

    public async Task InitializeAsync() => _database = await SqlServerDatabase.CreateAsync();

    [TestCleanup]

    public async Task DisposeAsync()
    {
        await _database.DisposeAsync();
        Directory.Delete(_data, recursive: true);
    }

    private static Uri FreeAddress()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return new Uri($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/");
    }

    private readonly string _signingKey = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    private Task<WebApplication> StartServerAsync(Uri address, IReadOnlyDictionary<string, string>? settings = null) => TasksServer.BuildAsync([], builder =>
    {
        builder.WebHost.UseUrls(address.ToString());
        builder.Configuration["ConnectionStrings:Tasks"] = _database.ConnectionString;
        builder.Configuration["Tasks:BlobDirectory"] = Path.Combine(_data, "server-blobs");

        // The sample issues development tokens only when asked to outside Development; one key for every restart of a test.
        builder.Configuration["Tasks:DevelopmentTokens"] = "true";
        builder.Configuration["Tasks:SigningKey"] = _signingKey;
        foreach (var (key, value) in settings ?? new Dictionary<string, string>())
        {
            builder.Configuration[key] = value;
        }

        builder.Logging.ClearProviders();
    });

    [TestMethod(DisplayName = "B5 I01 I16 I19: offline write, restart, upload, server-computed field, rejection code, and a publisher write reaching a second client")]
    public async Task EndToEnd()
    {
        var address = FreeAddress();
        var alicesData = Path.Combine(_data, "alice");

        // 1. Offline: the server is not running. The save succeeds locally and stays pending.
        await using (var offline = TasksClient.Create(address, alicesData, "alice", "team-1"))
        {
            var saved = await offline.Tasks.SaveAsync(new TaskDocument { Id = "t1", Title = "Buy milk!" });
            Assert.AreEqual(BsyncConfirmation.SavedLocally, saved.Confirmation);
            await Assert.ThrowsAsync<Exception>(() => offline.SyncNowAsync());
            Assert.AreEqual(BsyncItemState.Pending, (await offline.Tasks.GetItemStatusAsync("t1"))!.State);
        }

        // 2. The app restarts later, when the server is up: the pending write is uploaded from the SQLite replica.
        await using var server = await StartServerAsync(address);
        await server.StartAsync();
        await using var alice = TasksClient.Create(address, alicesData, "alice", "team-1");
        await alice.SyncNowAsync(); // the session's own loop may already have uploaded it; either way it is done now

        Assert.AreEqual(BsyncItemState.Synced, (await alice.Tasks.GetItemStatusAsync("t1"))!.State);
        Assert.AreEqual("buy-milk", (await alice.Tasks.GetAsync("t1"))!.Slug); // computed by the server's write handler
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT count(*) FROM dbo.Tasks WHERE Id = 't1' AND Slug = 'buy-milk' AND ChangedBy = 'alice'"));

        // 3. A rule the server enforces: the rejection code is kept on the record and visible to the UI.
        await alice.Tasks.SaveAsync(new TaskDocument { Id = "t2", Title = "   " });
        await alice.SyncNowAsync();
        var status = await alice.Tasks.GetItemStatusAsync("t2");

        Assert.AreEqual(BsyncItemState.Rejected, status!.State);
        Assert.AreEqual(TaskRules.TitleRequired, status.Detail);
        Assert.AreEqual(0, await _database.ScalarAsync("SELECT count(*) FROM dbo.Tasks WHERE Id = 't2'"));

        // 4. The back office creates a task through an ordinary API endpoint (EF Core and the publisher in one transaction).
        using var http = new HttpClient { BaseAddress = address };
        var token = await (await http.PostAsJsonAsync("api/token", new TokenRequest("manager", "team-1"), TasksJson.Default.TokenRequest)).Content.ReadFromJsonAsync(TasksJson.Default.TokenResponse);
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.Token);
        var created = await http.PostAsJsonAsync("api/tasks", new NewTask("t3", "Quarterly review"), TasksJson.Default.NewTask);
        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);

        // 5. A second client of the same team receives both the replicated and the published task; another team sees none.
        await using var bob = TasksClient.Create(address, Path.Combine(_data, "bob"), "bob", "team-1");
        await bob.SyncNowAsync();
        await using var eve = TasksClient.Create(address, Path.Combine(_data, "eve"), "eve", "team-2");
        await eve.SyncNowAsync();
        await alice.SyncNowAsync();

        Assert.AreSequenceEqual(["t1=buy-milk", "t3=quarterly-review"], (await bob.Tasks.QueryAsync()).Select(t => $"{t.Id}={t.Slug}").Order());
        Assert.Contains(t => t.Id == "t3", await alice.Tasks.QueryAsync());
        Assert.IsEmpty(await eve.Tasks.QueryAsync());
        Assert.AreEqual(2, await _database.ScalarAsync("SELECT count(*) FROM dbo.Tasks WHERE Tenant = 'team-1'"));
    }

    [TestMethod]
    public async Task ConcurrentRestAndSyncCreationKeepOneCanonicalDomainEffect()
    {
        var address = FreeAddress();
        await using var server = await StartServerAsync(address);
        await server.StartAsync();
        using var api = await SignedInAsync(address, "manager", "team-1");
        using var syncHttp = await SignedInAsync(address, "alice", "team-1");
        var transport = new BsyncHttpSyncTransport<TaskDocument>(syncHttp,
            new() { Collection = TasksJson.Collection, SchemaId = TasksJson.SchemaId }, BsyncJsonTypes<TaskDocument>.From(TasksJson.Default));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var races = Enumerable.Range(0, 12).Select(async index =>
        {
            var id = $"race-{index}";
            var apiWrite = api.PostAsJsonAsync("api/tasks", new NewTask(id, "API"), TasksJson.Default.NewTask, timeout.Token);
            BsyncPushRequest<TaskDocument> Request() => new([new($"sync-{index}", id, null, new TaskDocument { Id = id, Title = "Sync" })]);
            var syncWrite = transport.PushAsync(Request(), timeout.Token);
            await Task.WhenAll(apiWrite, syncWrite);
            using var response = await apiWrite;
            var outcome = (await syncWrite).Outcomes.Single();
            Assert.IsTrue((response.StatusCode == HttpStatusCode.Created && outcome.Kind == BsyncPushOutcomeKind.Conflict) ||
                (response.StatusCode == HttpStatusCode.Conflict && outcome.Kind == BsyncPushOutcomeKind.Accepted));
            var replay = (await transport.PushAsync(Request(), timeout.Token)).Outcomes.Single();
            Assert.IsTrue(replay.IsDuplicate);
            Assert.AreEqual(outcome.Kind, replay.Kind);
            Assert.AreEqual(outcome.Version, replay.Version);
        });
        await Task.WhenAll(races);
        var page = await transport.PullAsync(new(BsyncCheckpoint.Start, 100), timeout.Token);
        Assert.AreEqual(12, page.Changes.Count);
        AssertEx.All(page.Changes, item => Assert.AreEqual(1, item.Document.Revision));
        Assert.AreEqual(12, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.Tasks WHERE Revision=1"));
        await using var db = TasksDb.Open(_database.ConnectionString);
        foreach (var change in page.Changes)
        {
            var row = await db.Tasks.FindAsync("team-1", change.Document.Id);
            Assert.AreEqual(row!.Title, change.Document.Title);
            Assert.AreEqual(row.Slug, change.Document.Slug);
            Assert.AreEqual(row.Title == "API" ? "manager" : "alice", row.ChangedBy);
        }
    }

    [TestMethod(DisplayName = "F3 I01 I16 I19: an intent stays pending across a restart, executes once despite a lost response, waits for its task, and a rejection keeps its code")]
    public async Task IntentsExecuteOnce()
    {
        var address = FreeAddress();
        var alicesData = Path.Combine(_data, "alice");
        var first = await StartServerAsync(address);
        await first.StartAsync();
        await using (var setup = TasksClient.Create(address, alicesData, "alice", "team-1"))
        {
            await setup.Tasks.SaveAsync(new TaskDocument { Id = "t1", Title = "Write report" });
            await setup.SyncNowAsync();
            Assert.AreEqual(1, (await setup.Tasks.GetAsync("t1"))!.Revision);
        }

        await first.StopAsync();
        await first.DisposeAsync();

        // 1. Offline, the user completes the task: the intent is saved locally and is still pending after a restart.
        string completion;
        await using (var offline = TasksClient.Create(address, alicesData, "alice", "team-1"))
        {
            completion = (await offline.CompleteAsync("t1")).Id;
            await Assert.ThrowsAsync<Exception>(() => offline.SyncNowAsync());
        }

        await using (var restarted = TasksClient.Create(address, alicesData, "alice", "team-1"))
        {
            var pending = await restarted.Intents.GetAsync(completion);
            Assert.AreEqual((IntentStates.Pending, 1L), (pending!.State, pending.TaskRevision));
            Assert.AreEqual(BsyncItemState.Pending, (await restarted.Intents.GetItemStatusAsync(completion))!.State);
        }

        // 2. The server is back, and the response to the intent's upload is lost after the server committed it. The
        //    replica sends the same operation again; the receipt answers it, and the task is changed once.
        await using var server = await StartServerAsync(address);
        await server.StartAsync();
        var lost = new LostResponses($"collections/{TasksJson.IntentCollection}/push");
        await using var alice = TasksClient.Create(address, alicesData, "alice", "team-1", inner => new LoseFirstResponse(lost) { InnerHandler = inner });
        for (var attempt = 0; attempt < 5 && (await alice.Intents.GetAsync(completion))!.State == IntentStates.Pending; attempt++)
        {
            try
            {
                await alice.SyncNowAsync();
            }
            catch (Exception error) when (error is BsyncTransportException or HttpRequestException)
            {
                // The lost response; the next attempt resends.
            }
        }

        var executed = await alice.Intents.GetAsync(completion);
        Assert.AreEqual(1, lost.Count);
        Assert.AreEqual((IntentStates.Executed, "alice"), (executed!.State, executed.ExecutedBy));
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT count(*) FROM dbo.Tasks WHERE Id = 't1' AND Done = 1 AND Revision = 2"));
        Assert.AreEqual((true, 2L), ((await alice.Tasks.GetAsync("t1"))!.Done, (await alice.Tasks.GetAsync("t1"))!.Revision));

        // 3. An intent based on a revision the task no longer has is accepted but not executed; its code stays.
        var stale = new TaskIntent { Kind = IntentKinds.Rename, TaskId = "t1", TaskRevision = 1, Title = "Something else" };
        await alice.Intents.SaveAsync(stale);
        await alice.SyncNowAsync();
        await alice.SyncNowAsync();
        var rejected = await alice.Intents.GetAsync(stale.Id);

        Assert.AreEqual((IntentStates.Rejected, IntentCodes.TargetChanged), (rejected!.State, rejected.Code));
        Assert.AreEqual(BsyncItemState.Synced, (await alice.Intents.GetItemStatusAsync(stale.Id))!.State);
        Assert.AreEqual("Write report", (await alice.Tasks.GetAsync("t1"))!.Title);

        // 4. Intents are immutable: changing one is refused with a stable code, and the server's copy is unchanged.
        rejected.TaskRevision = 2;
        await alice.Intents.SaveAsync(rejected);
        await alice.SyncNowAsync();
        var edit = await alice.Intents.GetItemStatusAsync(stale.Id);
        Assert.AreEqual((BsyncItemState.Rejected, IntentCodes.Immutable), (edit!.State, edit.Detail));
        Assert.AreEqual("Write report", (await alice.Tasks.GetAsync("t1"))!.Title);

        // 5. An intent for a task that has not reached the server yet waits (retry-later), then executes.
        await using var bob = TasksClient.Create(address, Path.Combine(_data, "bob"), "bob", "team-1");
        var early = new TaskIntent { Kind = IntentKinds.Rename, TaskId = "t9", Title = "Plan offsite" };
        await bob.Intents.SaveAsync(early);
        await bob.SyncNowAsync();
        Assert.AreEqual(IntentStates.Pending, (await bob.Intents.GetAsync(early.Id))!.State);
        Assert.AreEqual(BsyncItemState.Pending, (await bob.Intents.GetItemStatusAsync(early.Id))!.State);
        Assert.AreEqual(0, await _database.ScalarAsync("SELECT count(*) FROM dbo.Tasks WHERE Id = 't9'"));

        await alice.Tasks.SaveAsync(new TaskDocument { Id = "t9", Title = "Offsite" });
        await alice.SyncNowAsync();
        await bob.SyncNowAsync();

        Assert.AreEqual((IntentStates.Executed, "bob"), ((await bob.Intents.GetAsync(early.Id))!.State, (await bob.Intents.GetAsync(early.Id))!.ExecutedBy));
        Assert.AreEqual("plan-offsite", (await bob.Tasks.GetAsync("t9"))!.Slug);
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT count(*) FROM dbo.Tasks WHERE Id = 't9' AND Title = 'Plan offsite' AND Revision = 2 AND ChangedBy = 'bob'"));
    }

    [TestMethod(DisplayName = "F1 I01 I16: a 50 MB attachment survives a network drop at 60% and a restart in both directions; a corrupted download is never opened; reads follow task access")]
    public async Task AttachmentsSurviveInterruptions()
    {
        const int Size = 50 * 1024 * 1024;
        var content = new byte[Size];
        new Random(42).NextBytes(content);
        var sha256 = Convert.ToHexStringLower(SHA256.HashData(content));
        var address = FreeAddress();
        await using var server = await StartServerAsync(address);
        await server.StartAsync();
        var faults = new Faults();
        Func<HttpMessageHandler, HttpMessageHandler> faulty = inner => new FaultyHandler(faults) { InnerHandler = inner };
        var alicesData = Path.Combine(_data, "alice");
        var objects = Path.Combine(_data, "server-blobs", "objects");

        // 1. The attachment is durable locally at once. The upload drops at 60%; the task is held back meanwhile, so the
        //    server never sees a reference to bytes it does not have.
        BsyncBlobReference blob;
        await using (var first = TasksClient.Create(address, alicesData, "alice", "team-1", faulty))
        {
            await first.Tasks.SaveAsync(new TaskDocument { Id = "t1", Title = "Contract" });
            blob = await first.AttachAsync("t1", new MemoryStream(content), "contract.bin", "application/octet-stream");
            await using (var local = first.OpenAttachment(blob))
            {
                Assert.AreEqual(Size, local!.Length);
            }

            faults.CutUploadAfter = Size * 6L / 10;
            await Assert.ThrowsAsync<HttpRequestException>(() => first.SyncNowAsync());
            Assert.AreEqual(0, await _database.ScalarAsync("SELECT count(*) FROM dbo.TaskAttachments WHERE TaskId = 't1'")); // the edit that adds it waits
            Assert.AreEqual(BsyncItemState.Pending, (await first.Tasks.GetItemStatusAsync("t1"))!.State);
        }

        // 2. After a restart the upload resumes where the server stopped, not from zero. The response to the finishing
        //    request is lost; repeating it stores no second object. Then the task uploads.
        var uploadedBeforeRestart = faults.UploadBytes;
        await using var alice = TasksClient.Create(address, alicesData, "alice", "team-1", faulty);
        faults.LoseFinishResponse = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => alice.SyncNowAsync());
        await alice.SyncNowAsync();

        Assert.IsInRange(Size / 2, Size * 6L / 10, uploadedBeforeRestart);
        Assert.IsInRange(Size, Size + (4 * 1024 * 1024), faults.UploadBytes); // at most one chunk sent twice
        Assert.AreEqual(BsyncItemState.Synced, (await alice.Tasks.GetItemStatusAsync("t1"))!.State);
        Assert.AreEqual(1, await _database.ScalarAsync($"SELECT count(*) FROM dbo.TaskAttachments WHERE TaskId = 't1' AND Sha256 = '{sha256}'"));
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT count(*) FROM dbo.TenantBlobs"));
        Assert.ContainsSingle(Directory.EnumerateFiles(objects, "*", SearchOption.AllDirectories));

        // 3. Another member of the team receives the task. The bytes are not on the device yet: the task is readable and
        //    the attachment unavailable. The download drops at 60%; the partial file is never opened as complete.
        var bobsData = Path.Combine(_data, "bob");
        BsyncBlobReference received;
        await using (var first = TasksClient.Create(address, bobsData, "bob", "team-1", faulty))
        {
            await first.SyncNowAsync();
            received = (await first.Tasks.GetAsync("t1"))!.Attachments.Single();
            Assert.AreEqual(blob, received);
            Assert.IsNull(first.OpenAttachment(received));

            faults.CutDownloadAfter = Size * 6L / 10;
            await Assert.ThrowsAsync<IOException>(() => first.DownloadAsync(received));
            Assert.IsNull(first.OpenAttachment(received));
        }

        // 4. The partial file is damaged while the app is not running. The resumed download completes, fails
        //    verification and is discarded; the next attempt (here: prefetching a pinned task) gets verified content.
        var partial = Directory.EnumerateFiles(Path.Combine(bobsData, "blobs-bob", "partial")).Single();
        var downloadedBeforeRestart = faults.DownloadBytes;
        await using (var file = new FileStream(partial, FileMode.Open, FileAccess.ReadWrite))
        {
            Assert.IsInRange(Size / 2, Size * 6L / 10, file.Length);
            file.Position = 1000;
            file.WriteByte((byte)(content[1000] ^ 0xFF));
        }

        await using var bob = TasksClient.Create(address, bobsData, "bob", "team-1", faulty);
        await Assert.ThrowsExactlyAsync<BsyncBlobCorruptedException>(() => bob.DownloadAsync(received));
        Assert.IsInRange(Size * 3L / 10, Size / 2, faults.DownloadBytes - downloadedBeforeRestart); // resumed, not restarted
        Assert.IsNull(bob.OpenAttachment(received));
        Assert.IsFalse(File.Exists(partial));

        bob.Pin("t1");
        await bob.SyncNowAsync();
        await using (var opened = bob.OpenAttachment(received))
        {
            Assert.AreEqual(sha256, Convert.ToHexStringLower(await SHA256.HashDataAsync(opened!)));
        }

        // 5. Reads follow task access: another team cannot read the blob, and learns nothing from uploading the same
        //    bytes, which it must send in full (the object is still stored once).
        await using var eve = TasksClient.Create(address, Path.Combine(_data, "eve"), "eve", "team-2");
        using var http = new HttpClient { BaseAddress = address };
        var token = await (await http.PostAsJsonAsync("api/token", new TokenRequest("eve", "team-2"), TasksJson.Default.TokenRequest)).Content.ReadFromJsonAsync(TasksJson.Default.TokenResponse);
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.Token);
        Assert.AreEqual(HttpStatusCode.NotFound, (await http.GetAsync($"sync/blobs/{sha256}")).StatusCode);

        await eve.Tasks.SaveAsync(new TaskDocument { Id = "e1", Title = "Same file" });
        await eve.AttachAsync("e1", new MemoryStream(content), "copy.bin", "application/octet-stream");
        Assert.AreEqual(Size, await eve.UploadAttachmentsAsync());
        await eve.SyncNowAsync();
        Assert.AreEqual(HttpStatusCode.OK, (await http.GetAsync($"sync/blobs/{sha256}", HttpCompletionOption.ResponseHeadersRead)).StatusCode);
        Assert.ContainsSingle(Directory.EnumerateFiles(objects, "*", SearchOption.AllDirectories));
        Assert.AreEqual(2, await _database.ScalarAsync("SELECT count(*) FROM dbo.TenantBlobs"));

        // 6. Eviction removes unpinned, synced content, never what a pending task still has to upload.
        faults.Offline = true;
        await alice.Tasks.SaveAsync(new TaskDocument { Id = "t2", Title = "Draft" });
        var draft = await alice.AttachAsync("t2", new MemoryStream([1, 2, 3]), "draft.txt", "text/plain");
        await alice.EvictAsync(0);

        Assert.IsNull(alice.OpenAttachment(blob));
        await using (var kept = alice.OpenAttachment(draft))
        {
            Assert.IsNotNull(kept); // the pending task still has to upload it
        }

        faults.Offline = false;
        await alice.SyncNowAsync();
        Assert.AreEqual(BsyncItemState.Synced, (await alice.Tasks.GetItemStatusAsync("t2"))!.State);
        Assert.AreEqual(Size, await alice.DownloadAsync(blob)); // evicted content comes back on demand
    }

    [TestMethod(DisplayName = "F2 I01 I16: an interrupted bundle update keeps the previous revision in use and reported, across a restart; completion switches revision at once")]
    public async Task BundleSwitchesAtomically()
    {
        var address = FreeAddress();
        await using var server = await StartServerAsync(address);
        await server.StartAsync();
        var big = new byte[20 * 1024 * 1024];
        new Random(7).NextBytes(big);

        // The back office uploads content and publishes revision 1.
        await using var carol = TasksClient.Create(address, Path.Combine(_data, "carol"), "carol", "team-1");
        using var office = await SignedInAsync(address, "carol", "team-1");
        var a1 = await carol.UploadContentAsync(new MemoryStream("v1"u8.ToArray()), "a.txt", "text/plain");
        var b = await carol.UploadContentAsync(new MemoryStream(new byte[2 * 1024 * 1024]), "b.bin", "application/octet-stream");
        Assert.AreEqual(HttpStatusCode.OK, (await office.PostAsJsonAsync("api/bundles", new PublishBundle("handbook", [a1, b]), TasksJson.Default.PublishBundle)).StatusCode);

        var faults = new Faults();
        var bobsData = Path.Combine(_data, "bob");
        await using (var first = TasksClient.Create(address, bobsData, "bob", "team-1", inner => new FaultyHandler(faults) { InnerHandler = inner }))
        {
            await first.SyncNowAsync();
            Assert.AreEqual(new BundleState("handbook", 1, 1, [], 0), await first.GetBundleStateAsync("handbook") with { Missing = [] });
            Assert.IsTrue((await first.GetBundleStateAsync("handbook")).IsCurrent);
            Assert.AreEqual("v1", await ReadItemAsync(first, first.GetActiveBundle("handbook")!, "a.txt"));

            // Revision 2 changes a.txt and adds a 20 MiB file; the device's update drops halfway through that file.
            var a2 = await carol.UploadContentAsync(new MemoryStream("v2"u8.ToArray()), "a.txt", "text/plain");
            var c = await carol.UploadContentAsync(new MemoryStream(big), "c.bin", "application/octet-stream");
            Assert.AreEqual(HttpStatusCode.OK, (await office.PostAsJsonAsync("api/bundles", new PublishBundle("handbook", [a2, b, c]), TasksJson.Default.PublishBundle)).StatusCode);
            faults.CutDownloadAfter = faults.DownloadBytes + (10 * 1024 * 1024);
            await Assert.ThrowsAsync<IOException>(() => first.SyncNowAsync());

            var interrupted = await first.GetBundleStateAsync("handbook");
            Assert.AreEqual((1L, 2L, false, true), (interrupted.ActiveRevision, interrupted.LatestRevision, interrupted.IsCurrent, interrupted.IsAvailable));
            Assert.AreSequenceEqual(["c.bin"], interrupted.Missing);
            Assert.IsInRange(1, (big.Length / 2) + 1024, interrupted.BytesRemaining); // about half (a.txt v2 took 2 bytes of the budget)
            Assert.AreEqual("v1", await ReadItemAsync(first, first.GetActiveBundle("handbook")!, "a.txt")); // a.txt v2 is on the device, unused
        }

        // After a restart, the device still uses and reports revision 1; the next update completes and switches.
        await using var bob = TasksClient.Create(address, bobsData, "bob", "team-1", inner => new FaultyHandler(faults) { InnerHandler = inner });
        var restarted = await bob.GetBundleStateAsync("handbook");
        Assert.AreEqual((1L, 2L), (restarted.ActiveRevision, restarted.LatestRevision));
        Assert.AreEqual("v1", await ReadItemAsync(bob, bob.GetActiveBundle("handbook")!, "a.txt"));

        var downloadedBefore = faults.DownloadBytes;
        await bob.SyncNowAsync();
        var complete = await bob.GetBundleStateAsync("handbook");
        var active = bob.GetActiveBundle("handbook")!;

        Assert.AreEqual((2L, 2L, true, 0L), (complete.ActiveRevision, complete.LatestRevision, complete.IsCurrent, complete.BytesRemaining));
        Assert.IsInRange(1, (big.Length / 2) + 1024, faults.DownloadBytes - downloadedBefore); // resumed: the other half
        Assert.AreEqual(2, active.Revision);
        Assert.AreEqual("v2", await ReadItemAsync(bob, active, "a.txt"));
        await using (var item = bob.OpenAttachment(active.Items.Single(i => i.FileName == "c.bin")))
        {
            Assert.AreEqual(Convert.ToHexStringLower(SHA256.HashData(big)), Convert.ToHexStringLower(await SHA256.HashDataAsync(item!)));
        }

        // Replicas cannot write bundles, and another team cannot read their content.
        await Assert.ThrowsExactlyAsync<BsyncReadOnlyException>(() => bob.Bundles.SaveAsync(new BundleManifest { Id = "forged" }));
        using var eve = await SignedInAsync(address, "eve", "team-2");
        Assert.AreEqual(HttpStatusCode.NotFound, (await eve.GetAsync($"sync/blobs/{active.Items.Single(i => i.FileName == "c.bin").Sha256}")).StatusCode);
    }

    private static async Task<HttpClient> SignedInAsync(Uri address, string user, string tenant)
    {
        var http = new HttpClient { BaseAddress = address };
        var token = await (await http.PostAsJsonAsync("api/token", new TokenRequest(user, tenant), TasksJson.Default.TokenRequest)).Content.ReadFromJsonAsync(TasksJson.Default.TokenResponse);
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.Token);
        return http;
    }

    private static async Task<string> ReadItemAsync(TasksClient client, BundleManifest manifest, string name)
    {
        await using var stream = client.OpenAttachment(manifest.Items.Single(i => i.FileName == name))!;
        return await new StreamReader(stream).ReadToEndAsync();
    }

    [TestMethod(DisplayName = "F1: the janitor removes content nothing references after the grace period, with its upload records; referenced content stays")]
    public async Task UnreferencedContentIsCollected()
    {
        var address = FreeAddress();
        await using var server = await StartServerAsync(address);
        await server.StartAsync();
        await using var alice = TasksClient.Create(address, Path.Combine(_data, "alice"), "alice", "team-1");
        await alice.Tasks.SaveAsync(new TaskDocument { Id = "kept", Title = "Kept" });
        await alice.Tasks.SaveAsync(new TaskDocument { Id = "gone", Title = "Gone" });
        await alice.AttachAsync("kept", new MemoryStream([1, 2, 3]), "kept.bin", "application/octet-stream");
        var dropped = await alice.AttachAsync("gone", new MemoryStream([4, 5, 6]), "gone.bin", "application/octet-stream");
        await alice.SyncNowAsync();
        await alice.Tasks.DeleteAsync("gone"); // its attachment row goes with it
        await alice.SyncNowAsync();
        var objects = Path.Combine(_data, "server-blobs", "objects");
        var janitor = server.Services.GetRequiredService<BlobJanitor>();

        var early = await janitor.CollectAsync(TimeSpan.FromHours(1)); // within the grace period: nothing goes
        var late = await janitor.CollectAsync(TimeSpan.Zero);

        Assert.AreEqual((0, 0, 0), early);
        Assert.AreEqual((1, 0, 1), late);
        Assert.ContainsSingle(Directory.EnumerateFiles(objects, "*", SearchOption.AllDirectories));
        Assert.IsFalse(File.Exists(Path.Combine(objects, dropped.Sha256[..2], dropped.Sha256)));
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT count(*) FROM dbo.TenantBlobs"));
    }

    [TestMethod(DisplayName = "F1 I01: with an S3-compatible store, attachments land in the bucket once and downloads resume from presigned URLs")]
    [S3Condition]
    public async Task AttachmentsInObjectStorage()
    {
        var serviceUrl = Environment.GetEnvironmentVariable("BSYNC_S3")!;
        var bucket = $"bsync-{Guid.NewGuid():N}";
        using var s3 = new Amazon.S3.AmazonS3Client(
            new Amazon.Runtime.BasicAWSCredentials("test", "test"),
            new Amazon.S3.AmazonS3Config { ServiceURL = serviceUrl, ForcePathStyle = true, AuthenticationRegion = "us-east-1" });
        await s3.PutBucketAsync(bucket);
        var content = new byte[6 * 1024 * 1024];
        new Random(11).NextBytes(content);
        var sha256 = Convert.ToHexStringLower(SHA256.HashData(content));
        var address = FreeAddress();
        await using var server = await StartServerAsync(address, new Dictionary<string, string>
        {
            ["Tasks:S3:ServiceUrl"] = serviceUrl,
            ["Tasks:S3:Bucket"] = bucket,
            ["Tasks:S3:AccessKey"] = "test",
            ["Tasks:S3:SecretKey"] = "test",
        });
        await server.StartAsync();

        var sent = new Faults { CutUploadAfter = content.Length / 2 };
        await using var alice = TasksClient.Create(address, Path.Combine(_data, "alice"), "alice", "team-1", inner => new FaultyHandler(sent) { InnerHandler = inner });
        await alice.Tasks.SaveAsync(new TaskDocument { Id = "t1", Title = "Report" });
        var blob = await alice.AttachAsync("t1", new MemoryStream(content), "report.bin", "application/octet-stream");
        await Assert.ThrowsAsync<HttpRequestException>(() => alice.SyncNowAsync()); // the upload is cut off
        await alice.SyncNowAsync(); // and sent again, whole, before the task

        var stored = await s3.GetObjectMetadataAsync(bucket, $"objects/{sha256[..2]}/{sha256}");
        Assert.AreEqual(content.Length, stored.ContentLength);
        Assert.AreEqual(2, sent.UploadedElsewhere); // both attempts went straight to the bucket, not through the application server
        Assert.AreEqual(content.Length + (content.Length / 2), sent.UploadBytes); // a presigned upload restarts from the beginning
        Assert.IsEmpty((await s3.ListObjectsV2Async(new Amazon.S3.Model.ListObjectsV2Request { BucketName = bucket, Prefix = "uploads/" })).S3Objects ?? []);
        Assert.IsEmpty(Directory.EnumerateFiles(Path.Combine(_data, "server-blobs"), "*", SearchOption.AllDirectories)); // nothing kept on the server

        var faults = new Faults { CutDownloadAfter = content.Length / 2 };
        await using var bob = TasksClient.Create(address, Path.Combine(_data, "bob"), "bob", "team-1", inner => new FaultyHandler(faults) { InnerHandler = inner });
        await bob.SyncNowAsync();
        await Assert.ThrowsAsync<IOException>(() => bob.DownloadAsync(blob));
        var resumed = await bob.DownloadAsync(blob);

        Assert.IsInRange(1, content.Length / 2, resumed); // the rest only, by a range request to the presigned URL
        Assert.AreEqual(2, faults.ServedElsewhere); // both downloads were served by the object store, not the application server
        await using (var opened = bob.OpenAttachment(blob))
        {
            Assert.AreEqual(sha256, Convert.ToHexStringLower(await SHA256.HashDataAsync(opened!)));
        }

        using var eve = await SignedInAsync(address, "eve", "team-2");
        Assert.AreEqual(HttpStatusCode.NotFound, (await eve.GetAsync($"sync/blobs/{sha256}")).StatusCode); // no URL for others
        Assert.AreEqual(HttpStatusCode.NotFound, (await eve.GetAsync($"sync/blobs/{sha256}/download")).StatusCode);

        // A whole presigned PUT can finish after its caller abandons the job. It remains staging, never a held blob.
        await s3.PutObjectAsync(new Amazon.S3.Model.PutObjectRequest
        { BucketName = bucket, Key = "uploads/abandoned", ContentBody = "abandoned upload" });
        var janitor = server.Services.GetRequiredService<BlobJanitor>();
        Assert.AreEqual((0, 0, 0), await janitor.CollectAsync(TimeSpan.FromHours(1)));
        Assert.AreEqual((0, 1, 0), await janitor.CollectAsync(TimeSpan.Zero));
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT count(*) FROM dbo.TenantBlobs"));
        Assert.IsTrue((await s3.GetObjectMetadataAsync(bucket, $"objects/{sha256[..2]}/{sha256}")).ContentLength > 0);
        await alice.Tasks.DeleteAsync("t1");
        await alice.SyncNowAsync();
        Assert.AreEqual((1, 0, 1), await janitor.CollectAsync(TimeSpan.Zero));
        Assert.AreEqual(0, await _database.ScalarAsync("SELECT count(*) FROM dbo.TenantBlobs"));
        Assert.IsEmpty((await s3.ListObjectsV2Async(new Amazon.S3.Model.ListObjectsV2Request { BucketName = bucket })).S3Objects ?? []);
        await s3.DeleteBucketAsync(bucket);
    }

    /// <summary>Faults injected into one client's HTTP traffic, and what crossed the network.</summary>
    private sealed class Faults
    {
        public long CutUploadAfter = long.MaxValue;

        public long CutDownloadAfter = long.MaxValue;

        public volatile bool LoseFinishResponse;

        public volatile bool Offline;

        public long UploadBytes;

        public long DownloadBytes;

        public int ServedElsewhere;

        public int UploadedElsewhere;
    }

    /// <summary>Drops connections part-way through blob transfers, loses a response, or fails everything (offline).</summary>
    private sealed class FaultyHandler(Faults faults) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (faults.Offline)
            {
                throw new HttpRequestException("No network (test).");
            }

            var path = request.RequestUri!.AbsolutePath;
            var port = request.RequestUri.Port; // following a redirect changes the request's URI in place
            if (request.Method == HttpMethod.Put && path.Contains("/uploads/", StringComparison.Ordinal) && request.Content is { } body)
            {
                var bytes = await body.ReadAsByteArrayAsync(cancellationToken);
                if (!path.StartsWith("/sync/", StringComparison.Ordinal))
                {
                    Interlocked.Increment(ref faults.UploadedElsewhere); // a presigned object-store URL
                }

                var before = Interlocked.Add(ref faults.UploadBytes, bytes.Length) - bytes.Length;
                if (before + bytes.Length > Interlocked.Read(ref faults.CutUploadAfter))
                {
                    // The connection drops after part of this chunk was sent.
                    var kept = (int)Math.Max(0, faults.CutUploadAfter - before);
                    Interlocked.Exchange(ref faults.CutUploadAfter, long.MaxValue);
                    Interlocked.Add(ref faults.UploadBytes, kept - bytes.Length);
                    request.Content = new DroppedContent(bytes, kept);
                }
                else
                {
                    request.Content = new ByteArrayContent(bytes);
                }
            }

            var response = await base.SendAsync(request, cancellationToken);
            if (faults.LoseFinishResponse && path.EndsWith("/uploads/finish", StringComparison.Ordinal) && response.IsSuccessStatusCode)
            {
                faults.LoseFinishResponse = false;
                response.Dispose();
                throw new HttpRequestException("The response was lost (test).");
            }

            if (request.Method == HttpMethod.Get && path.StartsWith("/sync/blobs/", StringComparison.Ordinal) && response.IsSuccessStatusCode)
            {
                if (response.RequestMessage?.RequestUri is { } final && final.Port != port)
                {
                    Interlocked.Increment(ref faults.ServedElsewhere); // redirected to the object store
                }

                response.Content = new StreamContent(new DroppingStream(await response.Content.ReadAsStreamAsync(cancellationToken), faults));
            }

            return response;
        }
    }

    /// <summary>Request content whose connection drops after <c>kept</c> bytes.</summary>
    private sealed class DroppedContent(byte[] bytes, int kept) : HttpContent
    {
        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            await stream.WriteAsync(bytes.AsMemory(0, kept));
            await stream.FlushAsync();
            throw new IOException("The connection dropped (test).");
        }

        protected override bool TryComputeLength(out long length)
        {
            length = bytes.Length;
            return true;
        }
    }

    /// <summary>A response body that counts what arrives and drops at the configured point.</summary>
    private sealed class DroppingStream(Stream inner, Faults faults) : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var cut = Interlocked.Read(ref faults.CutDownloadAfter);
            var room = cut - Interlocked.Read(ref faults.DownloadBytes);
            if (room <= 0)
            {
                Interlocked.Exchange(ref faults.CutDownloadAfter, long.MaxValue);
                throw new IOException("The connection dropped (test).");
            }

            var read = await inner.ReadAsync(buffer[..(int)Math.Min(buffer.Length, room)], cancellationToken);
            Interlocked.Add(ref faults.DownloadBytes, read);
            return read;
        }

        public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    /// <summary>Which responses were lost; shared by the handlers of one client's transports.</summary>
    private sealed class LostResponses(string path)
    {
        public string Path { get; } = path;

        public int Count;
    }

    /// <summary>Sends the first matching request, then loses its response, as a dropped connection would.</summary>
    private sealed class LoseFirstResponse(LostResponses lost) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);
            if (request.RequestUri!.AbsolutePath.EndsWith(lost.Path, StringComparison.Ordinal)
                && response.IsSuccessStatusCode
                && Interlocked.CompareExchange(ref lost.Count, 1, 0) == 0)
            {
                response.Dispose();
                throw new HttpRequestException("The connection was closed before the response arrived (test).");
            }

            return response;
        }
    }

    [TestMethod(DisplayName = "B5 I07: sync and the API refuse callers without a bearer token")]
    public async Task RequiresBearerToken()
    {
        var address = FreeAddress();
        await using var server = await StartServerAsync(address);
        await server.StartAsync();
        using var http = new HttpClient { BaseAddress = address };

        var pull = await http.PostAsync($"sync/collections/{TasksJson.Collection}/pull", new StringContent("{}"));
        var api = await http.PostAsJsonAsync("api/tasks", new NewTask("x", "y"), TasksJson.Default.NewTask);

        Assert.AreEqual(HttpStatusCode.Unauthorized, pull.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, api.StatusCode);
    }

    [TestMethod(DisplayName = "B5 A1: outside Development the sample issues no development tokens and needs a configured signing key")]
    public async Task DevelopmentTokensOnlyInDevelopment()
    {
        void Production(WebApplicationBuilder builder, Uri? address, string? signingKey)
        {
            if (address is not null)
            {
                builder.WebHost.UseUrls(address.ToString());
            }

            builder.Environment.EnvironmentName = "Production";
            builder.Configuration["ConnectionStrings:Tasks"] = _database.ConnectionString;
            builder.Configuration["Tasks:BlobDirectory"] = Path.Combine(_data, "server-blobs");
            builder.Configuration["Tasks:SigningKey"] = signingKey;
            builder.Logging.ClearProviders();
        }

        // No key of its own: there is nothing to validate tokens with, so it does not start (no key shared by every copy).
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => TasksServer.BuildAsync([], builder => Production(builder, null, null)));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => TasksServer.BuildAsync([], builder => Production(builder, null, "too-short")));

        var address = FreeAddress();
        await using var server = await TasksServer.BuildAsync([], builder => Production(builder, address, _signingKey));
        await server.StartAsync();
        using var http = new HttpClient { BaseAddress = address };
        var token = await http.PostAsJsonAsync("api/token", new TokenRequest("mallory", "team-1"), TasksJson.Default.TokenRequest);

        // The route is not mapped: the request reaches the client app's fallback page, not a token.
        Assert.IsFalse(token.IsSuccessStatusCode && token.Content.Headers.ContentType?.MediaType == "application/json", $"{token.StatusCode} {token.Content.Headers.ContentType}");
    }
}
