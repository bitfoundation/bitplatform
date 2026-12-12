
namespace Bit.Bsync;

internal sealed record BsyncMultipartResumeState(int Version, string OperationId, string Sha256, long Size, BsyncMultipartUploadSession? Session);
