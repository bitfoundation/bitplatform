namespace Bit.Bsync;

/// <summary>
/// One row a follower tab's write touched, sent to the writer tab (<see cref="BsyncBlazeDbChangeSet"/>): the row as the
/// follower read it (<see cref="Before"/>, null when absent) and as it wrote it (<see cref="After"/>, null when deleted), as
/// JSON of the row type.
/// </summary>
/// <param name="Table"><c>records</c>, <c>index</c> or <c>meta</c>.</param>
/// <param name="Key">The row's key.</param>
/// <param name="Before">The row the follower's write started from.</param>
/// <param name="After">The row the follower's write left.</param>
internal sealed record BsyncBlazeDbChange(string Table, string Key, string? Before, string? After);
