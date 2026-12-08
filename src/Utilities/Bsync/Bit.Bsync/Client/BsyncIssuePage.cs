namespace Bit.Bsync;

/// <summary>A page of <see cref="BsyncIssue"/>s, conflicts first, each kind in id order.</summary>
/// <param name="Items">The issues on this page.</param>
/// <param name="Total">All issues, on every page.</param>
public sealed record BsyncIssuePage(IReadOnlyList<BsyncIssue> Items, int Total);
