using System.Security.Cryptography;
using System.Text;

namespace Bit.Bsync;

/// <summary>
/// Declarative partial replication (C1; ADR-049): named, server-defined rules that put each document into membership
/// buckets when it is written, and that replicas subscribe to on demand. A rule either takes a parameter from the replica,
/// which the server authorizes (<c>Add("project", t =&gt; t.ProjectId, (caller, projectId) =&gt; caller.IsMemberOf(projectId))</c>),
/// or takes it from the caller's claims (<c>AddForCaller("my-tasks", t =&gt; t.AssigneeId, caller =&gt; caller.UserId)</c>).
/// Set it as the authority's <c>Rules</c> instead of <c>Readers</c> and <c>PrincipalKey</c>: buckets are access rows
/// (ADR-015), so pages stay full, documents that leave a bucket become removals, and a document stays on a replica while
/// any of its subscriptions holds it.
/// </summary>
/// <remarks>
/// Writes and direct reads are allowed when the caller may hold at least one bucket of the stored document; a write that
/// moves a document into buckets the caller may not hold is a reader change (A5, <c>CanChangeReaders</c>).
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncRules<TDocument>
    where TDocument : class, IBsyncEntity
{
    private readonly Dictionary<string, Rule> _rules = new(StringComparer.Ordinal);

    /// <summary>The rule names.</summary>
    public IReadOnlyCollection<string> Names => _rules.Keys;

    /// <summary>
    /// Adds a rule whose parameter the replica supplies: a document belongs to the bucket of each value of
    /// <paramref name="values"/>, and a caller may subscribe to the bucket of parameter <c>p</c> when
    /// <paramref name="authorize"/> allows it.
    /// </summary>
    public BsyncRules<TDocument> Add(string name, Func<TDocument, IEnumerable<string?>> values, Func<BsyncCallContext, string, bool> authorize)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(authorize);
        return Register(new Rule(Validate(name), values, authorize, null));
    }

    /// <summary>A rule with one value per document; see <see cref="Add(string, Func{TDocument, IEnumerable{string}}, Func{BsyncCallContext, string, bool})"/>.</summary>
    public BsyncRules<TDocument> Add(string name, Func<TDocument, string?> value, Func<BsyncCallContext, string, bool> authorize)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Add(name, document => [value(document)], authorize);
    }

    /// <summary>
    /// Adds a rule bound to the caller: a document belongs to the bucket of each value of <paramref name="values"/>, and a
    /// subscription without a parameter reads the bucket of <paramref name="parameterOf"/>(caller), for example the
    /// caller's user id from a claim. A caller for whom it returns <see langword="null"/> holds no bucket of this rule.
    /// </summary>
    public BsyncRules<TDocument> AddForCaller(string name, Func<TDocument, IEnumerable<string?>> values, Func<BsyncCallContext, string?> parameterOf)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(parameterOf);
        return Register(new Rule(Validate(name), values, null, parameterOf));
    }

    /// <summary>A caller-bound rule with one value per document.</summary>
    public BsyncRules<TDocument> AddForCaller(string name, Func<TDocument, string?> value, Func<BsyncCallContext, string?> parameterOf)
    {
        ArgumentNullException.ThrowIfNull(value);
        return AddForCaller(name, document => [value(document)], parameterOf);
    }

    /// <summary>The bucket keys of <paramref name="document"/>: the authority's readers.</summary>
    public IEnumerable<string> BucketsOf(TDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        foreach (var rule in _rules.Values)
        {
            foreach (var value in rule.Values(document))
            {
                if (value is not null)
                {
                    yield return Key(rule.Name, value);
                }
            }
        }
    }

    /// <summary>The bucket of <paramref name="subscription"/> for <paramref name="caller"/>, or null when the caller may not hold it.</summary>
    public string? Resolve(BsyncCallContext caller, BsyncSubscription subscription)
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(subscription);
        if (!_rules.TryGetValue(subscription.Rule, out var rule))
        {
            return null;
        }

        if (rule.ParameterOf is { } parameterOf)
        {
            // Bound to the caller: a parameter, if sent, must be the caller's own.
            var own = parameterOf(caller);
            return own is null || (subscription.Parameter is { } sent && sent != own) ? null : Key(rule.Name, own);
        }

        return subscription.Parameter is { } parameter && rule.Authorize!(caller, parameter) ? Key(rule.Name, parameter) : null;
    }

    /// <summary>Whether <paramref name="caller"/> may hold at least one of <paramref name="buckets"/> (writes and direct reads).</summary>
    public bool Admits(BsyncCallContext caller, IEnumerable<string>? buckets)
    {
        ArgumentNullException.ThrowIfNull(caller);
        if (buckets is null)
        {
            return false;
        }

        var resolved = new Dictionary<(string Rule, string Value), bool>();
        foreach (var bucket in buckets)
        {
            foreach (var rule in _rules.Values)
            {
                // Keys are derived from the value, so try each rule's own candidates: the caller's value or the stored one.
                if (rule.ParameterOf is { } parameterOf)
                {
                    if (parameterOf(caller) is { } own && Key(rule.Name, own) == bucket)
                    {
                        return true;
                    }
                }
                else if (Parse(rule.Name, bucket) is { } value
                    && (resolved.TryGetValue((rule.Name, value), out var allowed) ? allowed : resolved[(rule.Name, value)] = rule.Authorize!(caller, value)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>A rule's bucket key for a value (readable when short, hashed otherwise).</summary>
    internal static string Key(string rule, string value)
    {
        // Values too long for an id, or with control characters, are hashed; such buckets replicate, but writes need
        // another bucket the caller holds (the value cannot be recovered to authorize).
        var plain = rule + ":" + value;
        return BsyncIds.IsValid(plain)
            ? plain
            : rule + "\u2063" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..32];
    }

    /// <summary>The value of a readable bucket key of <paramref name="rule"/>, or null.</summary>
    private static string? Parse(string rule, string bucket) =>
        bucket.Length > rule.Length + 1 && bucket.StartsWith(rule, StringComparison.Ordinal) && bucket[rule.Length] == ':'
            ? bucket[(rule.Length + 1)..]
            : null;

    private BsyncRules<TDocument> Register(Rule rule)
    {
        if (!_rules.TryAdd(rule.Name, rule))
        {
            throw new ArgumentException($"A rule named '{rule.Name}' already exists.", nameof(rule));
        }

        return this;
    }

    private static string Validate(string name)
    {
        if (!BsyncIds.IsValid(name) || name.Length > 64 || name.Contains(':', StringComparison.Ordinal) || name.Contains('\u2063', StringComparison.Ordinal))
        {
            throw new ArgumentException("A rule name is a valid id of at most 64 characters without ':'.", nameof(name));
        }

        return name;
    }

    /// <summary>
    /// The buckets a hint stream that names <paramref name="subscriptions"/> listens for (C1, feature
    /// <see cref="BsyncFeatures.HintSubscriptions"/>): those <paramref name="caller"/> may hold. Subscriptions it may not hold
    /// are ignored, as in a pull's <see cref="BsyncPullRequest.Also"/>, and so is one whose authorization fails, so a stream
    /// never listens for a bucket the caller was not admitted to.
    /// </summary>
    internal HashSet<string> ResolveHints(BsyncCallContext caller, IEnumerable<BsyncSubscription?> subscriptions)
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(subscriptions);
        var buckets = new HashSet<string>(StringComparer.Ordinal);
        var seen = new HashSet<BsyncSubscription>();
        foreach (var subscription in subscriptions)
        {
            // A subscription named twice is authorized once.
            if (subscription is null || !seen.Add(subscription))
            {
                continue;
            }

            try
            {
                if (Resolve(caller, subscription) is { } bucket)
                {
                    buckets.Add(bucket);
                }
            }
            catch (Exception error) when (error is not (OperationCanceledException or OutOfMemoryException))
            {
                // Fail closed: a stream does not listen for a bucket whose authorization could not be decided.
            }
        }

        return buckets;
    }

    /// <summary>
    /// The most distinct subscriptions a pull's <see cref="BsyncPullRequest.Also"/> may name (C1, protocol §8): each is
    /// authorized for the caller at every pull, so the bound caps the application's authorization calls a request can cause.
    /// More is refused (<c>invalid-request</c>) rather than ignored, since a subscription left out would let a document it
    /// still holds be removed.
    /// </summary>
    internal const int MaxAlso = 256;

    /// <summary>Resolves a pull's subscriptions (C1): its bucket, the other buckets the caller holds, and whether it is leaving.</summary>
    /// <exception cref="BsyncProtocolException"><see cref="BsyncPullRequest.Also"/> names more than <see cref="MaxAlso"/> distinct subscriptions.</exception>
    internal (string? Bucket, HashSet<string> Others) ResolvePull(BsyncCallContext caller, BsyncPullRequest request)
    {
        if (request.Subscription is not { } subscription)
        {
            // Without a subscription the replica holds nothing: an empty page that advertises the rules feature.
            return (null, []);
        }

        // Checked before anything is authorized; a subscription named twice counts and is authorized once.
        var also = new HashSet<BsyncSubscription>();
        foreach (var other in request.Also ?? [])
        {
            if (other is not null && !other.Equals(subscription) && also.Add(other) && also.Count > MaxAlso)
            {
                throw new BsyncProtocolException($"A pull names at most {MaxAlso} other subscriptions.");
            }
        }

        var bucket = Resolve(caller, subscription)
            ?? throw new BsyncTransportException(BsyncErrorCodes.Forbidden, "The caller may not hold this subscription.", isTransient: false, statusCode: 403);
        var others = new HashSet<string>(StringComparer.Ordinal);
        foreach (var other in also)
        {
            // Unauthorized subscriptions are ignored: they must never keep a document the caller lost.
            if (Resolve(caller, other) is { } key && key != bucket)
            {
                others.Add(key);
            }
        }

        return (bucket, others);
    }

    /// <summary>
    /// A write must leave the document in a bucket the caller may hold (C1): a replica cannot create a document in, or move
    /// one into, only buckets it may not subscribe to. Deletes keep the previous buckets and are not checked.
    /// <paramref name="isDeterministic"/> is the authority's check whether a failing callback rejects the operation.
    /// </summary>
    internal BsyncPushOutcome<TDocument>? CheckWrite(BsyncCallContext caller, BsyncPushOperation<TDocument> operation, Func<Exception, bool> isDeterministic)
    {
        if (operation.Document.Deleted)
        {
            return null;
        }

        try
        {
            return Admits(caller, BucketsOf(operation.Document)) ? null : BsyncPushOutcome<TDocument>.Rejected(operation.OperationId, BsyncPushErrorCodes.Forbidden);
        }
        catch (Exception failure) when (isDeterministic(failure))
        {
            return BsyncOperationFailures.Reject<TDocument>(operation.OperationId, BsyncPushErrorCodes.ServerError, failure);
        }
    }

    private sealed record Rule(string Name, Func<TDocument, IEnumerable<string?>> Values, Func<BsyncCallContext, string, bool>? Authorize, Func<BsyncCallContext, string?>? ParameterOf);
}
