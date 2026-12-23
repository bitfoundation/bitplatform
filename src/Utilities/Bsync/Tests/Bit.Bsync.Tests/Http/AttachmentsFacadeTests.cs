using System.Collections.Concurrent;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>
/// D7: the attachments facade imports and pins a file, holds a document back until the server has its files, downloads
/// them on another device, and releases the pins once the document is accepted.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class AttachmentsFacadeTests
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bsync-attachments-" + Guid.NewGuid().ToString("N"));
    private WebApplication _app = null!;

    private sealed class Access : IBsyncBlobAccess
    {
        private readonly ConcurrentDictionary<(string Scope, string Sha256), bool> _held = new();

        public Task<bool> HoldsAsync(BsyncCallContext caller, string sha256, CancellationToken cancellationToken = default) =>
            Task.FromResult(_held.ContainsKey((caller.Scope, sha256)));

        public Task RecordAsync(BsyncCallContext caller, string sha256, long size, CancellationToken cancellationToken = default)
        {
            _held[(caller.Scope, sha256)] = true;
            return Task.CompletedTask;
        }

        public Task<bool> CanReadAsync(BsyncCallContext caller, string sha256, CancellationToken cancellationToken = default) =>
            Task.FromResult(_held.ContainsKey((caller.Scope, sha256)));
    }

    [TestInitialize]

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
        builder.Services.AddAuthorization();
        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapBitBsyncBlobs(
                new BsyncFileSystemBlobStore(Path.Combine(_root, "server")),
                new Access(),
                new BsyncEndpointOptions { SupportedSchemas = new HashSet<string>(["blobs-v1"]), ResolveScope = http => http.User.FindFirst("tenant")?.Value })
            .RequireAuthorization();
        await _app.StartAsync();
    }

    [TestCleanup]

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private async Task<BsyncAttachments> DeviceAsync(string name)
    {
        var client = _app.GetTestServer().CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "user");
        client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "team");
        var directory = Path.Combine(_root, name);
        return await BsyncAttachments.CreateAsync(
            new BsyncFileBlobCache(Path.Combine(directory, "bytes")),
            new BsyncInMemoryOrchestrationStore(),
            new BsyncFileBlobCacheLock(Path.Combine(directory, "locks")),
            client,
            new BsyncAttachmentOptions { Transfer = new BsyncHttpBlobTransferOptions { DirectUploads = false } });
    }

    [TestMethod(DisplayName = "D7 F1 B4: import pins, ReadyToPush waits for the upload, another device downloads, acceptance releases the pin")]
    public async Task FileTravelsWithItsDocument()
    {
        await using var phone = await DeviceAsync("phone");
        await using var laptop = await DeviceAsync("laptop");
        var content = Enumerable.Range(0, 100_000).Select(i => (byte)(i % 251)).ToArray();

        // An unseekable stream, as a browser file is.
        var reference = await phone.ImportAsync(new UnseekableStream(content), "photo.jpg", "image/jpeg");
        var entry = await phone.Cache.GetEntryAsync(reference.Sha256);
        var ready = phone.ReadyToPush<Note>(_ => [reference]);
        var pushable = await ready(new Note { Id = "n1" }, CancellationToken.None);

        await laptop.EnsureLocalAsync(reference);
        await using (var read = (await laptop.OpenAsync(reference))!)
        {
            using var copy = new MemoryStream();
            await read.CopyToAsync(copy);
            Assert.AreSequenceEqual(content, copy.ToArray());
        }

        await phone.ReleaseAcceptedAsync([reference], new BsyncItemStatus(BsyncItemState.Pending));
        var stillPinned = (await phone.Cache.GetEntryAsync(reference.Sha256)).Owners;
        await phone.ReleaseAcceptedAsync([reference], new BsyncItemStatus(BsyncItemState.Synced));
        var released = (await phone.Cache.GetEntryAsync(reference.Sha256)).Owners;
        var maintenance = await phone.RunMaintenanceAsync(TimeSpan.FromSeconds(5));

        Assert.AreEqual((100_000L, "photo.jpg"), (reference.Size, reference.FileName));
        Assert.Contains("attachment/" + reference.Id, entry.Owners);
        Assert.IsTrue(pushable);
        Assert.IsTrue(await laptop.IsLocalAsync(reference));
        Assert.Contains("attachment/" + reference.Id, stillPinned); // not accepted yet
        Assert.DoesNotContain("attachment/" + reference.Id, released);
        Assert.IsFalse(maintenance.HasRemainingWork);
    }

    [TestMethod(DisplayName = "D7: a deleted document is ready without uploads, and an oversized unseekable import is refused")]
    public async Task EdgeCases()
    {
        await using var device = await DeviceAsync("device");
        var ready = device.ReadyToPush<Note>(_ => throw new InvalidOperationException("not asked for a deleted document"));

        Assert.IsTrue(await ready(new Note { Id = "gone", Deleted = true }, CancellationToken.None));
        await using var small = await BsyncAttachments.CreateAsync(
            new BsyncFileBlobCache(Path.Combine(_root, "small", "bytes")), new BsyncInMemoryOrchestrationStore(), new BsyncFileBlobCacheLock(Path.Combine(_root, "small", "locks")),
            _app.GetTestServer().CreateClient(), new BsyncAttachmentOptions { MaxUnseekableImportBytes = 10 });
        await Assert.ThrowsExactlyAsync<IOException>(() => small.ImportAsync(new UnseekableStream(new byte[11]), "big", "application/octet-stream"));
    }

    [TestMethod(DisplayName = "B8: a file known to be on the server is trusted for UploadConfirmationValidity only, then confirmed again")]
    public async Task ServerCopyIsConfirmedAgainAfterTheValidity()
    {
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(DateTimeOffset.UtcNow);
        var requests = new CountingHandler(_app.GetTestServer().CreateHandler());
        var client = new HttpClient(requests) { BaseAddress = _app.GetTestServer().BaseAddress };
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "user");
        client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "team");
        var directory = Path.Combine(_root, "clock");
        await using var device = await BsyncAttachments.CreateAsync(
            new BsyncFileBlobCache(Path.Combine(directory, "bytes")),
            new BsyncInMemoryOrchestrationStore(),
            new BsyncFileBlobCacheLock(Path.Combine(directory, "locks")),
            client,
            new BsyncAttachmentOptions
            {
                Transfer = new BsyncHttpBlobTransferOptions { DirectUploads = false },
                Jobs = new BsyncBlobTransferManagerOptions { TimeProvider = time, UploadConfirmationValidity = TimeSpan.FromMinutes(10) },
            });
        var reference = await device.ImportAsync(new MemoryStream([1, 2, 3]), "a.bin", "application/octet-stream");

        Assert.IsTrue(await device.EnsureUploadedAsync([reference]));
        var afterUpload = requests.Count;
        Assert.IsGreaterThan(0, afterUpload);

        time.Advance(TimeSpan.FromMinutes(9));
        Assert.IsTrue(await device.EnsureUploadedAsync([reference]));
        Assert.AreEqual(afterUpload, requests.Count, "Within the validity the earlier confirmation is trusted.");

        // The server's collector may have deleted an upload no document referenced since: ask again.
        time.Advance(TimeSpan.FromMinutes(2));
        Assert.IsTrue(await device.EnsureUploadedAsync([reference]));
        Assert.IsGreaterThan(afterUpload, requests.Count);
    }

    [TestMethod(DisplayName = "B4: MaintainPinsAsync releases the pins of abandoned imports and keeps referenced and app pins")]
    public async Task AbandonedImportPinsAreReleased()
    {
        await using var device = await DeviceAsync("pins");
        var kept = await device.ImportAsync(new MemoryStream([1, 2, 3]), "kept.bin", "application/octet-stream");
        var abandoned = await device.ImportAsync(new MemoryStream([4, 5, 6]), "draft.bin", "application/octet-stream");
        await device.Cache.PinAsync(abandoned.Sha256, "app/report-1");
        var asked = new List<string>();
        ValueTask<BsyncBlobOwnerResolution> Resolve(string id, CancellationToken _)
        {
            asked.Add(id);
            return ValueTask.FromResult(id == kept.Id ? BsyncBlobOwnerResolution.Live : BsyncBlobOwnerResolution.Released);
        }

        var dry = await device.MaintainPinsAsync(Resolve, TimeSpan.FromSeconds(5), dryRun: true);
        Assert.Contains("attachment/" + abandoned.Id, (await device.Cache.GetEntryAsync(abandoned.Sha256)).Owners, "A dry run changes nothing.");

        var result = await device.MaintainPinsAsync(Resolve, TimeSpan.FromSeconds(5));

        Assert.AreEqual(1, dry.ReleasedOwners);
        Assert.AreEqual(1, result.ReleasedOwners);
        CollectionAssert.AreEquivalent(new[] { kept.Id, abandoned.Id, kept.Id, abandoned.Id }, asked);
        Assert.Contains("attachment/" + kept.Id, (await device.Cache.GetEntryAsync(kept.Sha256)).Owners);
        CollectionAssert.AreEqual(new[] { "app/report-1" }, (await device.Cache.GetEntryAsync(abandoned.Sha256)).Owners.ToArray());
    }

    [TestMethod(DisplayName = "D7: a custom IBsyncBlobTransport carries a file between devices; Transfer is HTTP-only")]
    public async Task CustomTransportCarriesFilesBetweenDevices()
    {
        var server = new ConcurrentDictionary<string, byte[]>(StringComparer.Ordinal);
        var phoneTransport = new InMemoryBlobTransport(server: server);
        var laptopTransport = new InMemoryBlobTransport(server: server);
        await using var phone = await BsyncAttachments.CreateAsync(
            new BsyncFileBlobCache(Path.Combine(_root, "custom-phone", "bytes")),
            new BsyncInMemoryOrchestrationStore(),
            new BsyncFileBlobCacheLock(Path.Combine(_root, "custom-phone", "locks")),
            phoneTransport);
        await using var laptop = await BsyncFileAttachments.OpenAsync(Path.Combine(_root, "custom-laptop"), new BsyncInMemoryOrchestrationStore(), laptopTransport);
        var content = Enumerable.Range(0, 50_000).Select(i => (byte)(i % 249)).ToArray();

        var reference = await phone.ImportAsync(new MemoryStream(content), "scan.pdf", "application/pdf");
        Assert.IsTrue(await phone.ReadyToPush<Note>(_ => [reference])(new Note { Id = "n1" }, CancellationToken.None));
        laptopTransport.BreakNextDownloadAfter = 20_000;
        await Assert.ThrowsExactlyAsync<IOException>(() => laptop.EnsureLocalAsync(reference));
        await laptop.EnsureLocalAsync(reference);

        await using (var read = (await laptop.OpenAsync(reference))!)
        {
            using var copy = new MemoryStream();
            await read.CopyToAsync(copy);
            Assert.AreSequenceEqual(content, copy.ToArray());
        }

        Assert.AreSequenceEqual(new long[] { 0, 20_000 }, laptopTransport.DownloadOffsets.ToArray());
        Assert.AreSame(phoneTransport, phone.Transport);
        Assert.ThrowsExactly<InvalidOperationException>(() => phone.Transfer);
        await using var http = await DeviceAsync("http");
        Assert.AreSame(http.Transfer, http.Transport);
    }

    private sealed class CountingHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        private int _count;

        public int Count => _count;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _count);
            return base.SendAsync(request, cancellationToken);
        }
    }

    private sealed class UnseekableStream(byte[] content) : MemoryStream(content)
    {
        public override bool CanSeek => false;
    }
}
