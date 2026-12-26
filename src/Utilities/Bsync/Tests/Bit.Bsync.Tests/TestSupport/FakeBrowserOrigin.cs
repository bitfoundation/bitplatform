namespace Bit.Bsync.Tests.TestSupport;

/// <summary>
/// What the tabs of one origin share: IndexedDB databases and Web Locks. Stands in for the attachment packages' own scripts,
/// so what .NET does with them runs without a browser; the browser tests run the scripts themselves.
/// </summary>
internal sealed class FakeBrowserOrigin
{
    public Lock Gate { get; } = new();

    public Dictionary<string, SortedDictionary<string, BsyncOrchestrationRecord>> Metadata { get; } = new();

    public Dictionary<string, BlobDatabase> Blobs { get; } = new();

    /// <summary>The stores only a tab that retired them itself opens.</summary>
    public HashSet<string> Retired { get; } = [];

    /// <summary>The import staging a pass over it found idle: the next pass removes it.</summary>
    public HashSet<string> Idle { get; } = [];

    public Dictionary<string, (bool Exclusive, HashSet<string> Tokens)> Locks { get; } = new();

    /// <summary>How many bytes of blobs fit.</summary>
    public long BlobQuota { get; set; } = long.MaxValue;

    public long BlobBytes()
    {
        lock (Gate)
        {
            return Blobs.Values.Sum(db => db.Objects.Values.Sum(o => (long)o.Length) + db.Partials.Values.Sum(p => p.Length));
        }
    }

    public sealed class BlobDatabase
    {
        public SortedDictionary<string, byte[]> Objects { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, MemoryStream> Partials { get; } = new(StringComparer.Ordinal);
    }
}
