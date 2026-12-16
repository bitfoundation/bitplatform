using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using Amazon.S3;
using Amazon.S3.Model;
using Bit.Bsync.Samples.Tasks.Server;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

[TestClass]
public sealed class S3CompletionTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task CompletionPublishesVerifiedSnapshotEvenIfPresignedKeyIsReplaced(bool failPublication)
    {
        var root = Directory.CreateTempSubdirectory("bsync-s3-snapshot-").FullName;
        try
        {
            var s3 = DispatchProxy.Create<IAmazonS3, MutableS3>();
            var fake = (MutableS3)s3;
            fake.FailPublication = failPublication;
            var original = fake.Staged.ToArray();
            var hash = Convert.ToHexStringLower(SHA256.HashData(original));
            var store = new S3BlobStore(s3, "test-bucket", new BsyncFileSystemBlobStore(root)) { PresignUploads = true };
            if (failPublication)
            {
                await Assert.ThrowsExactlyAsync<IOException>(() => store.CompleteAsync("upload", hash));
                Assert.IsFalse(fake.Deleted);
            }
            else
            {
                Assert.IsTrue(await store.CompleteAsync("upload", hash));
                Assert.AreSequenceEqual(original, fake.Published);
                Assert.AreNotSequenceEqual(original, fake.Staged);
                Assert.IsTrue(fake.Deleted);
            }
            Assert.IsEmpty(Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories));
            Assert.AreEqual(0, fake.Copies);
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod]
    [DataRow(2, 4)] // announced size exceeds the disk ceiling
    [DataRow(10, 2)] // streamed bytes exceed the announced size
    [DataRow(10, 5)] // truncated stream
    public async Task InvalidSnapshotBoundsRetainRemoteStagingAndRemoveLocalPlaintext(long maximum, long announced)
    {
        var root = Directory.CreateTempSubdirectory("bsync-s3-bounds-").FullName;
        try
        {
            var s3 = DispatchProxy.Create<IAmazonS3, MutableS3>();
            var fake = (MutableS3)s3; fake.AnnouncedLength = announced;
            var store = new S3BlobStore(s3, "test-bucket", new BsyncFileSystemBlobStore(root)) { PresignUploads = true, MaximumStagedBytes = maximum };
            await Assert.ThrowsExactlyAsync<InvalidDataException>(() => store.CompleteAsync("upload", Convert.ToHexStringLower(SHA256.HashData(fake.Staged))));
            Assert.IsNull(fake.Published); Assert.IsFalse(fake.Deleted);
            Assert.IsEmpty(Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories));
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod(DisplayName = "F1: on S3, an upload of content already stored (deduplicated) marks the object stored again, so the collector's grace period covers it")]
    [S3Condition]
    public async Task DeduplicatedUploadRefreshesTheObject()
    {
        var root = Directory.CreateTempSubdirectory("bsync-s3-dedup-").FullName;
        var bucket = $"bsync-{Guid.NewGuid():N}";
        using var s3 = new AmazonS3Client(
            new Amazon.Runtime.BasicAWSCredentials("test", "test"),
            new AmazonS3Config { ServiceURL = Environment.GetEnvironmentVariable("BSYNC_S3")!, ForcePathStyle = true, AuthenticationRegion = "us-east-1" });
        try
        {
            await s3.PutBucketAsync(bucket);
            var store = new S3BlobStore(s3, bucket, new BsyncFileSystemBlobStore(root));
            var content = new byte[3000];
            new Random(5).NextBytes(content);
            var hash = Convert.ToHexStringLower(SHA256.HashData(content));
            async Task<DateTimeOffset> UploadAsync(string scope)
            {
                var upload = BsyncFileSystemBlobStore.UploadKey(scope, hash);
                Assert.AreEqual(content.Length, await store.AppendAsync(upload, 0, new MemoryStream(content), content.Length));
                Assert.IsTrue(await store.CompleteAsync(upload, hash));
                var listed = new List<(string Sha256, DateTimeOffset Stored)>();
                await foreach (var item in store.ListAsync())
                {
                    listed.Add(item);
                }

                return listed.Single(i => i.Sha256 == hash).Stored;
            }

            var first = await UploadAsync("team-1");
            await Task.Delay(TimeSpan.FromSeconds(1.5)); // S3 keeps LastModified to the second
            var again = await UploadAsync("team-2");

            Assert.IsGreaterThan(first, again);
            await using var read = (await store.OpenReadAsync(hash))!;
            using var copy = new MemoryStream();
            await read.CopyToAsync(copy);
            Assert.AreSequenceEqual(content, copy.ToArray());
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    public class MutableS3 : DispatchProxy
    {
        public byte[] Staged = [1, 2, 3, 4];
        public byte[]? Published;
        public long AnnouncedLength = 4;
        public bool Deleted, FailPublication;
        public int Copies;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            switch (method!.Name)
            {
                case "GetObjectMetadataAsync":
                    var key = (string)args![1]!;
                    if (key.StartsWith("uploads/", StringComparison.Ordinal))
                        return Task.FromResult(new GetObjectMetadataResponse { ContentLength = Staged.Length });
                    // Replace the untrusted staging key exactly between hashing and publication.
                    Staged = [9, 8, 7, 6];
                    return Task.FromException<GetObjectMetadataResponse>(new AmazonS3Exception("missing") { StatusCode = HttpStatusCode.NotFound });
                case "GetObjectAsync":
                    return Task.FromResult(new GetObjectResponse { ContentLength = AnnouncedLength, ResponseStream = new MemoryStream(Staged.ToArray()) });
                case "PutObjectAsync":
                    Assert.IsFalse(((PutObjectRequest)args![0]!).UseChunkEncoding);
                    if (FailPublication) return Task.FromException<PutObjectResponse>(new IOException("Injected publication interruption."));
                    using (var bytes = new MemoryStream()) { ((PutObjectRequest)args![0]!).InputStream.CopyTo(bytes); Published = bytes.ToArray(); }
                    Assert.AreEqual(Convert.ToBase64String(SHA256.HashData(Published)), ((PutObjectRequest)args![0]!).ChecksumSHA256);
                    return Task.FromResult(new PutObjectResponse());
                case "CopyObjectAsync":
                    Copies++; Published = Staged.ToArray(); return Task.FromResult(new CopyObjectResponse());
                case "DeleteObjectAsync":
                    Deleted = true; return Task.FromResult(new DeleteObjectResponse());
                case "Dispose": return null;
                default: throw new NotSupportedException(method.Name);
            }
        }
    }
}
