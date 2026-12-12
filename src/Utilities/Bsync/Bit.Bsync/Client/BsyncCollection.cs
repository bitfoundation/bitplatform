using System.Text.Json.Serialization.Metadata;

namespace Bit.Bsync;

/// <summary>A collection registered with <see cref="BitBsync.AddBitBsyncServices"/> (D2).</summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
/// <param name="Name">The collection name, used in endpoint paths, store names and leases.</param>
/// <param name="DocumentType">Source-generated JSON metadata for the document type.</param>
/// <param name="Indexes">The secondary indexes the replica maintains (ADR-018).</param>
public sealed record BsyncCollection<TDocument>(string Name, JsonTypeInfo<TDocument> DocumentType, IReadOnlyList<BsyncIndex<TDocument>> Indexes)
    where TDocument : class, IBsyncEntity;
