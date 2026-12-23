using System.Text;
using System.Text.Json;

namespace Bit.Bsync;

/// <summary>
/// The client side of feature <see cref="BsyncFeatures.HintSubscriptions"/> (C1, protocol §8): the subscriptions a replica
/// names on its hint streams, written as the JSON a pull's <c>subscription</c> and <c>also</c> carry.
/// </summary>
internal static class BsyncHintSubscriptionQuery
{
    /// <summary>The query parameter of the hint routes.</summary>
    public const string Parameter = "subscriptions";

    /// <summary>The most subscriptions a hint request's query names in all (protocol §8); servers refuse more with <c>400</c>.</summary>
    public const int MaxSubscriptions = 64;

    /// <summary>
    /// The longest percent-encoded query value the client sends (protocol §8), inside the 8 KiB request lines servers and
    /// proxies commonly accept, with room for the method, path and other parameters.
    /// </summary>
    public const int MaxEncodedLength = 6144;

    /// <summary>
    /// <paramref name="subscriptions"/> as the value of a per-collection hint route's query, or <see langword="null"/> when they
    /// exceed <see cref="MaxSubscriptions"/> or <see cref="MaxEncodedLength"/>: the stream then names none (as before the
    /// feature), rather than sending a request the server or a proxy would refuse, which would stop the hints.
    /// </summary>
    public static string? Query(IEnumerable<BsyncSubscription> subscriptions)
    {
        var distinct = subscriptions.Distinct().ToList();
        return Bounded(Write(distinct), distinct.Count);
    }

    /// <summary>The subscriptions of several collections as the value of the multiplexed hint route's query, within the same limits.</summary>
    public static string? PerCollectionQuery(IReadOnlyList<KeyValuePair<string, IReadOnlyList<BsyncSubscription>>> collections) =>
        Bounded(WritePerCollection(collections), collections.Sum(c => c.Value.Distinct().Count()));

    private static string? Bounded(string value, int count) =>
        count <= MaxSubscriptions && Uri.EscapeDataString(value).Length <= MaxEncodedLength ? value : null;

    /// <summary>The subscriptions a pull says the replica holds: <c>also</c>, and <c>subscription</c> unless it is being left.</summary>
    public static IEnumerable<BsyncSubscription> HeldBy(BsyncPullRequest request)
    {
        if (request.Subscription is { } subscription && !request.Leaving)
        {
            yield return subscription;
        }

        foreach (var other in request.Also ?? [])
        {
            if (other is not null)
            {
                yield return other;
            }
        }
    }

    /// <summary>
    /// <paramref name="subscriptions"/> as a JSON array, distinct and in ordinal order so equal sets compare equal. The writer
    /// escapes every character outside ASCII, so the value is safe in a URL once escaped.
    /// </summary>
    public static string Write(IEnumerable<BsyncSubscription> subscriptions)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            WriteArray(writer, subscriptions);
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    /// <summary>The subscriptions of several collections as a JSON object of arrays (the multiplexed hint stream).</summary>
    public static string WritePerCollection(IEnumerable<KeyValuePair<string, IReadOnlyList<BsyncSubscription>>> collections)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            foreach (var (collection, subscriptions) in collections)
            {
                writer.WritePropertyName(collection);
                WriteArray(writer, subscriptions);
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static void WriteArray(Utf8JsonWriter writer, IEnumerable<BsyncSubscription> subscriptions)
    {
        writer.WriteStartArray();
        foreach (var subscription in subscriptions.Distinct().OrderBy(s => s.Rule, StringComparer.Ordinal).ThenBy(s => s.Parameter, StringComparer.Ordinal))
        {
            writer.WriteStartObject();
            writer.WriteString("rule", subscription.Rule);
            if (subscription.Parameter is { } parameter)
            {
                writer.WriteString("parameter", parameter);
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }
}
