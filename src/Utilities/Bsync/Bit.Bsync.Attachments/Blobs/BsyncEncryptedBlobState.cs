
namespace Bit.Bsync;

internal sealed record BsyncEncryptedBlobState(int Schema, BsyncEncryptedBlobPart? Complete, BsyncEncryptedBlobPart? Partial);
