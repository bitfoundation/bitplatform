
namespace Bit.Bsync;

/// <summary>Configured contributing table with a single bounded string, integer or GUID primary key.</summary>
public sealed record BsyncChangeTrackingSourceTable(string Schema, string Table, string KeyColumn);
