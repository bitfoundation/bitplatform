using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Bit.Bsync;

/// <summary>
/// Explicit registration of one kind/version and source-generated payload metadata. Dispatch on known registrations;
/// never resolve incoming kind strings into CLR types. Keep older registrations while their commands remain replayable.
/// </summary>
public sealed class BsyncIntentDefinition<TPayload> where TPayload : class
{
    private readonly JsonTypeInfo<TPayload> _payloadType;
    /// <summary>Registers one payload version. Supply metadata from a source-generated JsonSerializerContext.</summary>
    public BsyncIntentDefinition(string kind, int schemaVersion, JsonTypeInfo<TPayload> payloadType)
    {
        BsyncIntentRequest.ValidateKind(kind);
        ArgumentOutOfRangeException.ThrowIfLessThan(schemaVersion, 1);
        _payloadType = payloadType ?? throw new ArgumentNullException(nameof(payloadType));
        Kind = kind; SchemaVersion = schemaVersion;
    }
    /// <summary>Registered kind.</summary>
    public string Kind { get; }
    /// <summary>Registered payload version.</summary>
    public int SchemaVersion { get; }
    /// <summary>Snapshots mutable payloads immediately. Subsequent payload mutations cannot change this request.</summary>
    public BsyncIntentRequest Create(string commandId, string targetId, string? expectedRevision, TPayload payload, IReadOnlyList<string>? prerequisites = null)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return new(commandId, Kind, SchemaVersion, targetId, expectedRevision, JsonSerializer.Serialize(payload, _payloadType), prerequisites);
    }
    /// <summary>Checks both kind and version; unknown registrations must be rejected without execution.</summary>
    public bool Matches(BsyncIntentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Kind == Kind && request.SchemaVersion == SchemaVersion;
    }
    /// <summary>Decodes only this registration. Domain permissions, prerequisites and preconditions must still be revalidated.</summary>
    public TPayload ReadPayload(BsyncIntentRequest request)
    {
        if (!Matches(request)) throw new InvalidOperationException("Unknown intent kind or schema version for this registration.");
        return JsonSerializer.Deserialize(request.PayloadJson, _payloadType) ?? throw new JsonException("Intent payload cannot be null.");
    }
}
