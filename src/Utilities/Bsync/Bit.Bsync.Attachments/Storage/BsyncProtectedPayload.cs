
namespace Bit.Bsync;

internal sealed record BsyncProtectedPayload(string KeyId, int Version, string Ciphertext);
