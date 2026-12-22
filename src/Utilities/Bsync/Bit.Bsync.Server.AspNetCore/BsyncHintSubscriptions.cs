using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Bit.Bsync;

/// <summary>
/// The sync-rule subscriptions a hint or page stream names (C1, feature <see cref="BsyncFeatures.HintSubscriptions"/>, protocol
/// §8) and the principals the stream listens for. The server never trusts the list: each subscription is resolved for the
/// caller as a pull resolves it, and those the caller may not hold are ignored.
/// </summary>
internal static class BsyncHintSubscriptions
{
    /// <summary>The query parameter of the hint routes that names the subscriptions.</summary>
    public const string Parameter = "subscriptions";

    /// <summary>
    /// The most subscriptions a hint route's query names in all (protocol §8): each is resolved for the caller when the
    /// stream opens and again at its wakes, so the count bounds that work. More is <c>400 invalid-request</c>.
    /// </summary>
    public const int MaxSubscriptions = 64;

    /// <summary>The notifiers whose configuration warnings were logged, so each is logged once.</summary>
    private static readonly ConditionalWeakTable<IBsyncCommitNotifier, Warned> Warnings = new();

    /// <summary>
    /// The principals a stream of <paramref name="caller"/> listens for: the buckets of <paramref name="subscriptions"/> on an
    /// authority with sync rules, else the caller's <see cref="IBsyncCommitNotifier.HintPrincipal"/>; <see langword="null"/>
    /// wakes the stream on every commit of its scope (a stream that names no subscriptions, as older clients open them).
    /// With <see cref="BsyncEndpointOptions.RequireHintSubscriptions"/>, a stream of a collection with sync rules that names
    /// none listens as if it named an empty list. The first stream of each collection logs its configuration warnings.
    /// </summary>
    public static IReadOnlyCollection<string>? Listen(IBsyncCommitNotifier notifier, BsyncCallContext caller, IReadOnlyCollection<BsyncSubscription>? subscriptions, BsyncEndpointOptions options, ILogger logger, string collection)
    {
        if (subscriptions is null && options.RequireHintSubscriptions)
        {
            subscriptions = [];
        }

        var listening = Resolve(notifier, caller, subscriptions);
        Warn(notifier, caller, options, logger, collection);
        return listening;
    }

    private static IReadOnlyCollection<string>? Resolve(IBsyncCommitNotifier notifier, BsyncCallContext caller, IReadOnlyCollection<BsyncSubscription>? subscriptions) =>
        subscriptions is not null && notifier.HintPrincipals(caller, subscriptions) is { } buckets
            ? buckets
            : notifier.HintPrincipal(caller) is { } principal ? [principal] : null;

    /// <summary>
    /// Logs, once per authority, what makes its hint streams reveal write timing to a whole scope (P3, C1):
    /// <see cref="IBsyncCommitNotifier.HintsBypassReadFilter"/>, and sync rules while streams that name no subscriptions
    /// still wake on every commit (<see cref="BsyncEndpointOptions.RequireHintSubscriptions"/> off). Called when the hints are
    /// mapped (<paramref name="caller"/> null) and when a stream opens: an authority per scope
    /// (<see cref="BsyncScopedAuthority{TDocument}"/>) knows its configuration only once a scope's authority exists, and
    /// whether a collection has sync rules is asked for a caller.
    /// </summary>
    public static void Warn(IBsyncCommitNotifier notifier, BsyncCallContext? caller, BsyncEndpointOptions options, ILogger logger, string collection)
    {
        var warned = Warnings.GetOrCreateValue(notifier);
        try
        {
            if (Volatile.Read(ref warned.Bypass) == 0 && notifier.HintsBypassReadFilter && Interlocked.Exchange(ref warned.Bypass, 1) == 0)
            {
                // P3: CanRead cannot be applied per stream, so hints reveal write timing to the whole scope.
                BsyncServerLog.HintsBypassReadFilter(logger, collection);
            }

            // Asking with no subscriptions calls no application code; an authority without sync rules answers null.
            if (caller is not null && !options.RequireHintSubscriptions && Volatile.Read(ref warned.Rules) == 0
                && notifier.HintPrincipals(caller, []) is not null && Interlocked.Exchange(ref warned.Rules, 1) == 0)
            {
                BsyncServerLog.HintsWithoutSubscriptions(logger, collection);
            }
        }
        catch (Exception error) when (error is not (OperationCanceledException or OutOfMemoryException))
        {
            // A warning is never a reason to fail a stream.
        }
    }

    /// <summary>Which warnings an authority's hints logged.</summary>
    private sealed class Warned
    {
        public int Bypass;
        public int Rules;
    }

    /// <summary>
    /// Whether a stream opened with <paramref name="subscriptions"/> still listens for <paramref name="listening"/>: asked at
    /// every wake, so a caller who lost a bucket (or gained one it named) since the stream opened is cut off before anything
    /// is sent, and reconnects with what it holds now. A stream that named no subscriptions is not checked.
    /// </summary>
    public static bool Unchanged(IBsyncCommitNotifier notifier, BsyncCallContext caller, IReadOnlyCollection<BsyncSubscription>? subscriptions, IReadOnlyCollection<string>? listening)
    {
        if (subscriptions is null)
        {
            return true;
        }

        try
        {
            var now = Resolve(notifier, caller, subscriptions);
            return now is null || listening is null
                ? now is null && listening is null
                : now.Count == listening.Count && now.All(listening.Contains);
        }
        catch (Exception error) when (error is not (OperationCanceledException or OutOfMemoryException))
        {
            return false;
        }
    }

