using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>
/// Task F1: the blob routes (<see cref="BsyncBlobEndpoints"/>), <see cref="BsyncHttpBlobTransfer"/>, <see cref="BsyncFileBlobCache"/>,
/// <see cref="BsyncFileSystemBlobStore"/>, <see cref="BsyncBlobCollector"/> and the blob metrics (task H). The tests of this
/// class run one at a time, so the meters see only their transfers.
/// </summary>
[TestClass]
// These assertions intentionally sum process-wide counters. Other transfer tests must not contribute concurrently.
[DoNotParallelize]
public sealed class BlobRouteTests : IDisposable
{
    // Its parent is the test's own folder too, so a file that leaves the root is found without searching the shared temp folder.
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bsync-blobs-" + Guid.NewGuid().ToString("N"), "root");

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path.GetDirectoryName(_root)!, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    /// <summary>Holds per scope; a scope may read what it holds plus what <see cref="Grant"/> allows.</summary>
    private sealed class Access : IBsyncBlobAccess
    {
        private readonly ConcurrentDictionary<(string Scope, string Sha256), long> _held = new();
        private readonly ConcurrentDictionary<(string Scope, string Sha256), bool> _granted = new();

        public int Recorded;

        /// <summary>Makes the next <see cref="RecordAsync"/> fail, as a database fault would.</summary>
        public bool FailNextRecord;

        public void Grant(string scope, string sha256) => _granted[(scope, sha256)] = true;

        public Task<bool> HoldsAsync(BsyncCallContext caller, string sha256, CancellationToken cancellationToken = default) =>
            Task.FromResult(_held.ContainsKey((caller.Scope, sha256)));

        public Task RecordAsync(BsyncCallContext caller, string sha256, long size, CancellationToken cancellationToken = default)
        {
            if (FailNextRecord)
            {
                FailNextRecord = false;
                throw new IOException("The access table is unavailable.");
            }

            Interlocked.Increment(ref Recorded);
            _held[(caller.Scope, sha256)] = size;
            return Task.CompletedTask;
        }

        public Task<bool> CanReadAsync(BsyncCallContext caller, string sha256, CancellationToken cancellationToken = default) =>
            Task.FromResult(_held.ContainsKey((caller.Scope, sha256)) || _granted.ContainsKey((caller.Scope, sha256)));
    }

    /// <summary>
    /// A store offering presigned uploads, as an object store does: the "presigned URL" is a route of the test server that
    /// writes the whole body into the partial upload without authentication.
    /// </summary>
    private sealed class PresigningStore(BsyncFileSystemBlobStore inner) : IBsyncBlobStore
    {
        public Task<bool> ExistsAsync(string sha256, CancellationToken cancellationToken = default) => inner.ExistsAsync(sha256, cancellationToken);

        public Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default) => inner.OpenReadAsync(sha256, cancellationToken);

        public Task<long> GetReceivedAsync(string upload, CancellationToken cancellationToken = default) => inner.GetReceivedAsync(upload, cancellationToken);

        public Task<long?> AppendAsync(string upload, long offset, Stream content, long limit, CancellationToken cancellationToken = default) =>
            inner.AppendAsync(upload, offset, content, limit, cancellationToken);

        public Task<bool> CompleteAsync(string upload, string sha256, CancellationToken cancellationToken = default) => inner.CompleteAsync(upload, sha256, cancellationToken);

        public Task<Uri?> PresignWriteAsync(string upload, long size, TimeSpan validity, CancellationToken cancellationToken = default) =>
            Task.FromResult<Uri?>(new Uri($"http://localhost/direct/{upload}"));

        public Task<Uri?> PresignReadAsync(string sha256, TimeSpan validity, CancellationToken cancellationToken = default) =>
            Task.FromResult<Uri?>(new Uri($"http://localhost/direct-read/{sha256}"));

        public IAsyncEnumerable<(string Sha256, DateTimeOffset Stored)> ListAsync(CancellationToken cancellationToken = default) => inner.ListAsync(cancellationToken);

        public Task<bool> TouchAsync(string sha256, CancellationToken cancellationToken = default) => inner.TouchAsync(sha256, cancellationToken);

        public Task DeleteAsync(string sha256, CancellationToken cancellationToken = default) => inner.DeleteAsync(sha256, cancellationToken);

        public Task<bool> DeleteStaleAsync(string sha256, DateTimeOffset storedBefore, CancellationToken cancellationToken = default) =>
            inner.DeleteStaleAsync(sha256, storedBefore, cancellationToken);

        public Task<int> PurgePartialsAsync(DateTimeOffset before, CancellationToken cancellationToken = default) => inner.PurgePartialsAsync(before, cancellationToken);

