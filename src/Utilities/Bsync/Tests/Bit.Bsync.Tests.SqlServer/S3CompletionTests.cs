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