    /// <summary>The subscriptions of a JSON array (<c>[{ "rule": name, "parameter": value | null }, ...]</c>), or null when it is malformed.</summary>
    public static List<BsyncSubscription>? Read(JsonElement array)
    {
        if (array.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var subscriptions = new List<BsyncSubscription>();
        foreach (var item in array.EnumerateArray())
        {
            if (ReadOne(item) is not { } subscription)
            {
                return null;
            }

            subscriptions.Add(subscription);
        }

        return subscriptions;
    }

    /// <summary>One subscription (<c>{ "rule": name, "parameter": value | null }</c>), or null when it is malformed.</summary>
    private static BsyncSubscription? ReadOne(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object
            || !item.TryGetProperty("rule", out var rule) || rule.ValueKind != JsonValueKind.String || rule.GetString() is not { Length: > 0 } name)
        {
            return null;
        }

        string? parameter = null;
        if (item.TryGetProperty("parameter", out var value))
        {
            if (value.ValueKind == JsonValueKind.String)
            {
                parameter = value.GetString();
            }
            else if (value.ValueKind != JsonValueKind.Null)
            {
                return null;
            }
        }

        return new BsyncSubscription(name, parameter);
    }

    /// <summary>The problem of a query that is not such JSON.</summary>
    private const string Malformed = "The subscriptions of the hint request are malformed.";

    /// <summary>The problem of a query that names more than <see cref="MaxSubscriptions"/>.</summary>
    private static readonly string TooMany = $"The hint request names more than {MaxSubscriptions} subscriptions; name none instead.";

    /// <summary>
    /// The subscriptions of the per-collection hint route's query (<c>?subscriptions=[...]</c>): null when it names none,
    /// and a <paramref name="problem"/> (for <c>400 invalid-request</c>) when the value is not such an array or names more
    /// than <see cref="MaxSubscriptions"/>.
    /// </summary>
    public static List<BsyncSubscription>? FromQuery(string? value, out string? problem)
    {
        problem = null;
        if (value is null)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(value);
            var subscriptions = Read(document.RootElement);
            problem = subscriptions is null ? Malformed : subscriptions.Count > MaxSubscriptions ? TooMany : null;
            return problem is null ? subscriptions : null;
        }
        catch (JsonException)
        {
            problem = Malformed;
            return null;
        }
    }

    /// <summary>
    /// The subscriptions per collection of the multiplexed hint route's query (<c>?subscriptions={"name": [...], ...}</c>):
    /// null when it names none, and a <paramref name="problem"/> (for <c>400 invalid-request</c>) when the value is not such
    /// an object or names more than <see cref="MaxSubscriptions"/> in all.
    /// </summary>
    public static Dictionary<string, List<BsyncSubscription>>? PerCollectionFromQuery(string? value, out string? problem)
    {
        problem = null;
        if (value is null)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(value);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                problem = Malformed;
                return null;
            }

            var collections = new Dictionary<string, List<BsyncSubscription>>(StringComparer.Ordinal);
            var count = 0;
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (Read(property.Value) is not { } subscriptions || !collections.TryAdd(property.Name, subscriptions))
                {
                    problem = Malformed;
                    return null;
                }

                count += subscriptions.Count;
            }

            if (count > MaxSubscriptions)
            {
                problem = TooMany;
                return null;
            }

            return collections;
        }
        catch (JsonException)
        {
            problem = Malformed;
            return null;
        }
    }

    /// <summary>
    /// The distinct subscriptions a page stream's pull request holds (<c>subscription</c>, unless it is being left, and
    /// <c>also</c>), or null when the request is not well formed (the pull itself then answers it) or holds more than
    /// <paramref name="budget"/>: the stream then listens for that collection as for one that names none, as a client does
    /// when its subscriptions exceed what a hint request may name (each subscription is authorized again at every wake).
    /// </summary>
    public static List<BsyncSubscription>? FromPullRequest(JsonElement request, int budget = MaxSubscriptions)
    {
        var held = Held(request);
        return held is null || held.Count > budget ? null : held;
    }

    private static List<BsyncSubscription>? Held(JsonElement root)
    {
        try
        {
            var subscriptions = new List<BsyncSubscription>();
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (root.TryGetProperty("subscription", out var subscription) && subscription.ValueKind != JsonValueKind.Null
                && !(root.TryGetProperty("leaving", out var leaving) && leaving.ValueKind == JsonValueKind.True))
            {
                if (ReadOne(subscription) is not { } own)
                {
                    return null;
                }

                subscriptions.Add(own);
            }

            if (root.TryGetProperty("also", out var also) && also.ValueKind != JsonValueKind.Null)
            {
                if (Read(also) is not { } others)
                {
                    return null;
                }

                subscriptions.AddRange(others);
            }

            return [.. subscriptions.Distinct()];
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
