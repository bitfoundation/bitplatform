
namespace Bit.Bsync;

/// <summary>A derived row. Payload serialization and its schema belong to the host; credentials must not be stored.</summary>
/// <param name="Id">Unique identity within a generation, at most 256 characters.</param>
/// <param name="Payload">Host-serialized projected data, at most 262144 characters.</param>
public sealed record BsyncReadModelRow(string Id, string Payload);
