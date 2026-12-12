using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class Published040OrchestrationTests
{
    [TestMethod]
    public async Task ActualPublishedMetadataPinsPartialsAndV1EncryptionSurviveUpgrade()
    {
        var directory = Path.Combine(Path.GetTempPath(), "bsync-upgrade040-" + Guid.NewGuid().ToString("N"));
        ExtractFixture(Path.Combine(AppContext.BaseDirectory, "Fixtures", "published040.zip"), directory);
        var account = new BsyncAccountScope("fixtures", "published040", "alice");
        try
        {
            await using var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(Path.Combine(directory, "orchestration.db"), account);
            var expected = JsonSerializer.Deserialize<BsyncOrchestrationRecord[]>(await File.ReadAllTextAsync(Path.Combine(directory, "records.json")))!;
            Assert.AreSequenceEqual(expected, await metadata.ReadPageAsync("", null, 1000));
            Assert.IsFalse(await metadata.TryWriteAsync([new("probe", null, "should not commit")], new("fixture-owner", "stale")));
            Assert.IsNull(await metadata.ReadAsync("probe"));
            var cache = new BsyncManagedBlobCache(new BsyncFileBlobCache(Path.Combine(directory, "plaintext")), metadata,
                new BsyncFileBlobCacheLock(Path.Combine(directory, "locks")), 100000, 100000);
            var hash = Convert.ToHexStringLower(SHA256.HashData(new byte[] { 1, 2, 3, 4 }));
            Assert.Contains("draft/fixture", (await cache.GetEntryAsync(hash)).Owners);
            using var http = new HttpClient { BaseAddress = new("https://published040.invalid/") };
            var transfers = new BsyncBlobTransferManager(metadata, cache, new(http));
            Assert.AreEqual(BsyncBlobTransferState.Complete, (await transfers.GetAsync(hash, BsyncBlobTransferDirection.Download))!.State);
            var pendingHash = Convert.ToHexStringLower(SHA256.HashData(new byte[] { 5, 6, 7 }));
            Assert.AreEqual(BsyncBlobTransferState.Queued, (await transfers.GetAsync(pendingHash, BsyncBlobTransferDirection.Download))!.State);
            Assert.AreEqual(1, await cache.PartialLengthAsync(pendingHash));
            var model = new BsyncLocalReadModel(metadata, "tasks");
            await using var reader = (await model.OpenActiveAsync())!;
            Assert.AreEqual("second", reader.Generation.SourceVersion);
            Assert.AreEqual("new", Assert.ContainsSingle((await reader.ReadPageAsync(10)).Rows).Payload);
            var keys = new FixtureKeys();
            var encrypted = new BsyncEncryptedBlobCache(new BsyncFileBlobCache(Path.Combine(directory, "encrypted")), metadata,
                new BsyncFileBlobCacheLock(Path.Combine(directory, "encrypted-locks")), keys, new(account, "blobs", 1), new BsyncPlatformBlobEncryption());
            var encryptedHash = Convert.ToHexStringLower(SHA256.HashData(new byte[] { 11, 12, 13, 14 }));
            Assert.AreEqual(4, await encrypted.SizeAsync(encryptedHash));
            var encryptedPartial = Convert.ToHexStringLower(SHA256.HashData(new byte[] { 21, 22, 23 }));
            Assert.AreEqual(2, await encrypted.PartialLengthAsync(encryptedPartial));
            // The v2 writer is explicitly selected; migration retains the published v1 source.
            var v2 = new BsyncChunkedEncryptedBlobCache(new BsyncBlobCacheChunkStore(new BsyncFileBlobCache(Path.Combine(directory, "v2"))), metadata,
                new BsyncFileBlobCacheLock(Path.Combine(directory, "v2-operations")), new BsyncFileAccountResourceLock(Path.Combine(directory, "v2-lifetimes")), keys,
                new(account, "blobs", 2), new BsyncPlatformBlobEncryption());
            await v2.MigrateAsync(encrypted, encryptedHash);
            Assert.AreEqual(4, await v2.SizeAsync(encryptedHash));
            Assert.AreEqual(4, await encrypted.SizeAsync(encryptedHash));
            Assert.AreEqual(2, await encrypted.PartialLengthAsync(encryptedPartial));
            await using var migrated = (await v2.OpenReadAsync(encryptedHash))!;
            Assert.AreEqual(encryptedHash, Convert.ToHexStringLower(await SHA256.HashDataAsync(migrated)));
        }
        finally { BsyncSqliteStorePool.Release(Path.Combine(directory, "orchestration.db")); Directory.Delete(directory, true); }
    }
    /// <summary>
    /// Extracts the fixture as captured. It was zipped on Windows, so its entry names use '\' as the separator, which
    /// ZipFile keeps as part of the file name on Linux and macOS; each entry is extracted here with either separator.
    /// </summary>
    private static void ExtractFixture(string archive, string directory)
    {
        using var zip = ZipFile.OpenRead(archive);
        var root = Path.GetFullPath(directory) + Path.DirectorySeparatorChar;
        foreach (var entry in zip.Entries)
        {
            var name = entry.FullName.Replace('\\', '/');
            var target = Path.GetFullPath(Path.Combine(directory, name));
            if (!target.StartsWith(root, StringComparison.Ordinal))
            {
                // Zip Slip: an entry such as ../x must not land outside the extraction directory.
                throw new InvalidDataException($"The fixture entry '{entry.FullName}' leaves the extraction directory.");
            }
            if (name.EndsWith('/'))
            {
                Directory.CreateDirectory(target);
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target);
        }
    }

    private sealed class FixtureKeys : IBsyncLocalKeyProvider
    {
        public ValueTask<BsyncLocalKeyAccess> AcquireAsync(BsyncLocalKeyReference reference, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(BsyncLocalKeyAccess.Available(reference, Enumerable.Repeat((byte)7, 32).ToArray()));
    }
}
