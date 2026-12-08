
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
}
