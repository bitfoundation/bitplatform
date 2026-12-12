namespace Bit.BevTools;

/// <summary>One browser storage entry. The preview is redacted in the browser, so a secret never reaches BevTools.</summary>
public sealed record BevToolsStorageEntry(string Key, int Size, string Preview, bool Redacted = false)
{
    /// <summary>An empty entry; JS interop fills it in property by property.</summary>
    public BevToolsStorageEntry() : this(string.Empty, 0, string.Empty) { }
}
