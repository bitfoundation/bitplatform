namespace Bit.Bsync;

/// <summary>The state of an upload, as the server reports it.</summary>
/// <param name="Received">How many bytes of the content the server holds.</param>
/// <param name="Complete">Whether the server holds the verified content for the caller.</param>
/// <param name="UploadUrl">
/// A short-lived presigned URL to which the whole content may be sent in one <c>PUT</c> instead of in chunks, when the
/// server's store is an object store that offers them; <see langword="null"/> otherwise.
/// </param>
public sealed record BsyncBlobUploadStatus(long Received, bool Complete, Uri? UploadUrl = null);
