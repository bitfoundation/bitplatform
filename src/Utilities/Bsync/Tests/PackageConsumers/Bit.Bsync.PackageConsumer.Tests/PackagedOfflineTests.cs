using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.PackageConsumer.Tests;

[TestClass]
public sealed class PackagedOfflineTests
{
    [TestMethod]
    public async Task EncryptedManagedCacheReopensAndRotatesWithoutChangingContentIdentity()
    {
        var directory = Directory.CreateTempSubdirectory("bsync-package-encryption-");
        try
        {
            var account = new BsyncAccountScope("consumer", "local", "alice");
            var metadata = new BsyncInMemoryOrchestrationStore();
            var locks = new BsyncFileBlobCacheLock(Path.Combine(directory.FullName, "locks"));
            var bytes = new BsyncFileBlobCache(Path.Combine(directory.FullName, "ciphertext"));
            var keys = new Keys();
            BsyncManagedBlobCache Open(int version) => new(new BsyncEncryptedBlobCache(bytes, metadata, locks, keys,
                new(account, "content", version), new BsyncPlatformBlobEncryption()), metadata, locks, 1024, 2048);
            var content = Encoding.UTF8.GetBytes("Package-only encrypted offline content");
            var original = await Open(1).ImportPinnedAsync(new MemoryStream(content), "pending-work");
            Assert.AreEqual(Convert.ToHexStringLower(SHA256.HashData(content)), original.Sha256);
            await Open(2).RotateEncryptionAsync(original.Sha256);
            keys.MinimumVersion = 2;
            await using var stream = await Open(2).OpenReadAsync(original.Sha256);
            Assert.IsNotNull(stream);
            using var output = new MemoryStream();
            await stream.CopyToAsync(output);
            Assert.AreSequenceEqual(content, output.ToArray());
            Assert.DoesNotContain(original.Sha256, await bytes.ListAsync());
        }
        finally { directory.Delete(true); }
    }

    [TestMethod]
    public async Task DirectReadsEnforceMembershipBeforeTakingAPage()
    {
        var server = new BsyncInMemorySyncServer<BsyncConformanceDocument>(new BsyncInMemorySyncServerOptions<BsyncConformanceDocument>()
        {
            Cloner = BsyncDocumentCloner.Json(BsyncConformanceJsonContext.Default.BsyncConformanceDocument),
            Fingerprint = document => JsonSerializer.Serialize(document, BsyncConformanceJsonContext.Default.BsyncConformanceDocument),
            Readers = document => [document.Title],
            PrincipalKey = caller => caller.Principal.FindFirst(ClaimTypes.Name)?.Value,
        });
        var alice = new BsyncCallContext(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], "test")), "team");
        await server.UpsertAsync("team", new() { Id = "a-private", Title = "bob" });
        await server.UpsertAsync("team", new() { Id = "b-shared", Title = "alice" });
        Assert.IsNull(await server.GetAsync(alice, "a-private"));
        Assert.AreEqual("b-shared", Assert.ContainsSingle(await server.ListAsync(alice, 1)).Document.Id);
        await server.UpsertAsync("team", new() { Id = "b-shared", Title = "bob" });
        Assert.IsNull(await server.GetAsync(alice, "b-shared"));
    }

    private sealed class Keys : IBsyncLocalKeyProvider
    {
        public int MinimumVersion { get; set; } = 1;
        public ValueTask<BsyncLocalKeyAccess> AcquireAsync(BsyncLocalKeyReference reference, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(reference.Version < MinimumVersion ? BsyncLocalKeyAccess.Unavailable(reference) :
                BsyncLocalKeyAccess.Available(reference, Enumerable.Repeat((byte)reference.Version, 32).ToArray()));
    }
}
