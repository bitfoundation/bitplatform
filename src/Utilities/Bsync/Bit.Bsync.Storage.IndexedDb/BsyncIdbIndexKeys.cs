
namespace Bit.Bsync;

/// <summary>Index keys to store for a record, if it still has <see cref="Stamp"/>.</summary>
internal sealed record BsyncIdbIndexKeys(string Id, string Stamp, Dictionary<string, string> IndexKeys);
