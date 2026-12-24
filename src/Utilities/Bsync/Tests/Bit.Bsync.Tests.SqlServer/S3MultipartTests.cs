using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using Amazon.S3;
using Amazon.S3.Model;
using Bit.Bsync.Samples.Tasks.Server;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

[TestClass]
public sealed class S3MultipartTests
{
    [TestMethod]
    public async Task SweepRetainsVerifiedCompletionForDelayedReplay()
    {
        var root = Directory.CreateTempSubdirectory("bsync-s3-verified-sweep-").FullName;
        try
        {
            await using var metadata = new BsyncInMemoryOrchestrationStore();
            var sdk = DispatchProxy.Create<IAmazonS3, Service>(); var service = (Service)sdk; var grants = 0;
            var provider = new S3MultipartProtocol(sdk, "bucket", "", "scope", metadata, new BsyncFileBlobCacheLock(root), new("https://authority.test/"),
                (_, _, _) => { grants++; return Task.CompletedTask; });
            var id = Guid.NewGuid().ToString("N"); var hash = Convert.ToHexStringLower(SHA256.HashData(service.Bytes));
            await Assert.ThrowsExactlyAsync<IOException>(() => provider.StartAsync(id, hash, 4, default));
            await provider.StartAsync(id, hash, 4, default); await provider.CompleteAsync(id, hash, default);
            var record = Assert.ContainsSingle(await metadata.ReadPageAsync("s3-multipart/", null, 10));
            var state = System.Text.Json.Nodes.JsonNode.Parse(record.Payload)!;
            state["LastActivityUtc"] = DateTimeOffset.UtcNow.AddDays(-2);
            Assert.IsTrue(await metadata.TryWriteAsync([new(record.Key, record.Revision, state.ToJsonString())]));
            var swept = await provider.SweepAsync(DateTimeOffset.UtcNow.AddHours(-1));
            Assert.AreEqual(0, swept.Aborted); Assert.AreEqual(1, swept.Retained);
            Assert.IsTrue((await provider.StartAsync(id, hash, 4, default))!.VerifiedComplete);
            Assert.AreEqual(2, grants); Assert.AreEqual(1, service.Completions); Assert.AreEqual(1, service.Publications);
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod]
    public async Task SweepRecoversLostInitiationOrphanRetainsUnknownStateAndRetriesFailedCleanup()
    {
        var root = Directory.CreateTempSubdirectory("bsync-s3-sweep-").FullName;
        try
        {
            await using var metadata = new BsyncInMemoryOrchestrationStore();
            var sdk = DispatchProxy.Create<IAmazonS3, Service>(); var service = (Service)sdk;
            var provider = new S3MultipartProtocol(sdk, "bucket", "", "scope", metadata, new BsyncFileBlobCacheLock(root), new("https://authority.test/"), (_, _, _) => Task.CompletedTask);
            var id = Guid.NewGuid().ToString("N"); var hash = new string('a', 64);
            await Assert.ThrowsExactlyAsync<IOException>(() => provider.StartAsync(id, hash, 4, default));
            Assert.AreEqual(1, (await provider.SweepAsync(DateTimeOffset.UtcNow.AddHours(-1))).Retained);
            var record = Assert.ContainsSingle(await metadata.ReadPageAsync("s3-multipart/", null, 10));
            var state = System.Text.Json.Nodes.JsonNode.Parse(record.Payload)!;
            state["LastActivityUtc"] = DateTimeOffset.UtcNow.AddDays(-2);
            var unknownKey = record.Key[..^32] + Guid.NewGuid().ToString("N");
            Assert.IsTrue(await metadata.TryWriteAsync([new(record.Key, record.Revision, state.ToJsonString()), new(unknownKey, null, "{\"Version\":99}")]));
            service.AbortFailures = 1;
            var failed = await provider.SweepAsync(DateTimeOffset.UtcNow.AddHours(-1));
            Assert.AreEqual(1, failed.Failed); Assert.AreEqual(1, failed.Retained);
            Assert.Contains("\"Aborted\":true", (await metadata.ReadAsync(record.Key))!.Payload);
            var recovered = await provider.SweepAsync(DateTimeOffset.UtcNow.AddHours(-1));
            Assert.AreEqual(1, recovered.Aborted); Assert.AreEqual(2, service.Aborts);
            Assert.AreEqual("{\"Version\":99}", (await metadata.ReadAsync(unknownKey))!.Payload);
            Assert.AreEqual(0, (await provider.SweepAsync(DateTimeOffset.UtcNow.AddHours(-1))).Aborted);
            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => provider.StartAsync(id, hash, 4, default));
        }
        finally { Directory.Delete(root, true); }
    }
    [TestMethod(DisplayName = "F1: a presigned part URL signs the part's length, so the bucket refuses a part of any other size")]
    public async Task PartTicketSignsItsLength()
    {
        var root = Directory.CreateTempSubdirectory("bsync-s3-part-length-").FullName;
        try
        {
            await using var metadata = new BsyncInMemoryOrchestrationStore();
            var sdk = DispatchProxy.Create<IAmazonS3, Service>(); var service = (Service)sdk;
            var provider = new S3MultipartProtocol(sdk, "bucket", "", "scope", metadata, new BsyncFileBlobCacheLock(root), new("https://authority.test/"), (_, _, _) => Task.CompletedTask);
            var id = Guid.NewGuid().ToString("N"); var hash = Convert.ToHexStringLower(SHA256.HashData(service.Bytes));
            await Assert.ThrowsExactlyAsync<IOException>(() => provider.StartAsync(id, hash, 4, default)); // the initiation's reply is lost once
            await provider.StartAsync(id, hash, 4, default);

            var ticket = await provider.AuthorizePartAsync(id, hash, 1, default);

            Assert.AreEqual(4, ticket.Length);
            Assert.AreEqual(4L, service.Presigned!.Headers.ContentLength);
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod]
    public async Task HashMismatchNeverPublishesOrGrantsAccess()
    {
        var root = Directory.CreateTempSubdirectory("bsync-s3-multipart-").FullName;
        try
        {
            await using var metadata = new BsyncInMemoryOrchestrationStore();
            var sdk = DispatchProxy.Create<IAmazonS3, Service>(); var service = (Service)sdk; var grants = 0;
            var provider = new S3MultipartProtocol(sdk, "bucket", "", "scope", metadata, new BsyncFileBlobCacheLock(root), new("https://authority.test/"), (_, _, _) => { grants++; return Task.CompletedTask; });
            var id = Guid.NewGuid().ToString("N"); var wrongHash = new string('a', 64);
            await Assert.ThrowsExactlyAsync<IOException>(() => provider.StartAsync(id, wrongHash, 4, default));
            await provider.StartAsync(id, wrongHash, 4, default);
            await Assert.ThrowsExactlyAsync<InvalidDataException>(() => provider.CompleteAsync(id, wrongHash, default));
            Assert.AreEqual(0, grants); Assert.IsNull(service.Published); Assert.IsTrue(service.Staged);
        }
        finally { Directory.Delete(root, true); }
    }
    [TestMethod]
    public async Task LostInitiationAndScopedGrantRecoverWithoutDuplicateUploadOrHashOnlyAccess()
    {
        var root = Directory.CreateTempSubdirectory("bsync-s3-multipart-").FullName;
        try
        {
            await using var metadata = new BsyncInMemoryOrchestrationStore();
            var sdk = DispatchProxy.Create<IAmazonS3, Service>(); var service = (Service)sdk;
            var hash = Convert.ToHexStringLower(SHA256.HashData(service.Bytes));
            var id = Guid.NewGuid().ToString("N"); int grants = 0;
            S3MultipartProtocol Provider(string scope) => new(sdk, "bucket", "", scope, metadata, new BsyncFileBlobCacheLock(root), new("https://authority.test/multipart/"), (_, _, _) =>
            { grants++; if (grants == 1) throw new IOException("Grant transaction failed."); return Task.CompletedTask; });
            await Assert.ThrowsExactlyAsync<IOException>(() => Provider("alice-generation").StartAsync(id, hash, 4, default));
            var session = await Provider("alice-generation").StartAsync(id, hash, 4, default);
            Assert.AreEqual(id, session!.SessionId); Assert.AreEqual(1, service.Initiations);
            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Provider("bob-generation").CompleteAsync(id, hash, default));
            await Assert.ThrowsExactlyAsync<InvalidDataException>(() => Provider("alice-generation").StartAsync(id, new string('b', 64), 4, default));
            await Assert.ThrowsExactlyAsync<IOException>(() => Provider("alice-generation").CompleteAsync(id, hash, default));
            Assert.AreSequenceEqual(service.Bytes, service.Published);
            Assert.IsTrue((await Provider("alice-generation").StartAsync(id, hash, 4, default))!.VerifiedComplete);
            Assert.AreEqual(2, grants); Assert.AreEqual(1, service.Completions); Assert.AreEqual(1, service.Publications);
            Assert.IsFalse(service.Staged);
            await Provider("alice-generation").AbortAsync(id, hash, default);
            await Provider("alice-generation").AbortAsync(id, hash, default);
            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Provider("alice-generation").CompleteAsync(id, hash, default));
        }
        finally { Directory.Delete(root, true); }
    }

    public class Service : DispatchProxy
    {
        public byte[] Bytes = [1, 2, 3, 4];
        public byte[]? Published;
        public int Initiations, Completions, Publications;
        public int AbortFailures, Aborts;
        public bool Staged;
        public GetPreSignedUrlRequest? Presigned;
        private string? _key;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            switch (method!.Name)
            {
                case "ListMultipartUploadsAsync":
                    return Task.FromResult(new ListMultipartUploadsResponse { IsTruncated = false, MultipartUploads = _key is null ? [] : [new MultipartUpload { Key = _key, UploadId = "remote-id" }] });
                case "InitiateMultipartUploadAsync":
                    Initiations++; _key = ((InitiateMultipartUploadRequest)args![0]!).Key;
                    return Task.FromException<InitiateMultipartUploadResponse>(new IOException("Initiated; reply lost."));
                case "ListPartsAsync":
                    if (Completions > 0) return Task.FromException<ListPartsResponse>(new AmazonS3Exception("No such upload") { ErrorCode = "NoSuchUpload" });
                    return Task.FromResult(new ListPartsResponse { IsTruncated = false, Parts = [new PartDetail { PartNumber = 1, Size = 4, ETag = "opaque" }] });
                case "GetObjectMetadataAsync":
                    var available = args![1]!.ToString()!.StartsWith("objects/", StringComparison.Ordinal) ? Published is not null : Staged;
                    return available ? Task.FromResult(new GetObjectMetadataResponse { ContentLength = 4 }) : Task.FromException<GetObjectMetadataResponse>(new AmazonS3Exception("Absent") { StatusCode = HttpStatusCode.NotFound });
                case "CompleteMultipartUploadAsync": Completions++; Staged = true; return Task.FromResult(new CompleteMultipartUploadResponse());
                case "GetObjectAsync": return Task.FromResult(new GetObjectResponse { ContentLength = 4, ResponseStream = new MemoryStream(Bytes, false) });
                case "PutObjectAsync":
                    Publications++;
                    var content = new MemoryStream(); ((PutObjectRequest)args![0]!).InputStream.CopyTo(content); Published = content.ToArray();
                    return Task.FromResult(new PutObjectResponse());
                case "DeleteObjectAsync": Staged = false; return Task.FromResult(new DeleteObjectResponse());
                case "AbortMultipartUploadAsync":
                    Aborts++;
                    if (AbortFailures-- > 0) return Task.FromException<AbortMultipartUploadResponse>(new IOException("Temporary cleanup failure."));
                    return Task.FromException<AbortMultipartUploadResponse>(new AmazonS3Exception("Gone") { ErrorCode = "NoSuchUpload" });
                case "GetPreSignedURLAsync": Presigned = (GetPreSignedUrlRequest)args![0]!; return Task.FromResult("https://bucket.test/part");
                case "Dispose": return null;
                default: throw new NotSupportedException(method.Name);
            }
        }
    }
}
