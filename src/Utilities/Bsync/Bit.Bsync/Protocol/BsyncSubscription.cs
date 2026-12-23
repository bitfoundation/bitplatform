using System.Text.Json.Serialization;

namespace Bit.Bsync;

/// <summary>
/// A replica's subscription to a server-defined sync rule (C1, feature <see cref="BsyncFeatures.Rules"/>): the rule's name
/// and, for parameterized rules, the parameter (for example a project id). Rules whose parameter comes from the caller's
/// claims take no parameter. The server authorizes every subscription; a replica sees the documents of its subscriptions.
/// </summary>
/// <param name="Rule">The rule name.</param>
/// <param name="Parameter">The parameter, or <see langword="null"/> for a rule bound to the caller.</param>
public sealed record BsyncSubscription(
    [property: JsonPropertyName("rule"), JsonRequired] string Rule,
    [property: JsonPropertyName("parameter")] string? Parameter = null);
