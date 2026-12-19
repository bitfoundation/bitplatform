using System.Collections.ObjectModel;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.Bsync;

/// <summary>
/// An immutable action request to embed in an ordinary replicated document. Save once with a stable command ID;
/// persistence and delivery remain the replica's responsibility. This type neither executes nor deduplicates effects.
/// </summary>
public sealed class BsyncIntentRequest
{
    /// <summary>Constructs a bounded request, taking a defensive copy of prerequisite identities and validating JSON.</summary>
    [JsonConstructor]
    public BsyncIntentRequest(string commandId, string kind, int schemaVersion, string targetId, string? expectedRevision,
        string payloadJson, IReadOnlyList<string>? prerequisites = null)
    {
        ValidateIdentity(commandId, nameof(commandId));
        ValidateKind(kind);
        ArgumentOutOfRangeException.ThrowIfLessThan(schemaVersion, 1);
        ValidateIdentity(targetId, nameof(targetId));
        if (expectedRevision is not null) ValidateIdentity(expectedRevision, nameof(expectedRevision));
        ArgumentNullException.ThrowIfNull(payloadJson);
        if (Encoding.UTF8.GetByteCount(payloadJson) > 65536) throw new ArgumentException("Intent payload exceeds 64 KiB.", nameof(payloadJson));
        using var parsed = JsonDocument.Parse(payloadJson, new() { MaxDepth = 32 });
        if (parsed.RootElement.ValueKind != JsonValueKind.Object) throw new ArgumentException("Intent payload must be a JSON object.", nameof(payloadJson));
        if (prerequisites?.Count > 64) throw new ArgumentException("At most 64 prerequisite references are supported.", nameof(prerequisites));
        var copied = prerequisites?.ToArray() ?? [];
        foreach (var prerequisite in copied) ValidateIdentity(prerequisite, nameof(prerequisites));
        if (copied.Distinct(StringComparer.Ordinal).Count() != copied.Length)
            throw new ArgumentException("Prerequisite references must be distinct.", nameof(prerequisites));
        CommandId = commandId; Kind = kind; SchemaVersion = schemaVersion; TargetId = targetId;
        ExpectedRevision = expectedRevision; PayloadJson = payloadJson; Prerequisites = new ReadOnlyCollection<string>(copied);
    }

    /// <summary>Stable, application-generated identity; never reuse for a different action.</summary>
    public string CommandId { get; }
    /// <summary>Explicit registered action kind, not a CLR type name.</summary>
    public string Kind { get; }
    /// <summary>Payload contract version, independent of protocol or store schema versions.</summary>
    public int SchemaVersion { get; }
    /// <summary>Application target identity. It does not grant access.</summary>
    public string TargetId { get; }
    /// <summary>Revision seen by the caller, or null for an explicitly unconditional request.</summary>
    public string? ExpectedRevision { get; }
    /// <summary>Immutable JSON object snapshot, limited to 64 KiB UTF-8 and depth 32.</summary>
    public string PayloadJson { get; }
    /// <summary>Application-defined dependency references; they do not imply atomicity or authorization.</summary>
    public IReadOnlyList<string> Prerequisites { get; }

    internal static void ValidateIdentity(string value, string parameter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameter);
        if (value.Length > 256 || value.Any(char.IsControl)) throw new ArgumentException("Identity must be at most 256 characters without controls.", parameter);
        // Reject unpaired surrogates rather than allowing different identities to collapse during UTF-8 encoding.
        _ = new UTF8Encoding(false, true).GetByteCount(value);
    }

    internal static void ValidateKind(string kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        if (kind.Length > 64 || kind.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '.' and not '-' and not '_'))
            throw new ArgumentException("Kind must contain at most 64 ASCII letters, digits, dots, dashes or underscores.", nameof(kind));
    }
}
