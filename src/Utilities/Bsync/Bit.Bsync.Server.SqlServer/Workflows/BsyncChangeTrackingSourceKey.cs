
namespace Bit.Bsync;

/// <summary>A changed source key, including deleted keys whose parent mapping must be supplied by the host.</summary>
public sealed record BsyncChangeTrackingSourceKey(string Schema, string Table, string Key, bool Deleted);
