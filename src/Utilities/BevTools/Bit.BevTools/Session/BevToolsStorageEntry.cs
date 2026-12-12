namespace Bit.BevTools;

/// <summary>One browser storage entry. The preview is redacted in the browser, so a secret never reaches BevTools.</summary>
public sealed record BevToolsStorageEntry(string Key, int Size, string Preview, bool Redacted = false)
{
    /// <summary>
    /// An empty entry; JS interop fills it in property by property, since in a Native AOT app it has no code for the
    /// constructor that takes the values. Public for System.Text.Json to find it, but hidden from IntelliSense.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public BevToolsStorageEntry() : this(string.Empty, 0, string.Empty) { }
}
