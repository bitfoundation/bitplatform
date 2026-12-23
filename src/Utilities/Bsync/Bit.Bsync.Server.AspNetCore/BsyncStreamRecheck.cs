namespace Bit.Bsync;

/// <summary>
/// The re-check a hint, multiplexed hint or page stream makes at a wake before it sends anything (P3, C1): whether the
/// caller still resolves to its scope and still holds what its subscriptions resolved to. Each check runs application
/// code (the scope resolver, the rules' authorization), and a busy scope wakes every stream at its commit rate, so a
/// stream checks at most once per <see cref="Interval"/>: a wake sooner than that waits out the rest of the interval (the
/// wakes meanwhile coalesce into it) and is then checked. Nothing is ever sent without a check right before it.
/// </summary>
internal sealed class BsyncStreamRecheck(TimeProvider time)
{
    /// <summary>The least time between two checks of one stream.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    private long? _checkedAt;

    /// <summary>Runs <paramref name="check"/>, waiting first until <see cref="Interval"/> passed since the stream's previous check.</summary>
    public async Task<bool> StillListensAsync(Func<bool> check, CancellationToken cancellationToken)
    {
        if (_checkedAt is { } checkedAt && time.GetElapsedTime(checkedAt) is var elapsed && elapsed < Interval)
        {
            await Task.Delay(Interval - elapsed, time, cancellationToken).ConfigureAwait(false);
        }

        _checkedAt = time.GetTimestamp();
        return check();
    }
}
