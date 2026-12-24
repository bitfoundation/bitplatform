namespace Bit.Bsync;

/// <summary>
/// An attachment named by a document (task F1). The bytes never enter the document's JSON: they live in content-addressed
/// stores on the device (<see cref="IBsyncBlobCache"/>) and on the server, identified by <see cref="Sha256"/>.
/// </summary>
/// <param name="Id">The attachment's id within its document.</param>
/// <param name="Sha256">The SHA-256 of the content, lowercase hexadecimal.</param>
/// <param name="Size">The content length in bytes.</param>
/// <param name="ContentType">The media type.</param>
/// <param name="FileName">The original file name, for display.</param>
public sealed record BsyncBlobReference(string Id, string Sha256, long Size, string ContentType, string FileName);
