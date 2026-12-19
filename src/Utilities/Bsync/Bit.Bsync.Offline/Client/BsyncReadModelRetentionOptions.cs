
namespace Bit.Bsync;

/// <summary>Reader-owned retention ceilings. Rebuild refuses additional staging when protected generations exhaust them.</summary>
public sealed class BsyncReadModelRetentionOptions
{
    /// <summary>Maximum active/building/retired generation markers, default 64.</summary>
    public int MaximumGenerations { get; init; } = 64;
    /// <summary>Maximum stored rows across all generations, default one million.</summary>
    public long MaximumRows { get; init; } = 1_000_000;
    /// <summary>Maximum serialized UTF-16 row payload bytes, default 128 MiB; provider/index/encryption overhead is additional.</summary>
    public long MaximumPayloadBytes { get; init; } = 128L * 1024 * 1024;
}
