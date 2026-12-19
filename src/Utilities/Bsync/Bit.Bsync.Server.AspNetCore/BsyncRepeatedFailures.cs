using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Security.Cryptography;
using System.Text;

namespace Bit.Bsync;

/// <summary>
/// O1, A3: notices a push that keeps failing with <c>503</c>. A replica resends exactly the same operations after an
/// unavailable answer, so the same request seen failing again is a replica stuck behind a server-side problem. Counts
/// <c>bsync.server.push.repeated_unavailable</c> and logs a warning at the third failure and every tenth after. Only a
/// hash of the first operation id and the operation count is kept (no ids or bodies), for at most 4,096 requests.
/// </summary>
internal static class BsyncRepeatedFailures
{
    private const int Capacity = 4096;

    private static readonly Counter<long> Repeated = BsyncEndpoints.ServerMeter.CreateCounter<long>(
        "bsync.server.push.repeated_unavailable", "{request}",
        "Pushes answered 503 again after an earlier 503 for the same operations: a replica stuck resending them (O1).");

    private static readonly ConcurrentDictionary<string, int> Failures = new(StringComparer.Ordinal);

    /// <summary>A short, irreversible key for a push request, or <see langword="null"/> for an empty one.</summary>
    public static string? KeyOf<TDocument>(BsyncPushRequest<TDocument> request)
        where TDocument : class, IBsyncEntity =>
        request.Operations is [{ OperationId: { } first }, ..]
            ? Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{request.Operations.Count}:{first}")))[..16]
            : null;

    public static void Failed(BsyncEndpoints.Site site, string? key)
    {
        if (key is null)
        {
            return;
        }

        if (Failures.Count >= Capacity)
        {
            Failures.Clear(); // bounded: a burst of distinct failing requests only restarts the counts
        }

        var count = Failures.AddOrUpdate(key, 1, static (_, previous) => previous + 1);
        if (count < 2)
        {
            return;
        }

        Repeated.Add(1, new KeyValuePair<string, object?>("bsync.collection", site.Collection));
        if (count == 3 || count % 10 == 0)
        {
            BsyncServerLog.RepeatedlyUnavailable(site.Logger, site.Collection, key, count);
        }
    }

    public static void Succeeded(string? key)
    {
        if (key is not null)
        {
            Failures.TryRemove(key, out _);
        }
    }

    /// <summary>For tests: how many times the request with <paramref name="key"/> failed in a row.</summary>
    internal static int CountOf(string key) => Failures.TryGetValue(key, out var count) ? count : 0;
}
