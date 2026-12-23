using System.Text.Json.Serialization;

namespace Bit.Bsync;

/// <summary>
/// One immutable write operation sent from a replica to the server. Retrying the same logical write
/// reuses the same <see cref="OperationId"/> and the same payload, which lets the server return the
/// original outcome instead of applying the write twice.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
/// <param name="OperationId">
/// Globally unique id of the logical write. Reusing an id with a different payload is an error.
/// </param>
/// <param name="DocumentId">The id of the document being written; equal to the document's own id.</param>
/// <param name="BaseVersion">
/// The server version the write was based on, or <see langword="null"/> if the replica believes the
/// document is new. The server accepts the write only if this still equals its current version.
/// </param>
/// <param name="Document">The full new state (or tombstone) of the document.</param>
public sealed record BsyncPushOperation<TDocument>(
    [property: JsonPropertyName("operationId"), JsonRequired] string OperationId,
    [property: JsonPropertyName("documentId"), JsonRequired] string DocumentId,
    [property: JsonPropertyName("baseVersion"), JsonRequired, JsonIgnore(Condition = JsonIgnoreCondition.Never), JsonConverter(typeof(BsyncWireNullableInt64JsonConverter))] long? BaseVersion,
    [property: JsonPropertyName("document"), JsonRequired] TDocument Document)
    where TDocument : class, IBsyncEntity
{
    /// <summary>
    /// A dependency group id (protocol §4.1). All operations of a group are in the same request and are applied together
    /// or not at all. Send only to servers that advertise <see cref="BsyncFeatures.Groups"/>.
    /// </summary>
    [JsonPropertyName("group")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Group { get; init; }

    /// <summary>How many operations of <see cref="Group"/> the request carries (the server verifies it).</summary>
    [JsonPropertyName("groupSize")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int GroupSize { get; init; }

    /// <summary>
    /// The canonical JSON (protocol §4.2) of <see cref="Document"/> exactly as the server received it, set by the HTTP
    /// endpoints (or by a custom endpoint through <see cref="BsyncOperationFingerprint.WithReceivedDocuments"/>);
    /// <see langword="null"/> for an operation that did not come over the wire. Operation fingerprints hash it
    /// (<see cref="BsyncOperationFingerprint.Compute{TDocument}(BsyncPushOperation{TDocument}, System.Text.Json.Serialization.Metadata.JsonTypeInfo{TDocument})"/>), so a change of the server's document type or serializer does not
    /// change the fingerprint of a resend. Never serialized. Record equality compares it as <see cref="ReadOnlyMemory{T}"/>
    /// does: by the memory it refers to, not by its bytes, so two operations read from separate requests are not equal even
    /// when they carry the same JSON.
    /// </summary>
    [JsonIgnore]
    public ReadOnlyMemory<byte>? ReceivedDocument { get; internal init; }
}