        public Task DiscardPartialAsync(string upload, CancellationToken cancellationToken = default) => inner.DiscardPartialAsync(upload, cancellationToken);
    }

    /// <summary>Counts the touches and existence checks the routes ask of the file store.</summary>
    private sealed class CountingStore(BsyncFileSystemBlobStore inner) : IBsyncBlobStore
    {
        public int Touches;

        public int Exists;

        public Task<bool> ExistsAsync(string sha256, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Exists);
            return inner.ExistsAsync(sha256, cancellationToken);
        }

        public Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default) => inner.OpenReadAsync(sha256, cancellationToken);

        public Task<long> GetReceivedAsync(string upload, CancellationToken cancellationToken = default) => inner.GetReceivedAsync(upload, cancellationToken);

        public Task<long?> AppendAsync(string upload, long offset, Stream content, long limit, CancellationToken cancellationToken = default) =>
            inner.AppendAsync(upload, offset, content, limit, cancellationToken);

        public Task<bool> CompleteAsync(string upload, string sha256, CancellationToken cancellationToken = default) => inner.CompleteAsync(upload, sha256, cancellationToken);

        public Task<long?> GetCompletedSizeAsync(string upload, string sha256, CancellationToken cancellationToken = default) => inner.GetCompletedSizeAsync(upload, sha256, cancellationToken);

        public Task ForgetCompletedAsync(string upload, CancellationToken cancellationToken = default) => inner.ForgetCompletedAsync(upload, cancellationToken);

        public IAsyncEnumerable<(string Sha256, DateTimeOffset Stored)> ListAsync(CancellationToken cancellationToken = default) => inner.ListAsync(cancellationToken);

        public Task<bool> TouchAsync(string sha256, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Touches);
            return inner.TouchAsync(sha256, cancellationToken);
        }

        public Task DeleteAsync(string sha256, CancellationToken cancellationToken = default) => inner.DeleteAsync(sha256, cancellationToken);

        public Task<int> PurgePartialsAsync(DateTimeOffset before, CancellationToken cancellationToken = default) => inner.PurgePartialsAsync(before, cancellationToken);
    }

    private sealed class Host(WebApplication app, BsyncFileSystemBlobStore files, Access access) : IAsyncDisposable
    {
        public BsyncFileSystemBlobStore Files => files;

        public Access Access => access;

        public int DirectPuts;

        public HttpClient Client(string tenant)
        {
            var client = app.GetTestServer().CreateClient();
            client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "user-" + tenant);
            client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, tenant);
            return client;
        }

        public HttpClient Anonymous() => app.GetTestServer().CreateClient();

        public ValueTask DisposeAsync() => app.DisposeAsync();
    }

    private async Task<Host> StartAsync(bool presign = false, long maxSize = 200L * 1024 * 1024, bool requireProtocolHeader = false,
        Func<BsyncCallContext, string, long, CancellationToken, ValueTask<bool>>? quota = null,
        Func<BsyncFileSystemBlobStore, IBsyncBlobStore>? wrap = null, TimeProvider? time = null, int maxPartials = 64, long maxPartialBytes = 2L * 1024 * 1024 * 1024)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
        builder.Services.AddAuthorization();
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        var files = new BsyncFileSystemBlobStore(Path.Combine(_root, "server"));
        var access = new Access();
        Host? host = null;
        IBsyncBlobStore store = wrap?.Invoke(files) ?? (presign ? new PresigningStore(files) : files);
        app.MapBitBsyncBlobs(
                store,
                access,
                new BsyncEndpointOptions { SupportedSchemas = new HashSet<string>(["blobs-v1"]), ResolveScope = http => http.User.FindFirst("tenant")?.Value, TimeProvider = time ?? TimeProvider.System },
                new BsyncBlobEndpointOptions { MaxSize = maxSize, RequireProtocolHeader = requireProtocolHeader, AuthorizeUploadAsync = quota, MaxPartialUploadsPerScope = maxPartials, MaxPartialBytesPerScope = maxPartialBytes })
            .RequireAuthorization();
        app.MapPut("/direct/{upload}", (RequestDelegate)(async http =>
        {
            Interlocked.Increment(ref host!.DirectPuts);
            var upload = (string)http.Request.RouteValues["upload"]!;
            File.Delete(files.UploadFile(upload)); // a PUT replaces the object
            await files.AppendAsync(upload, 0, http.Request.Body, long.MaxValue, http.RequestAborted);
            http.Response.StatusCode = StatusCodes.Status200OK;
        }));
        await app.StartAsync();
        host = new Host(app, files, access);
        return host;
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task TicketAuthorizationAndProxyRemainCompatibleWithLegacyRead(bool presign)
    {
        await using var host = await StartAsync(presign);
        using var client = host.Client("team-1");
        var cache = new BsyncFileBlobCache(Path.Combine(_root, "ticket-cache"));
        var blob = await cache.ImportAsync(new MemoryStream(Content(1024, 3)));
        await new BsyncHttpBlobTransfer(client, new() { DirectUploads = false }).UploadAsync(cache, blob.Sha256);
        using var ticket = await client.GetAsync($"sync/blobs/{blob.Sha256}/download");
        Assert.AreEqual(HttpStatusCode.OK, ticket.StatusCode);
        Assert.IsTrue(ticket.Headers.CacheControl!.NoStore);
        using var json = System.Text.Json.JsonDocument.Parse(await ticket.Content.ReadAsStringAsync());
        Assert.AreEqual(1, json.RootElement.GetProperty("schema").GetInt32());
        Assert.AreEqual(presign ? System.Text.Json.JsonValueKind.String : System.Text.Json.JsonValueKind.Null, json.RootElement.GetProperty("downloadUrl").ValueKind);
        using var stranger = host.Client("team-2");
        Assert.AreEqual(HttpStatusCode.NotFound, (await stranger.GetAsync($"sync/blobs/{blob.Sha256}/download")).StatusCode);
        using var legacy = await client.GetAsync($"sync/blobs/{blob.Sha256}");
        Assert.AreEqual(presign ? HttpStatusCode.TemporaryRedirect : HttpStatusCode.OK, legacy.StatusCode);
        using var proxy = await client.GetAsync($"sync/blobs/{blob.Sha256}?proxy=1");
        Assert.AreSequenceEqual(Content(1024, 3), await proxy.Content.ReadAsByteArrayAsync());
        if (!presign)
        {
            var target = new BsyncFileBlobCache(Path.Combine(_root, "ticket-target"));
            Assert.AreEqual(blob.Size, await new BsyncHttpBlobTransfer(client, new() { DownloadTickets = true }).DownloadAsync(target, blob.Sha256, blob.Size));
        }
    }

    [TestMethod(DisplayName = "A12: with RequireProtocolHeader, blob routes refuse requests without Bsync-Protocol except plain reads")]
    public async Task ProtocolHeaderIsRequiredWhenConfigured()
    {
        await using var host = await StartAsync(requireProtocolHeader: true);
        using var client = host.Client("team-1");
        var (cache, sha256) = await CachedAsync("header-source", Content(2048, 5));
        await new BsyncHttpBlobTransfer(client, new() { DirectUploads = false, ChunkSize = 1024 }).UploadAsync(cache, sha256);

        using var start = await client.PostAsync($"sync/blobs/{sha256}/uploads?size=1", null);
        using var finish = await client.PostAsync($"sync/blobs/{sha256}/uploads/finish", null);
        using var ticket = await client.GetAsync($"sync/blobs/{sha256}/download");
        using var proxied = await client.GetAsync($"sync/blobs/{sha256}?proxy=1");
        using var plain = await client.GetAsync($"sync/blobs/{sha256}");

        Assert.AreEqual(HttpStatusCode.BadRequest, start.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, finish.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, ticket.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, proxied.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, plain.StatusCode); // may redirect to an object store: exempt
        var target = new BsyncFileBlobCache(Path.Combine(_root, "header-target"));
        Assert.AreEqual(2048L, await new BsyncHttpBlobTransfer(client, new() { DownloadTickets = true }).DownloadAsync(target, sha256, 2048));
    }

    [TestMethod(DisplayName = "A13: a finish repeated after recording access failed succeeds without uploading again")]
    public async Task FinishIsRetrySafe()
    {
        await using var host = await StartAsync();
        using var client = host.Client("team-1");
        var content = Content(3000, 7);
        var sha256 = Sha(content);
        await client.PostAsync($"sync/blobs/{sha256}/uploads?size={content.Length}", null);
        using (var append = await client.PutAsync($"sync/blobs/{sha256}/uploads/0", new ByteArrayContent(content)))
        {
            Assert.AreEqual(HttpStatusCode.OK, append.StatusCode);
        }

        host.Access.FailNextRecord = true;
        await Assert.ThrowsAsync<Exception>(async () => (await client.PostAsync($"sync/blobs/{sha256}/uploads/finish", null)).EnsureSuccessStatusCode());
        using var retried = await client.PostAsync($"sync/blobs/{sha256}/uploads/finish", null);
        using var status = System.Text.Json.JsonDocument.Parse(await retried.Content.ReadAsStringAsync());

        Assert.AreEqual(HttpStatusCode.OK, retried.StatusCode);
        Assert.IsTrue(status.RootElement.GetProperty("complete").GetBoolean());
        Assert.AreEqual(content.Length, status.RootElement.GetProperty("received").GetInt64());
        Assert.AreEqual(1, host.Access.Recorded);
        Assert.AreSequenceEqual(content, await (await client.GetAsync($"sync/blobs/{sha256}")).Content.ReadAsByteArrayAsync());
    }

    [TestMethod(DisplayName = "A13: a finish for an upload the server no longer holds restarts it instead of reporting corruption")]
    public async Task FinishWithoutPartialRestarts()
    {
        await using var host = await StartAsync();
        using var client = host.Client("team-1");
        var sha256 = Sha(Content(100, 8));

        using var finish = await client.PostAsync($"sync/blobs/{sha256}/uploads/finish", null);
        using var status = System.Text.Json.JsonDocument.Parse(await finish.Content.ReadAsStringAsync());

        Assert.AreEqual(HttpStatusCode.OK, finish.StatusCode);
        Assert.IsFalse(status.RootElement.GetProperty("complete").GetBoolean());
        Assert.AreEqual(0, status.RootElement.GetProperty("received").GetInt64());
    }

    [TestMethod(DisplayName = "B9: an upload the application's quota refuses is answered 413 blob-quota-exceeded at start")]
    public async Task QuotaRefusesAtStart()
    {
        await using var host = await StartAsync(quota: (caller, _, size, _) => ValueTask.FromResult(caller.Scope != "team-1" || size <= 1000));
        var (cache, small) = await CachedAsync("quota", Content(800, 40));
        var (_, large) = await CachedAsync("quota", Content(1200, 41));

        Assert.AreEqual(800L, await new BsyncHttpBlobTransfer(host.Client("team-1"), new() { DirectUploads = false }).UploadAsync(cache, small));
        using var refused = await host.Client("team-1").PostAsync($"sync/blobs/{large}/uploads?size=1200", null);
        Assert.AreEqual(HttpStatusCode.RequestEntityTooLarge, refused.StatusCode);
        Assert.Contains("blob-quota-exceeded", await refused.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.AreEqual(1200L, await new BsyncHttpBlobTransfer(host.Client("team-2"), new() { DirectUploads = false }).UploadAsync(cache, large));
    }

    [TestMethod(DisplayName = "B9: the quota is asked again at finish with the size actually received")]
    public async Task QuotaRefusesAtFinish()
    {
        var asked = new List<long>();
        await using var host = await StartAsync(presign: true, quota: (_, _, size, _) =>
        {
            lock (asked) asked.Add(size);
            return ValueTask.FromResult(asked.Count == 1); // allowed to start, refused at finish
        });
        var (cache, sha256) = await CachedAsync("quota-finish", Content(900, 42));

        await Assert.ThrowsAsync<HttpRequestException>(() => new BsyncHttpBlobTransfer(host.Client("team-1"), new() { DirectClient = host.Anonymous() }).UploadAsync(cache, sha256));

        Assert.AreSequenceEqual([900L, 900L], asked);
        Assert.AreEqual(0, host.Access.Recorded);
        Assert.AreEqual(0, ObjectCount(_root));
    }

    [TestMethod(DisplayName = "B9: bytes appended without starting the upload are refused when the quota refuses them, and nothing is kept")]
    public async Task QuotaRefusesAppendWithoutStart()
    {
        var asked = new List<long>();
        await using var host = await StartAsync(quota: (_, _, size, _) =>
        {
            lock (asked) asked.Add(size);
            return ValueTask.FromResult(false);
        });
        using var client = host.Client("team-1");
        var content = Content(64 * 1024, 44);

        using var append = await client.PutAsync($"sync/blobs/{Sha(content)}/uploads/0", new ByteArrayContent(content));

        Assert.AreEqual(HttpStatusCode.RequestEntityTooLarge, append.StatusCode);
        Assert.Contains("blob-quota-exceeded", await append.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.AreSequenceEqual([(long)content.Length], asked);
        Assert.IsEmpty(Directory.EnumerateFiles(Path.Combine(_root, "server", "uploads"), "*.part"));
    }

    [TestMethod(DisplayName = "B9: every chunk is asked about with the size the upload reaches, so later chunks cannot grow it past the quota")]
    public async Task QuotaRefusesLaterAppendBeyondQuota()
    {
        var asked = new List<long>();
        await using var host = await StartAsync(quota: (_, _, size, _) =>
        {
            lock (asked) asked.Add(size);
            return ValueTask.FromResult(size <= 1000);
        });
        using var client = host.Client("team-1");
        var sha256 = Sha(Content(100, 45));

        using var first = await client.PutAsync($"sync/blobs/{sha256}/uploads/0", new ByteArrayContent(Content(1, 45)));
        using var later = await client.PutAsync($"sync/blobs/{sha256}/uploads/1", new ByteArrayContent(Content(64 * 1024, 46)));

        Assert.AreEqual(HttpStatusCode.OK, first.StatusCode);
        Assert.AreEqual(HttpStatusCode.RequestEntityTooLarge, later.StatusCode);
        Assert.Contains("blob-quota-exceeded", await later.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.AreSequenceEqual([1L, 1L + (64 * 1024)], asked);
        Assert.AreEqual(1L, await host.Files.GetReceivedAsync(BsyncFileSystemBlobStore.UploadKey("team-1", sha256)));
    }

    /// <summary>
    /// An object store in memory over staged uploads (<see cref="BsyncStagedBlobStore"/>); with <paramref name="createAtAnyOffset"/>
    /// it creates a missing partial upload whatever the offset, as the file system store did.
    /// </summary>
    private sealed class MemoryStagedStore(BsyncFileSystemBlobStore staging, bool createAtAnyOffset = false) : BsyncStagedBlobStore(staging)
    {
        public override Task<long?> AppendAsync(string upload, long offset, Stream content, long limit, CancellationToken cancellationToken = default)
        {
            if (createAtAnyOffset && !File.Exists(Staging.UploadFile(upload)))
            {
                File.Create(Staging.UploadFile(upload)).Dispose();
            }

            return base.AppendAsync(upload, offset, content, limit, cancellationToken);
        }

        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> _objects = new();

        protected override async Task WriteAsync(string sha256, Stream content, CancellationToken cancellationToken)
        {
            using var copy = new MemoryStream();
            await content.CopyToAsync(copy, cancellationToken);
            _objects[sha256] = copy.ToArray();
        }

        public override Task<bool> ExistsAsync(string sha256, CancellationToken cancellationToken = default) => Task.FromResult(_objects.ContainsKey(sha256));

        public override Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream?>(_objects.TryGetValue(sha256, out var bytes) ? new MemoryStream(bytes, writable: false) : null);

        public override async IAsyncEnumerable<(string Sha256, DateTimeOffset Stored)> ListAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            foreach (var key in _objects.Keys)
            {
                yield return (key, DateTimeOffset.UtcNow);
            }
        }

        public override Task DeleteAsync(string sha256, CancellationToken cancellationToken = default)
        {
            _objects.TryRemove(sha256, out _);
            return Task.CompletedTask;
        }
    }

    [TestMethod(DisplayName = "B9: a scope holds a bounded number of partial uploads and bytes in them; one more is refused with 429 blob-uploads-exceeded, other scopes and resumed uploads go on")]
    [DataRow("files")]
    [DataRow("staged")]
    public async Task PartialUploadsAreBoundedPerScope(string kind)
    {
        await using var host = await StartAsync(wrap: kind == "staged" ? files => new MemoryStagedStore(files) : null, maxPartials: 2, maxPartialBytes: 1000);
        using var client = host.Client("team-1");
        var shas = Enumerable.Range(0, 4).Select(i => Sha(Content(10_000, 70 + i))).ToList();

        // Two uploads left unfinished, by appending without starting and by starting.
        using var first = await client.PutAsync($"sync/blobs/{shas[0]}/uploads/0", new ByteArrayContent(Content(300, 1)));
        using var second = await client.PutAsync($"sync/blobs/{shas[1]}/uploads/0", new ByteArrayContent(Content(300, 2)));
        using var thirdStart = await client.PostAsync($"sync/blobs/{shas[2]}/uploads?size=10", null);
        using var thirdAppend = await client.PutAsync($"sync/blobs/{shas[2]}/uploads/0", new ByteArrayContent(Content(10, 3)));
        using var resumedWithin = await client.PutAsync($"sync/blobs/{shas[0]}/uploads/300", new ByteArrayContent(Content(300, 4)));
        using var resumedBeyond = await client.PutAsync($"sync/blobs/{shas[1]}/uploads/300", new ByteArrayContent(Content(200, 5)));
        using var otherScope = await host.Client("team-2").PutAsync($"sync/blobs/{shas[3]}/uploads/0", new ByteArrayContent(Content(900, 6)));

        Assert.AreEqual((HttpStatusCode.OK, HttpStatusCode.OK), (first.StatusCode, second.StatusCode));
        foreach (var refused in new[] { thirdStart, thirdAppend, resumedBeyond })
        {
            Assert.AreEqual(HttpStatusCode.TooManyRequests, refused.StatusCode);
            Assert.Contains("blob-uploads-exceeded", await refused.Content.ReadAsStringAsync(), StringComparison.Ordinal);
            Assert.IsNotNull(refused.Headers.RetryAfter);
        }

        Assert.AreEqual(HttpStatusCode.OK, resumedWithin.StatusCode); // 600 + 300 held of 1000
        Assert.AreEqual(HttpStatusCode.OK, otherScope.StatusCode);
        Assert.AreEqual(0L, await host.Files.GetReceivedAsync(BsyncFileSystemBlobStore.UploadKey("team-1", shas[2])));
        Assert.AreEqual<(int, long)?>((2, 900L), await host.Files.GetPartialUsageAsync("team-1"));

        // A finished upload frees its place.
        await host.Files.DiscardPartialAsync(BsyncFileSystemBlobStore.UploadKey("team-1", shas[1]));
        var cache = new BsyncFileBlobCache(Path.Combine(_root, "partials-cache"));
        var blob = await cache.ImportAsync(new MemoryStream(Content(300, 7)));
        await new BsyncHttpBlobTransfer(client, new() { DirectUploads = false }).UploadAsync(cache, blob.Sha256);
        Assert.AreEqual<(int, long)?>((1, 600L), await host.Files.GetPartialUsageAsync("team-1"));
    }

    [TestMethod(DisplayName = "B9: an append at a non-zero offset to an upload the store does not hold starts none past the bound: the file store creates nothing, and the routes count it as new for a store that would")]
    [DataRow("files")]
    [DataRow("creating")]
    public async Task AppendAtAClaimedOffsetCannotStartUploadsPastTheBound(string kind)
    {
        // The count was checked only when the client claimed offset 0, and the file store created the upload's file before
        // comparing the offset: empty appends at offset 1 started any number of partial uploads.
        await using var host = await StartAsync(wrap: kind == "creating" ? files => new MemoryStagedStore(files, createAtAnyOffset: true) : null, maxPartials: 2);
        using var client = host.Client("team-1");
        var shas = Enumerable.Range(0, 6).Select(i => Sha(Content(100, 110 + i))).ToList();

        var claimed = new List<HttpStatusCode>();
        foreach (var sha in shas.Take(5))
        {
            using var response = await client.PutAsync($"sync/blobs/{sha}/uploads/1", new ByteArrayContent([]));
            claimed.Add(response.StatusCode);
        }

        var usage = await host.Files.GetPartialUsageAsync("team-1");
        using var started = await client.PutAsync($"sync/blobs/{shas[5]}/uploads/0", new ByteArrayContent(Content(10, 1)));

        if (kind == "files")
        {
            Assert.IsTrue(claimed.All(status => status == HttpStatusCode.Conflict), string.Join(",", claimed));
            Assert.AreEqual<(int, long)?>((0, 0L), usage);
            Assert.IsNull(await host.Files.AppendAsync(BsyncFileSystemBlobStore.UploadKey("team-1", shas[0]), 1, new MemoryStream([1]), 100));
            Assert.IsFalse(File.Exists(host.Files.UploadFile(BsyncFileSystemBlobStore.UploadKey("team-1", shas[0]))));
            Assert.AreEqual(HttpStatusCode.OK, started.StatusCode);
        }
        else
        {
            Assert.AreEqual(2, claimed.Count(status => status == HttpStatusCode.Conflict), string.Join(",", claimed));
            Assert.AreEqual(3, claimed.Count(status => status == HttpStatusCode.TooManyRequests), string.Join(",", claimed));
            Assert.AreEqual<(int, long)?>((2, 0L), usage);
            Assert.AreEqual(HttpStatusCode.TooManyRequests, started.StatusCode);
        }
    }

    [TestMethod(DisplayName = "B9: concurrent appends of one scope cannot pass the partial-upload bounds together: a running append holds its place and bytes until it is stored")]
    [DataRow("bytes")]
    [DataRow("count")]
    public async Task ConcurrentAppendsCannotPassPartialBounds(string bound)
    {
        // Three new uploads at once whose bodies arrive only once every request was admitted or refused: each admission saw
        // nothing stored yet, so without a reservation all three passed and the scope held 1,800 bytes or three uploads.
        await using var host = await StartAsync(maxSize: 5000, maxPartials: bound == "count" ? 1 : 64, maxPartialBytes: bound == "bytes" ? 1000 : 1_000_000);
        using var client = host.Client("team-1");
        var shas = Enumerable.Range(0, 3).Select(i => Sha(Content(10_000, 90 + i))).ToList();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = shas.Select((sha, i) => client.PutAsync($"sync/blobs/{sha}/uploads/0", new GatedContent(Content(600, 80 + i), release.Task))).ToList();

        // Wait until every request was refused or is streaming into its upload file.
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (requests.Count(r => r.IsCompleted) + shas.Count(sha => File.Exists(host.Files.UploadFile(BsyncFileSystemBlobStore.UploadKey("team-1", sha)))) < shas.Count)
        {
            Assert.IsTrue(DateTime.UtcNow < deadline, "The requests were not admitted.");
            await Task.Delay(20);
        }

        release.SetResult();
        var responses = await Task.WhenAll(requests);
        try
        {
            Assert.AreEqual(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
            foreach (var refused in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
            {
                Assert.AreEqual(HttpStatusCode.TooManyRequests, refused.StatusCode);
                Assert.Contains("blob-uploads-exceeded", await refused.Content.ReadAsStringAsync(), StringComparison.Ordinal);
            }

            Assert.AreEqual<(int, long)?>((1, 600L), await host.Files.GetPartialUsageAsync("team-1"));

            // The finished append freed its reservation: the stored upload resumes within the bounds.
            var resumed = shas[responses.ToList().FindIndex(r => r.StatusCode == HttpStatusCode.OK)];
            using var next = await client.PutAsync($"sync/blobs/{resumed}/uploads/600", new ByteArrayContent(Content(300, 99)));
            Assert.AreEqual(HttpStatusCode.OK, next.StatusCode);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [TestMethod(DisplayName = "B9: a chunk without Content-Length is limited to what the scope's partial uploads may still hold")]
    public async Task ChunkOfUnknownLengthIsLimitedToThePartialBudget()
    {
        await using var host = await StartAsync(maxSize: 5000, maxPartialBytes: 1000);
        using var client = host.Client("team-1");
        var first = Sha(Content(10_000, 60));
        var second = Sha(Content(10_000, 61));
        using var held = await client.PutAsync($"sync/blobs/{first}/uploads/0", new ByteArrayContent(Content(600, 1)));

        using var within = await client.PutAsync($"sync/blobs/{second}/uploads/0", new GatedContent(Content(300, 2), Task.CompletedTask, knownLength: false));
        using var beyond = await client.PutAsync($"sync/blobs/{second}/uploads/300", new GatedContent(Content(200, 3), Task.CompletedTask, knownLength: false));

        Assert.AreEqual(HttpStatusCode.OK, held.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, within.StatusCode);
        Assert.AreEqual(HttpStatusCode.TooManyRequests, beyond.StatusCode);
        Assert.Contains("blob-uploads-exceeded", await beyond.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.IsLessThanOrEqualTo(1000L, (await host.Files.GetPartialUsageAsync("team-1"))!.Value.Bytes);
    }

    /// <summary>A request body sent once <paramref name="gate"/> completes, with or without a <c>Content-Length</c>.</summary>
    private sealed class GatedContent(byte[] bytes, Task gate, bool knownLength = true) : HttpContent
    {
        protected override async Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context)
        {
            await gate;
            await stream.WriteAsync(bytes);
        }

        protected override bool TryComputeLength(out long length)
        {
            length = bytes.Length;
            return knownLength;
        }
    }

    [TestMethod(DisplayName = "F1: when every object the touch cache remembers is recent, the one touched longest ago is forgotten, not all of them")]
    public async Task FullTouchCacheForgetsTheOldestOnly()
    {
        var store = new TouchCountingStore();
        var time = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        var touches = new BsyncBlobEndpoints.Touches(store, TimeSpan.FromMinutes(5), time, capacity: 2);

        foreach (var sha in new[] { "a", "b", "c", "b", "c", "a" })
        {
            Assert.IsTrue(await touches.TouchAsync(sha, CancellationToken.None));
            time.Advance(TimeSpan.FromSeconds(1));
        }

        // a, b and c are touched; c pushes out a (touched longest ago) and keeps b; a pushes out b.
        Assert.AreSequenceEqual(["a", "b", "c", "a"], store.Touched);
    }

    /// <summary>A store that only answers touches and existence, recording the touches.</summary>
    private sealed class TouchCountingStore : IBsyncBlobStore
    {
        public List<string> Touched { get; } = [];

        public Task<bool> TouchAsync(string sha256, CancellationToken cancellationToken = default)
        {
            Touched.Add(sha256);
            return Task.FromResult(true);
        }

        public Task<bool> ExistsAsync(string sha256, CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<long> GetReceivedAsync(string upload, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<long?> AppendAsync(string upload, long offset, Stream content, long limit, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> CompleteAsync(string upload, string sha256, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public IAsyncEnumerable<(string Sha256, DateTimeOffset Stored)> ListAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task DeleteAsync(string sha256, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<int> PurgePartialsAsync(DateTimeOffset before, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    [TestMethod(DisplayName = "B9: a finish refused by the quota or the size limit discards the upload")]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public async Task RefusedFinishKeepsNoPartial(bool presign, bool tooLarge)
    {
        var finishing = false;
        await using var host = await StartAsync(presign, maxSize: 1000, quota: (_, _, _, _) => ValueTask.FromResult(!finishing || tooLarge));
        using var client = host.Client("team-1");
        var content = Content(tooLarge ? 1500 : 900, 47);
        var sha256 = Sha(content);
        var upload = BsyncFileSystemBlobStore.UploadKey("team-1", sha256);
        if (presign)
        {
            // A presigned upload's size is known only at finish: the store cannot limit it.
            (await client.PostAsync($"sync/blobs/{sha256}/uploads?size=900", null)).EnsureSuccessStatusCode();
            (await host.Anonymous().PutAsync($"direct/{upload}", new ByteArrayContent(content))).EnsureSuccessStatusCode();
        }
        else
        {
            (await client.PutAsync($"sync/blobs/{sha256}/uploads/0", new ByteArrayContent(content))).EnsureSuccessStatusCode();
        }

        Assert.AreEqual((long)content.Length, await host.Files.GetReceivedAsync(upload));
        finishing = true;
        using var finish = await client.PostAsync($"sync/blobs/{sha256}/uploads/finish", null);

        Assert.AreEqual(HttpStatusCode.RequestEntityTooLarge, finish.StatusCode);
        Assert.Contains(tooLarge ? "blob-too-large" : "blob-quota-exceeded", await finish.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.IsEmpty(Directory.EnumerateFiles(Path.Combine(_root, "server", "uploads"), "*.part"));
        Assert.AreEqual(0, ObjectCount(_root));
        Assert.AreEqual(0, host.Access.Recorded);
    }

    /// <summary>A fixed device key, for the chunked encrypted cache.</summary>
    private sealed class FixedKeys : IBsyncLocalKeyProvider
    {
        public ValueTask<BsyncLocalKeyAccess> AcquireAsync(BsyncLocalKeyReference reference, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(BsyncLocalKeyAccess.Available(reference, Enumerable.Repeat((byte)7, 32).ToArray()));
    }

    [TestMethod(DisplayName = "F1: a direct upload of chunked encrypted (v2) content succeeds and releases its reader")]
    public async Task DirectUploadOfChunkedEncryptedContent()
    {
        await using var host = await StartAsync(presign: true);
        var root = Path.Combine(_root, "chunked");
        var metadata = new BsyncInMemoryOrchestrationStore();
        var cache = new BsyncManagedBlobCache(
            new BsyncChunkedEncryptedBlobCache(new BsyncBlobCacheChunkStore(new BsyncFileBlobCache(Path.Combine(root, "chunks"))), metadata,
                new BsyncFileBlobCacheLock(Path.Combine(root, "operations")), new BsyncFileAccountResourceLock(Path.Combine(root, "lifetimes")), new FixedKeys(),
                new(new BsyncAccountScope("tests", "local", "chunks"), "files", 1), new BsyncPlatformBlobEncryption()),
            metadata, new BsyncFileBlobCacheLock(Path.Combine(root, "managed-locks")), 16_000_000, 16_000_000);
        var content = Content(300_000, 48);
        var blob = await cache.ImportAsync(new MemoryStream(content));

        Assert.AreEqual((long)content.Length, await new BsyncHttpBlobTransfer(host.Client("team-1"), new() { DirectClient = host.Anonymous() }).UploadAsync(cache, blob.Sha256));

        Assert.AreEqual(1, host.DirectPuts);
        Assert.AreSequenceEqual(content, await (await host.Client("team-1").GetAsync($"sync/blobs/{blob.Sha256}?proxy=1")).Content.ReadAsByteArrayAsync());
        Assert.IsEmpty((await cache.GetEntryAsync(blob.Sha256)).Owners, "The transfer disposes its reader asynchronously, releasing the pin.");
    }

    [TestMethod(DisplayName = "F1: empty content uploads, verifies and downloads like any other")]
    public async Task EmptyContentUploads()
    {
        await using var host = await StartAsync();
        using var client = host.Client("team-1");
        var (cache, sha256) = await CachedAsync("empty", []);

        Assert.AreEqual(0L, await new BsyncHttpBlobTransfer(client, new() { DirectUploads = false }).UploadAsync(cache, sha256));
        Assert.AreEqual(1, host.Access.Recorded);
        using var read = await client.GetAsync($"sync/blobs/{sha256}");
        Assert.AreEqual(HttpStatusCode.OK, read.StatusCode);
        Assert.IsEmpty(await read.Content.ReadAsByteArrayAsync());
    }

    [TestMethod(DisplayName = "A13: two finishes of one upload at once both succeed; the content is stored once")]
    public async Task ConcurrentFinishesBothSucceed()
    {
        await using var host = await StartAsync();
        using var client = host.Client("team-1");
        var content = Content(64 * 1024 * 1024, 77);
        var sha256 = Sha(content);
        await client.PostAsync($"sync/blobs/{sha256}/uploads?size={content.Length}", null);
        (await client.PutAsync($"sync/blobs/{sha256}/uploads/0", new ByteArrayContent(content))).EnsureSuccessStatusCode();

        var finishes = await Task.WhenAll(
            client.PostAsync($"sync/blobs/{sha256}/uploads/finish", null),
            client.PostAsync($"sync/blobs/{sha256}/uploads/finish", null));

        foreach (var finish in finishes)
        {
            using (finish)
            using (var status = System.Text.Json.JsonDocument.Parse(await finish.Content.ReadAsStringAsync()))
            {
                Assert.AreEqual(HttpStatusCode.OK, finish.StatusCode);
                Assert.IsTrue(status.RootElement.GetProperty("complete").GetBoolean());
            }
        }

        Assert.AreEqual(1, ObjectCount(_root));
        Assert.IsTrue(await host.Files.ExistsAsync(sha256));
    }

    [TestMethod(DisplayName = "B9: two store instances on one directory (two server processes) serialize appends to one upload")]
    public async Task StoresShareUploadLocks()
    {
        var directory = Path.Combine(_root, "shared");
        var first = new BsyncFileSystemBlobStore(directory);
        var second = new BsyncFileSystemBlobStore(directory);
        var upload = BsyncFileSystemBlobStore.UploadKey("team-1", new string('c', 64));
        var chunk = Content(4096, 43);

        var results = await Task.WhenAll(Enumerable.Range(0, 16).Select(i => Task.Run(() =>
            (i % 2 == 0 ? first : second).AppendAsync(upload, 0, new MemoryStream(chunk), long.MaxValue))));

        Assert.ContainsSingle(r => r == 4096, results); // exactly one append at offset 0 wins; the others see the new offset
        AssertEx.All(results.Where(r => r != 4096), r => Assert.IsNull(r));
        Assert.AreEqual(4096, await first.GetReceivedAsync(upload));
    }

    [TestMethod(DisplayName = "A12: a Bsync-Protocol header with another version is refused with upgrade-required")]
    public async Task OtherProtocolVersionIsRefused()
    {
        await using var host = await StartAsync();
        using var client = host.Client("team-1");
        client.DefaultRequestHeaders.Add("Bsync-Protocol", "2");

        using var response = await client.PostAsync($"sync/blobs/{new string('a', 64)}/uploads?size=1", null);

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(BsyncErrorCodes.UpgradeRequired, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [TestMethod(DisplayName = "A12: blob answers carry nosniff, and downloads are attachments named by their hash")]
    public async Task DownloadsCarrySecurityHeaders()
    {
        await using var host = await StartAsync();
        using var client = host.Client("team-1");
        var (cache, sha256) = await CachedAsync("headers", Content(512, 6));
        await new BsyncHttpBlobTransfer(client, new() { DirectUploads = false }).UploadAsync(cache, sha256);

        using var read = await client.GetAsync($"sync/blobs/{sha256}");
        using var missing = await client.GetAsync($"sync/blobs/{new string('b', 64)}");

        Assert.AreEqual(HttpStatusCode.OK, read.StatusCode);
        Assert.AreEqual("nosniff", Assert.ContainsSingle(read.Headers.GetValues("X-Content-Type-Options")));
        Assert.AreEqual("attachment", read.Content.Headers.ContentDisposition?.DispositionType);
        Assert.AreEqual(sha256, read.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        Assert.AreEqual("nosniff", Assert.ContainsSingle(missing.Headers.GetValues("X-Content-Type-Options")));
    }

    [TestMethod(DisplayName = "CodeQL 489/490: a route hash that is not a lowercase SHA-256 is refused before it names a file")]
    [DataRow("x%5C..%5C..%5C..%5Cescape")]
    [DataRow("..%5C..%5C..%5Cescape")]
    [DataRow("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [DataRow("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task MalformedRouteHashesAreRefused(string hash)
    {
        await using var host = await StartAsync();
        using var client = host.Client("team-1");

        using var start = await client.PostAsync($"sync/blobs/{hash}/uploads?size=4", null);
        using var append = await client.PutAsync($"sync/blobs/{hash}/uploads/0", new ByteArrayContent([1, 2, 3, 4]));
        using var finish = await client.PostAsync($"sync/blobs/{hash}/uploads/finish", null);
        using var ticket = await client.GetAsync($"sync/blobs/{hash}/download");
        using var read = await client.GetAsync($"sync/blobs/{hash}");

        foreach (var response in new[] { start, append, finish, ticket, read })
        {
            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode, response.RequestMessage?.RequestUri?.ToString());
        }

        Assert.IsEmpty(Directory.EnumerateFiles(Path.GetDirectoryName(_root)!, "*", SearchOption.AllDirectories));
    }

    [TestMethod(DisplayName = "CodeQL 489/490: the file store refuses hashes and upload keys that could leave its directory")]
    public async Task FileStoreRefusesPathsOutsideItsDirectory()
    {
        var store = new BsyncFileSystemBlobStore(Path.Combine(_root, "store"));
        var hash = new string('a', 64);
        string[] uploads = [@"..\..\escape", "../../escape", "x/y", "a.b", "", "C:escape"];
        string[] hashes = [@"..\..\" + new string('a', 58), new string('A', 64), new string('a', 63), "../" + new string('a', 61)];

        foreach (var upload in uploads)
        {
            Assert.ThrowsExactly<ArgumentException>(() => store.UploadFile(upload), upload);
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => store.GetReceivedAsync(upload), upload);
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => store.AppendAsync(upload, 0, new MemoryStream([1]), 10), upload);
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => store.CompleteAsync(upload, hash), upload);
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => store.ForgetCompletedAsync(upload), upload);
        }

        foreach (var bad in hashes)
        {
            Assert.ThrowsExactly<ArgumentException>(() => BsyncFileSystemBlobStore.UploadKey("team-1", bad), bad);
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => store.ExistsAsync(bad), bad);
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => store.OpenReadAsync(bad), bad);
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => store.DeleteAsync(bad), bad);
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => store.GetCompletedSizeAsync(BsyncFileSystemBlobStore.UploadKey("team-1", hash), bad), bad);
        }

        // Valid names still work.
        var key = BsyncFileSystemBlobStore.UploadKey("team-1", hash);
        Assert.AreEqual(1L, await store.AppendAsync(key, 0, new MemoryStream([1]), 10));
        Assert.IsFalse(await store.ExistsAsync(hash));
        Assert.IsEmpty(Directory.EnumerateFiles(_root, "*escape*", SearchOption.AllDirectories));
    }

    private static byte[] Content(int length, int seed)
    {
        var bytes = new byte[length];
        new Random(seed).NextBytes(bytes);
        return bytes;
    }

    private static string Sha(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));

    private async Task<(BsyncFileBlobCache Cache, string Sha256)> CachedAsync(string device, byte[] content)
    {
        var cache = new BsyncFileBlobCache(Path.Combine(_root, device));
        var (sha256, _) = await cache.ImportAsync(new MemoryStream(content));
        return (cache, sha256);
    }

    private static int ObjectCount(string root) =>
        Directory.EnumerateFiles(Path.Combine(root, "server", "objects"), "*", SearchOption.AllDirectories).Count();

    [TestMethod(DisplayName = "F1 I01: content uploads in chunks, downloads to another device verified, and is stored once even when two scopes upload it")]
    public async Task RoundTrip()
    {
        await using var host = await StartAsync();
        var content = Content(10_000, 1);
        var (alice, sha256) = await CachedAsync("alice", content);
        var options = new BsyncHttpBlobTransferOptions { ChunkSize = 1024 };

        var sent = await new BsyncHttpBlobTransfer(host.Client("team-1"), options).UploadAsync(alice, sha256);
        var again = await new BsyncHttpBlobTransfer(host.Client("team-1"), options).UploadAsync(alice, sha256);
        var other = await new BsyncHttpBlobTransfer(host.Client("team-2"), options).UploadAsync(alice, sha256);

        Assert.AreEqual((10_000L, 0L), (sent, again)); // the scope holds it: nothing to send
        Assert.AreEqual(10_000L, other); // another scope proves it has the content by sending it
        Assert.AreEqual(1, ObjectCount(_root));

        var bob = new BsyncFileBlobCache(Path.Combine(_root, "bob"));
        Assert.AreEqual(10_000L, await new BsyncHttpBlobTransfer(host.Client("team-1"), options).DownloadAsync(bob, sha256, content.Length));
        await using var opened = await bob.OpenReadAsync(sha256);
        Assert.AreEqual(sha256, Convert.ToHexStringLower(await SHA256.HashDataAsync(opened!)));
    }

    [TestMethod(DisplayName = "F1: a scope that may not read content gets 404, whether or not the content exists")]
    public async Task ReadsAreScoped()
    {
        await using var host = await StartAsync();
        var (alice, sha256) = await CachedAsync("alice", Content(100, 2));
        await new BsyncHttpBlobTransfer(host.Client("team-1")).UploadAsync(alice, sha256);
        var missing = new string('0', 64);

        Assert.AreEqual(HttpStatusCode.OK, (await host.Client("team-1").GetAsync($"sync/blobs/{sha256}")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, (await host.Client("team-2").GetAsync($"sync/blobs/{sha256}")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, (await host.Client("team-2").GetAsync($"sync/blobs/{missing}")).StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await host.Anonymous().GetAsync($"sync/blobs/{sha256}")).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, (await host.Client("team-1").GetAsync($"sync/blobs/{sha256.ToUpperInvariant()}")).StatusCode);

        host.Access.Grant("team-2", sha256); // for example, a document team-2 can read references it
        Assert.AreEqual(HttpStatusCode.OK, (await host.Client("team-2").GetAsync($"sync/blobs/{sha256}")).StatusCode);
    }

    [TestMethod(DisplayName = "F1: an append at the wrong offset is refused with the server's offset; the upload continues from there")]
    public async Task OffsetMismatchReportsTheRealOffset()
    {
        await using var host = await StartAsync();
        var content = Content(3000, 3);
        var sha256 = Sha(content);
        var http = host.Client("team-1");
        await http.PostAsync($"sync/blobs/{sha256}/uploads?size=3000", null);
        (await http.PutAsync($"sync/blobs/{sha256}/uploads/0", new ByteArrayContent(content[..1000]))).EnsureSuccessStatusCode();

        var stale = await http.PutAsync($"sync/blobs/{sha256}/uploads/0", new ByteArrayContent(content[..1000]));
        var (alice, _) = await CachedAsync("alice", content);
        var sent = await new BsyncHttpBlobTransfer(http).UploadAsync(alice, sha256);

        Assert.AreEqual(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Contains("\"received\":1000", await stale.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.AreEqual(2000L, sent);
        Assert.AreEqual(1, ObjectCount(_root));
    }

    [TestMethod(DisplayName = "F1 I01: bytes that do not match the hash are discarded with 422 and never become content")]
    public async Task HashMismatchIsDiscarded()
    {
        await using var host = await StartAsync();
        var claimed = Sha(Content(500, 4));
        var http = host.Client("team-1");

        var error = await Assert.ThrowsExactlyAsync<BsyncBlobCorruptedException>(() => new BsyncHttpBlobTransfer(http).UploadAsync(claimed, new BytesSource(Content(500, 5))));
        var status = await http.PostAsync($"sync/blobs/{claimed}/uploads?size=500", null);

        Assert.Contains(claimed, error.Message, StringComparison.Ordinal);
        Assert.Contains("\"received\":0", await status.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.AreEqual(0, ObjectCount(_root));
        Assert.AreEqual(0, host.Access.Recorded);
    }

    [TestMethod(DisplayName = "F1: content above the size limit is refused before any byte is stored")]
    public async Task TooLargeIsRefused()
    {
        await using var host = await StartAsync(maxSize: 1000);
        var http = host.Client("team-1");
        var (alice, sha256) = await CachedAsync("alice", Content(1001, 6));

        var start = await http.PostAsync($"sync/blobs/{sha256}/uploads?size=1001", null);
        var append = await http.PutAsync($"sync/blobs/{sha256}/uploads/0", new ByteArrayContent(Content(1001, 6)));

        Assert.AreEqual(HttpStatusCode.RequestEntityTooLarge, start.StatusCode);
        Assert.Contains(BsyncBlobCodes.TooLarge, await start.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.AreEqual(HttpStatusCode.RequestEntityTooLarge, append.StatusCode);
        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => new BsyncHttpBlobTransfer(http).UploadAsync(alice, sha256));
    }

    [TestMethod(DisplayName = "F1: an interrupted download continues from the bytes the device kept, by a range request")]
    public async Task DownloadResumes()
    {
        await using var host = await StartAsync();
        var content = Content(8000, 7);
        var (alice, sha256) = await CachedAsync("alice", content);
        await new BsyncHttpBlobTransfer(host.Client("team-1")).UploadAsync(alice, sha256);
        var bob = new BsyncFileBlobCache(Path.Combine(_root, "bob"));
        await bob.AppendPartialAsync(sha256, content.AsMemory(0, 3000)); // what arrived before the connection dropped

        var received = await new BsyncHttpBlobTransfer(host.Client("team-1"), new BsyncHttpBlobTransferOptions { ChunkSize = 1024 }).DownloadAsync(bob, sha256, content.Length);

        Assert.AreEqual(5000L, received);
        Assert.AreEqual(content.Length, await bob.SizeAsync(sha256));
        Assert.AreEqual(0L, await bob.PartialLengthAsync(sha256));
    }

    [TestMethod(DisplayName = "F1 I01: a download whose bytes do not match the hash is discarded, and the next attempt starts over")]
    public async Task CorruptDownloadIsDiscarded()
    {
        await using var host = await StartAsync();
        var content = Content(4000, 8);
        var (alice, sha256) = await CachedAsync("alice", content);
        await new BsyncHttpBlobTransfer(host.Client("team-1")).UploadAsync(alice, sha256);
        var bob = new BsyncFileBlobCache(Path.Combine(_root, "bob"));
        await bob.AppendPartialAsync(sha256, new byte[1000]); // kept from a bad earlier transfer
        var transfer = new BsyncHttpBlobTransfer(host.Client("team-1"));

        await Assert.ThrowsExactlyAsync<BsyncBlobCorruptedException>(() => transfer.DownloadAsync(bob, sha256, content.Length));
        var received = await transfer.DownloadAsync(bob, sha256, content.Length);

        Assert.AreEqual(4000L, received);
        Assert.AreEqual(content.Length, await bob.SizeAsync(sha256));
    }

    [TestMethod(DisplayName = "F1: with a store that presigns uploads, content goes in one request to the URL and is verified at finish")]
    public async Task PresignedUploads()
    {
        await using var host = await StartAsync(presign: true);
        var (alice, sha256) = await CachedAsync("alice", Content(5000, 9));
        var direct = host.Anonymous();

        var sent = await new BsyncHttpBlobTransfer(host.Client("team-1"), new BsyncHttpBlobTransferOptions { ChunkSize = 1024, DirectClient = direct }).UploadAsync(alice, sha256);
        var chunked = await new BsyncHttpBlobTransfer(host.Client("team-2"), new BsyncHttpBlobTransferOptions { ChunkSize = 1024, DirectUploads = false }).UploadAsync(alice, sha256);
        var forged = Sha(Content(10, 10));
        var refused = await Assert.ThrowsExactlyAsync<BsyncBlobCorruptedException>(() =>
            new BsyncHttpBlobTransfer(host.Client("team-3"), new BsyncHttpBlobTransferOptions { DirectClient = direct }).UploadAsync(forged, new BytesSource(Content(10, 11))));

        Assert.AreEqual((5000L, 5000L), (sent, chunked));
        Assert.AreEqual(2, host.DirectPuts); // alice's, and the forged one; team-2 chose chunks
        Assert.AreEqual(1, ObjectCount(_root));
        Assert.AreEqual(2, host.Access.Recorded);
        Assert.IsNotNull(refused);
    }

    [TestMethod(DisplayName = "B3: content above MaxDirectUploadBytes goes in resumable chunks even when the store presigns uploads")]
    public async Task LargeUploadsAreChunked()
    {
        await using var host = await StartAsync(presign: true);
        var (alice, small) = await CachedAsync("alice-small", Content(4000, 20));
        var (_, large) = await CachedAsync("alice-small", Content(9000, 21));
        var options = new BsyncHttpBlobTransferOptions { ChunkSize = 1024, DirectClient = host.Anonymous(), MaxDirectUploadBytes = 5000 };

        Assert.AreEqual(4000L, await new BsyncHttpBlobTransfer(host.Client("team-1"), options).UploadAsync(alice, small));
        Assert.AreEqual(1, host.DirectPuts);
        Assert.AreEqual(9000L, await new BsyncHttpBlobTransfer(host.Client("team-1"), options).UploadAsync(alice, large));

        Assert.AreEqual(1, host.DirectPuts); // the large one went through the server, resumable chunk by chunk
        Assert.AreEqual(2, ObjectCount(_root));
    }

    [TestMethod(DisplayName = "F1: the collector removes unreferenced content older than the grace period and abandoned partial uploads")]
    public async Task CollectorRemovesUnreferencedContent()
    {
        await using var host = await StartAsync();
        var (alice, kept) = await CachedAsync("alice", Content(100, 12));
        var dropped = (await alice.ImportAsync(new MemoryStream(Content(100, 13)))).Sha256;
        var transfer = new BsyncHttpBlobTransfer(host.Client("team-1"));
        await transfer.UploadAsync(alice, kept);
        await transfer.UploadAsync(alice, dropped);
        await host.Client("team-1").PutAsync($"sync/blobs/{Sha(Content(50, 14))}/uploads/0", new ByteArrayContent(Content(20, 14))); // abandoned
        var later = new FakeTimeProvider(DateTimeOffset.UtcNow.AddHours(2));
        var calls = 0;
        Task<IReadOnlySet<string>> Referenced(CancellationToken _)
        {
            calls++;
            return Task.FromResult<IReadOnlySet<string>>(new HashSet<string>([kept]));
        }

        var early = await BsyncBlobCollector.CollectAsync(host.Files, Referenced, TimeSpan.FromHours(3), later);
        var late = await BsyncBlobCollector.CollectAsync(host.Files, Referenced, TimeSpan.FromHours(1), later);

        Assert.AreEqual((0, 0), early);
        Assert.AreEqual((1, 1), late);
        Assert.AreEqual(4, calls); // read twice per run: content referenced meanwhile is kept
        Assert.IsTrue(await host.Files.ExistsAsync(kept));
        Assert.IsFalse(await host.Files.ExistsAsync(dropped));
    }

    [TestMethod(DisplayName = "F1: content stored long ago and uploaded again (deduplicated) is kept for the grace period of the new upload")]
    public async Task CollectorKeepsContentUploadedAgain()
    {
        await using var host = await StartAsync();
        using var other = host.Client("team-2");
        var content = Content(5000, 80);
        var (cache, sha256) = await CachedAsync("dedup", content);
        await new BsyncHttpBlobTransfer(host.Client("team-1"), new() { DirectUploads = false }).UploadAsync(cache, sha256);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(_root, "server", "objects"), "*", SearchOption.AllDirectories))
        {
            File.SetCreationTimeUtc(file, DateTime.UtcNow.AddDays(-3));
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-3)); // stored long ago; its first document is gone
        }

        await new BsyncHttpBlobTransfer(other, new() { DirectUploads = false }).UploadAsync(cache, sha256);
        // team-2's upload has finished, but the document that will name the content is not written yet.
        var collected = await BsyncBlobCollector.CollectAsync(host.Files, _ => Task.FromResult<IReadOnlySet<string>>(new HashSet<string>()), TimeSpan.FromDays(1));

        Assert.AreEqual((0, 0), collected);
        Assert.AreSequenceEqual(content, await (await other.GetAsync($"sync/blobs/{sha256}")).Content.ReadAsByteArrayAsync());
    }

    [TestMethod(DisplayName = "F1: content listed as old but uploaded again while the collector runs is not deleted")]
    public async Task CollectorListsAgainBeforeDeleting()
    {
        await using var host = await StartAsync();
        var (cache, sha256) = await CachedAsync("dedup-race", Content(3000, 81));
        await new BsyncHttpBlobTransfer(host.Client("team-1"), new() { DirectUploads = false }).UploadAsync(cache, sha256);
        var objects = Directory.EnumerateFiles(Path.Combine(_root, "server", "objects"), "*", SearchOption.AllDirectories).ToArray();
        foreach (var file in objects)
        {
            File.SetCreationTimeUtc(file, DateTime.UtcNow.AddDays(-3));
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-3));
        }

        var reads = 0;
        async Task<IReadOnlySet<string>> Referenced(CancellationToken _)
        {
            if (++reads == 2)
            {
                // Between the listing and the deletion another scope finishes an upload of the same content.
                await new BsyncHttpBlobTransfer(host.Client("team-2"), new() { DirectUploads = false }).UploadAsync(cache, sha256);
            }

            return new HashSet<string>();
        }

        Assert.AreEqual((0, 0), await BsyncBlobCollector.CollectAsync(host.Files, Referenced, TimeSpan.FromDays(1)));
        Assert.IsTrue(await host.Files.ExistsAsync(sha256));
    }

    [TestMethod(DisplayName = "F1: content stored long ago and attached again by a scope that holds it (no new upload) is kept for a new grace period")]
    public async Task CollectorKeepsContentAttachedAgain()
    {
        await using var host = await StartAsync();
        using var client = host.Client("team-1");
        var content = Content(3000, 83);
        var (cache, sha256) = await CachedAsync("reattach", content);
        var transfer = new BsyncHttpBlobTransfer(client, new() { DirectUploads = false });
        await transfer.UploadAsync(cache, sha256);
        AgeObjects(TimeSpan.FromDays(3)); // stored long ago; the last document naming it was deleted

        // The user attaches the content again: the scope holds it, so start answers "complete" without an upload.
        using (var start = await client.PostAsync($"sync/blobs/{sha256}/uploads?size={content.Length}", null))
        using (var status = System.Text.Json.JsonDocument.Parse(await start.Content.ReadAsStringAsync()))
        {
            Assert.IsTrue(status.RootElement.GetProperty("complete").GetBoolean());
        }

        // The collector runs before the document naming the content is pushed.
        var collected = await BsyncBlobCollector.CollectAsync(host.Files, _ => Task.FromResult<IReadOnlySet<string>>(new HashSet<string>()), TimeSpan.FromDays(1));

        Assert.AreEqual((0, 0), collected);
        Assert.IsTrue(await host.Files.ExistsAsync(sha256));
    }

    [TestMethod(DisplayName = "F1: attaching held content again touches the object at most once per TouchInterval, so cheap requests cannot make the server copy it over and over")]
    public async Task AttachingAgainTouchesAtMostOncePerInterval()
    {
        CountingStore? counting = null;
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await using var host = await StartAsync(wrap: files => counting = new CountingStore(files), time: time);
        using var client = host.Client("team-1");
        var content = Content(3000, 86);
        var (cache, sha256) = await CachedAsync("touch-bound", content);
        await new BsyncHttpBlobTransfer(client, new() { DirectUploads = false }).UploadAsync(cache, sha256);

        async Task<bool> StartAgainAsync()
        {
            using var start = await client.PostAsync($"sync/blobs/{sha256}/uploads?size={content.Length}", null);
            using var status = System.Text.Json.JsonDocument.Parse(await start.Content.ReadAsStringAsync());
            return status.RootElement.GetProperty("complete").GetBoolean();
        }

        // The scope holds the content: every start answers "complete", but only the first touches the object.
        var first = counting!.Touches;
        for (var i = 0; i < 5; i++)
        {
            Assert.IsTrue(await StartAgainAsync());
        }

        using (var finish = await client.PostAsync($"sync/blobs/{sha256}/uploads/finish", null))
        {
            finish.EnsureSuccessStatusCode();
        }

        Assert.AreEqual(first + 1, counting.Touches);

        // After the interval the next attachment touches it again, so the collector's grace period starts again.
        time.Advance(new BsyncBlobEndpointOptions().TouchInterval);
        Assert.IsTrue(await StartAgainAsync());
        Assert.AreEqual(first + 2, counting.Touches);

        // Within the interval the routes still notice that the content is gone, and ask for an upload.
        await host.Files.DeleteAsync(sha256);
        Assert.IsFalse(await StartAgainAsync());
    }

    [TestMethod(DisplayName = "F1: the file store deletes for the collector only content not stored again since the cutoff, also after the collector's last listing")]
    public async Task FileStoreDeletesOnlyStaleContent()
    {
        await using var host = await StartAsync();
        var (cache, sha256) = await CachedAsync("stale-delete", Content(2000, 84));
        await new BsyncHttpBlobTransfer(host.Client("team-1"), new() { DirectUploads = false }).UploadAsync(cache, sha256);
        AgeObjects(TimeSpan.FromDays(3));
        var cutoff = DateTimeOffset.UtcNow.AddDays(-1);

        // Stored again after the collector listed it as stale (a deduplicated upload or an attachment by a holder).
        Assert.IsTrue(await host.Files.TouchAsync(sha256));
        Assert.IsFalse(await host.Files.DeleteStaleAsync(sha256, cutoff));
        Assert.IsTrue(await host.Files.ExistsAsync(sha256));

        AgeObjects(TimeSpan.FromDays(3));
        Assert.IsTrue(await host.Files.DeleteStaleAsync(sha256, cutoff));
        Assert.IsFalse(await host.Files.ExistsAsync(sha256));
        Assert.IsFalse(await host.Files.TouchAsync(sha256));
        Assert.IsFalse(await host.Files.DeleteStaleAsync(sha256, cutoff));
    }

    [TestMethod(DisplayName = "A13: a finish repeated after its content was collected restarts the upload instead of answering complete")]
    public async Task FinishRepeatedAfterCollectionRestarts()
    {
        await using var host = await StartAsync();
        using var client = host.Client("team-1");
        var content = Content(3000, 85);
        var sha256 = Sha(content);
        await client.PostAsync($"sync/blobs/{sha256}/uploads?size={content.Length}", null);
        (await client.PutAsync($"sync/blobs/{sha256}/uploads/0", new ByteArrayContent(content))).EnsureSuccessStatusCode();
        host.Access.FailNextRecord = true;
        await Assert.ThrowsAsync<Exception>(async () => (await client.PostAsync($"sync/blobs/{sha256}/uploads/finish", null)).EnsureSuccessStatusCode());
        await host.Files.DeleteAsync(sha256); // collected while the completion record stayed

        using var retried = await client.PostAsync($"sync/blobs/{sha256}/uploads/finish", null);
        using var status = System.Text.Json.JsonDocument.Parse(await retried.Content.ReadAsStringAsync());

        Assert.AreEqual(HttpStatusCode.OK, retried.StatusCode);
        Assert.IsFalse(status.RootElement.GetProperty("complete").GetBoolean());
        Assert.AreEqual(0, host.Access.Recorded);
    }

    /// <summary>Dates every stored object <paramref name="age"/> back.</summary>
    private void AgeObjects(TimeSpan age)
    {
        foreach (var file in Directory.EnumerateFiles(Path.Combine(_root, "server", "objects"), "*", SearchOption.AllDirectories))
        {
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow - age);
        }
    }

    [TestMethod(DisplayName = "F1: a scope whose recorded content was collected is asked to upload it again, not told it is complete")]
    public async Task CollectedContentIsUploadedAgain()
    {
        await using var host = await StartAsync();
        using var client = host.Client("team-1");
        var content = Content(4000, 82);
        var (cache, sha256) = await CachedAsync("collected", content);
        var transfer = new BsyncHttpBlobTransfer(client, new() { DirectUploads = false });
        await transfer.UploadAsync(cache, sha256);
        await host.Files.DeleteAsync(sha256); // collected; the application kept the scope's access record

        using (var start = await client.PostAsync($"sync/blobs/{sha256}/uploads?size={content.Length}", null))
        using (var status = System.Text.Json.JsonDocument.Parse(await start.Content.ReadAsStringAsync()))
        {
            Assert.IsFalse(status.RootElement.GetProperty("complete").GetBoolean());
        }

        using (var finish = await client.PostAsync($"sync/blobs/{sha256}/uploads/finish", null))
        using (var status = System.Text.Json.JsonDocument.Parse(await finish.Content.ReadAsStringAsync()))
        {
            Assert.IsFalse(status.RootElement.GetProperty("complete").GetBoolean()); // nothing held: restart
        }

        Assert.AreEqual((long)content.Length, await transfer.UploadAsync(cache, sha256));
        Assert.AreSequenceEqual(content, await (await client.GetAsync($"sync/blobs/{sha256}")).Content.ReadAsByteArrayAsync());
    }

    [TestMethod(DisplayName = "H F1: blob bytes and transfers are counted on the client and server meters, by direction, endpoint and result")]
    public async Task TransfersAreMeasured()
    {
        var measurements = new ConcurrentQueue<(string Instrument, long Value, Dictionary<string, object?> Tags)>();
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, l) =>
            {
                if (instrument.Name.Contains(".blob.", StringComparison.Ordinal) && instrument.Meter.Name is "Bsync" or BsyncEndpoints.MeterName)
                {
                    l.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
        {
            var copy = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var tag in tags)
            {
                copy[tag.Key] = tag.Value;
            }

            measurements.Enqueue((instrument.Name, value, copy));
        });
        listener.Start();
        await using var host = await StartAsync();
        var content = Content(3000, 15);
        var (alice, sha256) = await CachedAsync("alice", content);
        var transfer = new BsyncHttpBlobTransfer(host.Client("team-1"), new BsyncHttpBlobTransferOptions { ChunkSize = 1024 });

        await transfer.UploadAsync(alice, sha256);
        await transfer.DownloadAsync(new BsyncFileBlobCache(Path.Combine(_root, "bob")), sha256, content.Length);
        await Assert.ThrowsExactlyAsync<BsyncBlobCorruptedException>(() => transfer.UploadAsync(Sha(Content(10, 16)), new BytesSource(Content(10, 17))));

        long Sum(string instrument, params (string Key, string Value)[] tags) =>
            measurements.Where(m => m.Instrument == instrument && tags.All(t => Equals(m.Tags.GetValueOrDefault(t.Key), t.Value))).Sum(m => m.Value);

        Assert.AreEqual(3010, Sum("bsync.blob.bytes", ("bsync.direction", "upload")));
        Assert.AreEqual(3000, Sum("bsync.blob.bytes", ("bsync.direction", "download")));
        Assert.AreEqual(1, Sum("bsync.blob.transfers", ("bsync.direction", "upload"), ("bsync.result", "complete")));
        Assert.AreEqual(1, Sum("bsync.blob.transfers", ("bsync.direction", "upload"), ("bsync.result", "corrupt")));
        Assert.AreEqual(1, Sum("bsync.blob.transfers", ("bsync.direction", "download"), ("bsync.result", "complete")));
        Assert.AreEqual(3010, Sum("bsync.server.blob.bytes", ("bsync.direction", "upload")));
        Assert.AreEqual(3000, Sum("bsync.server.blob.bytes", ("bsync.direction", "download")));
        Assert.AreEqual(4, Sum("bsync.server.blob.requests", ("bsync.endpoint", "append"), ("bsync.result", "ok")));
        Assert.AreEqual(1, Sum("bsync.server.blob.requests", ("bsync.endpoint", "finish"), ("bsync.result", BsyncBlobCodes.HashMismatch)));
        Assert.AreEqual(1, Sum("bsync.server.blob.requests", ("bsync.endpoint", "read"), ("bsync.result", "ok")));
        Assert.DoesNotContain(m => m.Tags.Values.Any(v => v is string s && s.Contains(sha256, StringComparison.Ordinal)), measurements); // no content identifiers
    }

    private sealed class BytesSource(byte[] bytes) : IBsyncBlobSource
    {
        public long Length => bytes.Length;

        public ValueTask<Stream> OpenAsync(long offset, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<Stream>(new MemoryStream(bytes, (int)offset, bytes.Length - (int)offset));
    }
}
