
namespace Bit.Bsync;

/// <summary>Published by an authority after a push committed changes. A hint only: it may be missed.</summary>
/// <param name="Scope">The scope whose documents changed.</param>
/// <param name="Ids">The changed document ids.</param>
public sealed record BsyncAuthorityCommit(string Scope, IReadOnlyList<string> Ids)
{
    /// <summary>
    /// With read membership, the principals that could read a changed document before or after the commit (P3): only
    /// their hint streams need to wake. <see langword="null"/> means unknown, so every stream of the scope wakes.
    /// </summary>
    public IReadOnlyCollection<string>? Principals { get; init; }

    /// <summary>
    /// Whether every server process hears of the commit by itself: it was found by watching the database, or arrived from
    /// another process (a relay, the host's own message bus). An authority passes such a commit to its own subscribers only,
    /// never on to other processes. <see langword="false"/>, the default, for a commit this process made, whatever it knows
    /// about the changed <see cref="Ids"/>.
    /// </summary>
    public bool IsRemote { get; init; }
}
