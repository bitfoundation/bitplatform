namespace Bit.BlazorUI;

/// <summary>
/// What the <see cref="BitBlockType.View"/> of an atom type is handed: the block it shows, whether it may change it, and
/// the way to change it.
/// </summary>
public sealed class BitBlockContext
{
    private readonly Func<BitBlock, Task> _update;

    internal BitBlockContext(BitBlock block, bool readOnly, Func<BitBlock, Task> update)
    {
        Block = block;
        ReadOnly = readOnly;
        _update = update;
    }

    /// <summary>The block the view shows.</summary>
    public BitBlock Block { get; }

    /// <summary>Whether the editor is read-only or disabled, in which case the view changes nothing.</summary>
    public bool ReadOnly { get; }

    /// <summary>
    /// Replaces the block with a changed copy of it (made with <c>with</c> or <see cref="BitBlock.WithProp"/>) as one step
    /// of the editor's history, and updates the bound value. The copy keeps the block's id; a call while the editor is
    /// read-only changes nothing.
    /// </summary>
    public Task UpdateAsync(BitBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);

        return ReadOnly || block.Id != Block.Id ? Task.CompletedTask : _update(block);
    }
}
