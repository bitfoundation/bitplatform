using Bit.Bsync;
using Bit.Bsync.Samples.Attachments;
using FluentStorage;

var builder = WebApplication.CreateBuilder(args);
var data = Path.Combine(builder.Environment.ContentRootPath, "App_Data");

// Attachments on FluentStorage (O15). StorageFactory.Disk runs without cloud credentials; the same FluentStorageBlobStore
// works on the IStore an application already configures for S3 (FluentStorage.AWS) or Azure Blob Storage
// (FluentStorage.Azure.Blobs). Uploads in progress stay on the server's own disk.
IBsyncBlobStore blobs = new FluentStorageBlobStore(
    StorageFactory.Disk(Path.Combine(data, "attachments")),
    new BsyncFileSystemBlobStore(Path.Combine(data, "blob-staging")));

var app = builder.Build();

// Sample only: every caller is anonymous and shares one scope (mapping logs a warning about it). A real application
// authenticates the routes (.RequireAuthorization()), resolves the scope from the user and keeps its blob rules in its
// tables; clients use BsyncHttpBlobTransfer or BsyncAttachments against these routes.
app.MapBitBsyncBlobs(blobs, new SampleBlobAccess(), new BsyncEndpointOptions
{
    SupportedSchemas = new HashSet<string>(),
    ResolveScope = BsyncEndpointOptions.SharedScope("sample"),
    AllowAnonymous = true,
});

app.Run();
