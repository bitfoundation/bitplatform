namespace Bit.Bsync.SizeProbes;

/// <summary>The app's own EF Core entity in the Bsqlite probes.</summary>
public sealed class ProbeItem
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;
}
