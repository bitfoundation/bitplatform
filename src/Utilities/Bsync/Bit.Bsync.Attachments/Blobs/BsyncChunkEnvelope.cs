
namespace Bit.Bsync;

/// <summary>A sealed manifest. <paramref name="Sealing"/> 2 binds role and <paramref name="Length"/> (A9); 0 is the pre-0.6 seal.</summary>
internal sealed record BsyncChunkEnvelope(string Generation, string KeyId, int KeyVersion, string Ciphertext, int Sealing = 0, long Length = -1);
