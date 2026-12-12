namespace Bit.Bsync;

/// <summary>
/// A setting of the Bsync tables (table <c>bs_meta</c>): the epoch, the version floor of the last new epoch and retention
/// leases. Added to the application's model by <see cref="BitBsyncServerEntityFrameworkCore.AddBitBsync"/>.
/// </summary>
public sealed class BsyncMetaRow
{
    /// <summary>The setting's name (<c>key</c>).</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>The setting's value (<c>value</c>).</summary>
    public string Value { get; set; } = string.Empty;
}
