
namespace Bit.Bsync;

/// <summary>
/// Removes stored content nothing references any more (task F1): objects older than a grace period that are not in the
/// referenced set, and partial uploads abandoned for longer than that. Run it on a schedule (for example next to
/// <c>AddSyncRetention</c>); the grace period protects uploads whose documents have not been written yet.
/// </summary>
public static class BsyncBlobCollector
{
    /// <summary>Collects unreferenced objects stored before <c>now - minimumAge</c>. Returns objects and partial uploads removed.</summary>
    public static async Task<(int Objects, int Partials)> CollectAsync(
        IBsyncBlobStore store,
        Func<CancellationToken, Task<IReadOnlySet<string>>> referenced,
        TimeSpan minimumAge,
        TimeProvider? time = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(referenced);
        ArgumentOutOfRangeException.ThrowIfLessThan(minimumAge, TimeSpan.Zero);
        var cutoff = (time ?? TimeProvider.System).GetUtcNow() - minimumAge;
        var keep = await referenced(cancellationToken).ConfigureAwait(false);
        var candidates = new List<string>();
        await foreach (var (sha256, stored) in store.ListAsync(cancellationToken).ConfigureAwait(false))
        {
            if (stored < cutoff && !keep.Contains(sha256))
            {
                candidates.Add(sha256);
            }
        }

        // Re-read the references just before deleting, so content referenced meanwhile is kept, and list again, so content
        // uploaded again meanwhile (a deduplicated upload stores it anew, IBsyncBlobStore.ListAsync) is kept for its grace period.
        keep = await referenced(cancellationToken).ConfigureAwait(false);
        var stale = new HashSet<string>(candidates.Where(c => !keep.Contains(c)), StringComparer.Ordinal);
        if (stale.Count > 0)
        {
            await foreach (var (sha256, stored) in store.ListAsync(cancellationToken).ConfigureAwait(false))
            {
                if (stored >= cutoff)
                {
                    stale.Remove(sha256);
                }
            }
        }

        // Each delete checks the time again (DeleteStaleAsync): content stored again after the second listing is kept too.
        var objects = 0;
        foreach (var sha256 in candidates.Where(stale.Contains))
        {
            if (await store.DeleteStaleAsync(sha256, cutoff, cancellationToken).ConfigureAwait(false))
            {
                objects++;
            }
        }

        return (objects, await store.PurgePartialsAsync(cutoff, cancellationToken).ConfigureAwait(false));
    }
}
