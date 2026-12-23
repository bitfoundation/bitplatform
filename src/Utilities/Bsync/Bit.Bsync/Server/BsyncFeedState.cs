namespace Bit.Bsync;

/// <summary>The state of one feed (a collection's scope) for operators (O2).</summary>
/// <param name="Scope">The scope (usually a tenant).</param>
/// <param name="Head">The highest version issued.</param>
/// <param name="PurgedThrough">The retention horizon: tombstones at or below it are gone.</param>
/// <param name="Accepted">Receipts of accepted operations still kept.</param>
/// <param name="Conflicts">Receipts of operations answered with a conflict still kept.</param>
/// <param name="Rejections">Receipts of rejected operations still kept.</param>
public sealed record BsyncFeedState(string Scope, long Head, long PurgedThrough, long Accepted, long Conflicts, long Rejections);
