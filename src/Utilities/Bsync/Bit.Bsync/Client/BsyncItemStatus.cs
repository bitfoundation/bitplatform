namespace Bit.Bsync;

/// <summary>The synchronization status of one document.</summary>
/// <param name="State">The state.</param>
/// <param name="Detail">The rejection code, when <see cref="BsyncItemState.Rejected"/>.</param>
public sealed record BsyncItemStatus(BsyncItemState State, string? Detail = null)
{
    /// <summary>Values that complete the rejection code in <see cref="Detail"/> (task C5), when the server sent any.</summary>
    public IReadOnlyDictionary<string, string>? Arguments { get; init; }
}
