using System.Collections.Concurrent;
using System.Net;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Bit.Bsync.Samples.Attachments;
using FluentStorage;
using FluentStorage.Storage;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>
/// O15: attachments on the application's blob storage. The Attachments sample's <see cref="FluentStorageBlobStore"/> over
/// FluentStorage's local-disk store behind the blob routes, and the <see cref="BsyncStagedBlobStore"/> contract it builds on:
/// uploads staged on disk, a verified object written once, finishes that are safe to repeat.
/// </summary>
[TestClass]
public sealed class FluentStorageBlobStoreTests : IDisposable
{
    // Its parent is the test's own folder too, so a file that leaves the root is found without searching the shared temp folder.
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bsync-fluent-" + Guid.NewGuid().ToString("N"), "root");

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

    /// <summary>A scope holds and may read what it uploaded.</summary>
    private sealed class Access : IBsyncBlobAccess
    {
        private readonly ConcurrentDictionary<(string Scope, string Sha256), long> _held = new();

        public int Recorded;

        /// <summary>Makes the next <see cref="RecordAsync"/> fail, as a database fault would.</summary>
        public bool FailNextRecord;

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
            HoldsAsync(caller, sha256, cancellationToken);
    }

    /// <summary>An object store in memory whose next write can fail, counting writes.</summary>
    private sealed class FlakyObjectStore(BsyncFileSystemBlobStore staging) : BsyncStagedBlobStore(staging)
    {
        private readonly ConcurrentDictionary<string, byte[]> _objects = new();

        public int Writes;

        public int Refreshes;

        public bool FailNextWrite;

        // An object store with a cheap refresh (an S3 copy onto itself) overrides the default, which writes again.
        protected override Task RefreshAsync(string sha256, Stream content, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Refreshes);
            return Task.CompletedTask;
        }

        protected override async Task WriteAsync(string sha256, Stream content, CancellationToken cancellationToken)
        {
            if (FailNextWrite)
            {
                FailNextWrite = false;
                throw new IOException("The object store is unavailable.");
            }

            using var copy = new MemoryStream();
            await content.CopyToAsync(copy, cancellationToken);
            Interlocked.Increment(ref Writes);
            _objects[ObjectKey(sha256)] = copy.ToArray();
        }

        public override Task<bool> ExistsAsync(string sha256, CancellationToken cancellationToken = default) =>
            Task.FromResult(_objects.ContainsKey(ObjectKey(sha256)));

        public override Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream?>(_objects.TryGetValue(ObjectKey(sha256), out var bytes) ? new MemoryStream(bytes, writable: false) : null);

