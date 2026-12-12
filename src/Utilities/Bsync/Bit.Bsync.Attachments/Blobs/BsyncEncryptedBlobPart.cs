
namespace Bit.Bsync;

internal sealed record BsyncEncryptedBlobPart(string CipherHash, int Length, string KeyId, int KeyVersion);