        public override async IAsyncEnumerable<(string Sha256, DateTimeOffset Stored)> ListAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            foreach (var key in _objects.Keys)
            {
                yield return (key[3..], DateTimeOffset.UtcNow);
            }
        }

        public override Task DeleteAsync(string sha256, CancellationToken cancellationToken = default)
        {
            _objects.TryRemove(ObjectKey(sha256), out _);
            return Task.CompletedTask;
        }
    }

    private sealed class Host(WebApplication app, Access access) : IAsyncDisposable
    {
        public Access Access => access;

        public HttpClient Client(string tenant)
        {
            var client = app.GetTestServer().CreateClient();
            client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "user-" + tenant);
            client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, tenant);
            return client;
        }

        public ValueTask DisposeAsync() => app.DisposeAsync();
    }

    private static async Task<Host> StartAsync(IBsyncBlobStore store)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
        builder.Services.AddAuthorization();
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        var access = new Access();
        app.MapBitBsyncBlobs(
                store,
                access,
                new BsyncEndpointOptions { SupportedSchemas = new HashSet<string>(["blobs-v1"]), ResolveScope = http => http.User.FindFirst("tenant")?.Value })
            .RequireAuthorization();
        await app.StartAsync();
        return new Host(app, access);
    }

    private string Bucket => Path.Combine(_root, "bucket");

    private BsyncFileSystemBlobStore Staging() => new(Path.Combine(_root, "staging"));

    /// <summary>The adapter over FluentStorage's local-disk store, as the Attachments sample configures it.</summary>
    private FluentStorageBlobStore FluentStore(string prefix = "") => new(StorageFactory.Disk(Bucket), Staging(), prefix);

    private string[] BucketObjects() =>
        Directory.Exists(Bucket) ? Directory.GetFiles(Bucket, "*", SearchOption.AllDirectories) : [];

    private string[] StagedParts() => Directory.GetFiles(Path.Combine(_root, "staging", "uploads"), "*.part");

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

    [TestMethod(DisplayName = "O15: an attachment syncs through a FluentStorage-backed store: chunked upload, one object per content, resumed download")]
    public async Task AttachmentSyncsThroughFluentStorage()
    {
        await using var host = await StartAsync(FluentStore(prefix: "bsync/"));
        var content = Content(10_000, 1);
        var (alice, sha256) = await CachedAsync("alice", content);
        var options = new BsyncHttpBlobTransferOptions { ChunkSize = 1024 };

        var sent = await new BsyncHttpBlobTransfer(host.Client("team-1"), options).UploadAsync(alice, sha256);
        var again = await new BsyncHttpBlobTransfer(host.Client("team-1"), options).UploadAsync(alice, sha256);
        var other = await new BsyncHttpBlobTransfer(host.Client("team-2"), options).UploadAsync(alice, sha256);

        Assert.AreEqual((10_000L, 0L, 10_000L), (sent, again, other)); // each scope proves it has the content once
        var stored = Assert.ContainsSingle(BucketObjects()); // deduplicated in the blob storage
        Assert.AreEqual(Path.Combine(Bucket, "bsync", "objects", sha256[..2], sha256), stored);
        Assert.AreSequenceEqual(content, await File.ReadAllBytesAsync(stored));
        Assert.IsEmpty(StagedParts()); // nothing left staged on the server's disk

        var bob = new BsyncFileBlobCache(Path.Combine(_root, "bob"));
        await bob.AppendPartialAsync(sha256, content.AsMemory(0, 3000)); // what arrived before the connection dropped
        var resumed = await new BsyncHttpBlobTransfer(host.Client("team-1"), options).DownloadAsync(bob, sha256, content.Length);
        var carol = new BsyncFileBlobCache(Path.Combine(_root, "carol"));
        var ticketed = await new BsyncHttpBlobTransfer(host.Client("team-2"), new() { DownloadTickets = true }).DownloadAsync(carol, sha256, content.Length);

        Assert.AreEqual((7000L, 10_000L), (resumed, ticketed));
        await using var opened = await bob.OpenReadAsync(sha256);
        Assert.AreEqual(sha256, Convert.ToHexStringLower(await SHA256.HashDataAsync(opened!)));
        Assert.AreEqual(content.Length, await carol.SizeAsync(sha256));
        Assert.AreEqual(2, host.Access.Recorded);
    }

    [TestMethod(DisplayName = "O15 A13: on a FluentStorage-backed store, a finish repeated after recording access failed succeeds without uploading again")]
    public async Task FinishIsRetrySafe()
    {
        await using var host = await StartAsync(FluentStore());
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

    [TestMethod(DisplayName = "O15: when writing to the object store fails, the upload stays staged and the repeated finish writes it once")]
    public async Task FailedObjectWriteKeepsTheUploadStaged()
    {
        var staging = Staging();
        var store = new FlakyObjectStore(staging);
        await using var host = await StartAsync(store);
        using var client = host.Client("team-1");
        var content = Content(5000, 9);
        var sha256 = Sha(content);
        var upload = BsyncFileSystemBlobStore.UploadKey("team-1", sha256);
        await client.PostAsync($"sync/blobs/{sha256}/uploads?size={content.Length}", null);
        (await client.PutAsync($"sync/blobs/{sha256}/uploads/0", new ByteArrayContent(content))).EnsureSuccessStatusCode();

        store.FailNextWrite = true;
        await Assert.ThrowsAsync<Exception>(async () => (await client.PostAsync($"sync/blobs/{sha256}/uploads/finish", null)).EnsureSuccessStatusCode());
        var keptStaged = await staging.GetReceivedAsync(upload);
        var (alice, _) = await CachedAsync("alice", content);
        var resent = await new BsyncHttpBlobTransfer(client).UploadAsync(alice, sha256); // the client's retry: finish only
        var otherScope = await new BsyncHttpBlobTransfer(host.Client("team-2")).UploadAsync(alice, sha256);

        Assert.AreEqual(content.Length, keptStaged);
        Assert.AreEqual((0L, 5000L), (resent, otherScope));
        Assert.AreEqual((1, 1), (store.Writes, store.Refreshes)); // the second scope's upload is deduplicated: refreshed, not written
        Assert.AreEqual(0L, await staging.GetReceivedAsync(upload));
        Assert.AreEqual(2, host.Access.Recorded);
        Assert.AreSequenceEqual(content, await (await client.GetAsync($"sync/blobs/{sha256}")).Content.ReadAsByteArrayAsync());
    }

    [TestMethod(DisplayName = "O15 I01: bytes that do not match the hash never reach the blob storage and are not kept staged")]
    public async Task HashMismatchIsDiscarded()
    {
        await using var host = await StartAsync(FluentStore());
        using var client = host.Client("team-1");
        var claimed = Sha(Content(500, 4));
        await client.PostAsync($"sync/blobs/{claimed}/uploads?size=500", null);
        (await client.PutAsync($"sync/blobs/{claimed}/uploads/0", new ByteArrayContent(Content(500, 5)))).EnsureSuccessStatusCode();

        using var finish = await client.PostAsync($"sync/blobs/{claimed}/uploads/finish", null);

        Assert.AreEqual(HttpStatusCode.UnprocessableEntity, finish.StatusCode);
        Assert.Contains(BsyncBlobCodes.HashMismatch, await finish.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.IsEmpty(BucketObjects());
        Assert.IsEmpty(StagedParts());
        Assert.AreEqual(0, host.Access.Recorded);
    }

    [TestMethod(DisplayName = "O15: the collector lists and deletes objects in the blob storage and purges staged uploads")]
    public async Task CollectorRemovesUnreferencedContent()
    {
        var store = FluentStore();
        await using var host = await StartAsync(store);
        var (alice, kept) = await CachedAsync("alice", Content(100, 12));
        var dropped = (await alice.ImportAsync(new MemoryStream(Content(100, 13)))).Sha256;
        var transfer = new BsyncHttpBlobTransfer(host.Client("team-1"));
        await transfer.UploadAsync(alice, kept);
        await transfer.UploadAsync(alice, dropped);
        await host.Client("team-1").PutAsync($"sync/blobs/{Sha(Content(50, 14))}/uploads/0", new ByteArrayContent(Content(20, 14))); // abandoned
        var later = new FakeTimeProvider(DateTimeOffset.UtcNow.AddHours(2));
        Task<IReadOnlySet<string>> Referenced(CancellationToken _) => Task.FromResult<IReadOnlySet<string>>(new HashSet<string>([kept]));

        var early = await BsyncBlobCollector.CollectAsync(store, Referenced, TimeSpan.FromHours(3), later);
        var late = await BsyncBlobCollector.CollectAsync(store, Referenced, TimeSpan.FromHours(1), later);

        Assert.AreEqual((0, 0), early);
        Assert.AreEqual((1, 1), late);
        Assert.IsTrue(await store.ExistsAsync(kept));
        Assert.IsFalse(await store.ExistsAsync(dropped));
        Assert.ContainsSingle(BucketObjects());
        Assert.IsEmpty(StagedParts());
    }

    [TestMethod(DisplayName = "O15 F1: content stored long ago and uploaded again (deduplicated) is kept for the grace period of the new upload")]
    public async Task CollectorKeepsContentUploadedAgain()
    {
        var store = FluentStore();
        await using var host = await StartAsync(store);
        var content = Content(2500, 15);
        var (cache, sha256) = await CachedAsync("dedup", content);
        await new BsyncHttpBlobTransfer(host.Client("team-1")).UploadAsync(cache, sha256);
        foreach (var file in BucketObjects())
        {
            File.SetCreationTimeUtc(file, DateTime.UtcNow.AddDays(-3));
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-3)); // stored long ago; its first document is gone
        }

        using var other = host.Client("team-2");
        await new BsyncHttpBlobTransfer(other).UploadAsync(cache, sha256);
        var collected = await BsyncBlobCollector.CollectAsync(store, _ => Task.FromResult<IReadOnlySet<string>>(new HashSet<string>()), TimeSpan.FromDays(1));

        Assert.AreEqual((0, 0), collected);
        Assert.AreSequenceEqual(content, await (await other.GetAsync($"sync/blobs/{sha256}")).Content.ReadAsByteArrayAsync());
    }

    [TestMethod(DisplayName = "O15 CodeQL 489/490: the FluentStorage store refuses hashes that could leave its folder and lists only content")]
    public async Task RefusesPathsOutsideItsFolder()
    {
        var store = FluentStore();
        var hash = new string('a', 64);
        string[] hashes = [@"..\..\" + new string('a', 58), "../" + new string('a', 61), new string('A', 64), new string('a', 63)];

        foreach (var bad in hashes)
        {
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => store.ExistsAsync(bad), bad);
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => store.OpenReadAsync(bad), bad);
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => store.DeleteAsync(bad), bad);
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => store.CompleteAsync(BsyncFileSystemBlobStore.UploadKey("team-1", hash), bad), bad);
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => store.GetCompletedSizeAsync(BsyncFileSystemBlobStore.UploadKey("team-1", hash), bad), bad);
        }

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => store.AppendAsync("../../escape", 0, new MemoryStream([1]), 10));

        // Other files in the folder are not content: the collector never sees them.
        await StorageFactory.Disk(Bucket).SetObject("objects/aa/readme.txt", new MemoryStream([1]));
        var listed = new List<string>();
        await foreach (var (sha256, _) in store.ListAsync())
        {
            listed.Add(sha256);
        }

        Assert.IsEmpty(listed);
        Assert.IsEmpty(Directory.EnumerateFiles(Path.GetDirectoryName(_root)!, "*escape*", SearchOption.AllDirectories));
    }
}
