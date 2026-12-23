using System.Buffers;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Bit.Bsync;

/// <summary>
/// The request fingerprint a receipt stores to tell a resend of an operation from an operation id reused for another request
/// (protocol §4, step 2, and §4.2). It covers the document id, base version, group and group size, and the canonical JSON of
/// the document <em>as the authority received it</em>: the JSON the replica sent when the operation came over HTTP
/// (<see cref="BsyncPushOperation{TDocument}.ReceivedDocument"/>), otherwise the document serialized with the authority's
/// metadata. A resend after the server's document type or serializer changed therefore still matches its receipt.
/// </summary>
/// <remarks>
/// <para>The reference authorities and endpoints use it; an authority or endpoint of your own can too: an endpoint that
/// reads push requests itself calls <see cref="WithReceivedDocuments"/> with the request body, and an authority stores
/// <see cref="Compute{TDocument}(BsyncPushOperation{TDocument}, JsonTypeInfo{TDocument})"/> with each receipt and compares a resend's fingerprint with it.</para>
/// <para>The text is <c>2:</c> followed by the first 62 lower-case hex digits of a SHA-256 digest, 64 characters, so it
/// fits the receipt columns of every reference authority. Receipts stored before this format hold 64 upper-case hex digits
/// of a digest over the server's own serialization; the database authorities still compare those against the earlier
/// digest until they expire.</para>
/// </remarks>
public static class BsyncOperationFingerprint
{
    /// <summary>Starts every fingerprint of the current format (a version mark; earlier fingerprints are plain hex).</summary>
    internal const string Prefix = "2:";

    /// <summary>Whether <paramref name="stored"/> is a fingerprint of the current format.</summary>
    internal static bool IsCurrent(string stored) => stored.StartsWith(Prefix, StringComparison.Ordinal);

    /// <summary>
    /// The fingerprint of <paramref name="operation"/>: of its received document when it has one, otherwise of
    /// <paramref name="serialized"/>, the document's JSON as the authority serializes it with <paramref name="options"/>
    /// (which also set how deep it may nest).
    /// </summary>
    internal static string Compute<TDocument>(BsyncPushOperation<TDocument> operation, ReadOnlySpan<byte> serialized, JsonSerializerOptions? options)
        where TDocument : class, IBsyncEntity
    {
        if (operation.ReceivedDocument is { } received)
        {
            return Hash(operation, received.Span);
        }

        var buffer = ArrayPool<byte>.Shared.Rent(serialized.Length);
        try
        {
            serialized.CopyTo(buffer);
            return Hash(operation, BsyncCanonicalJson.ToArray(buffer.AsMemory(0, serialized.Length), BsyncCanonicalJson.DocumentOptions(options)));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>
    /// The fingerprint of <paramref name="operation"/> as the reference authorities compute it: over its
    /// <see cref="BsyncPushOperation{TDocument}.ReceivedDocument"/> when it came over HTTP, otherwise over its document
    /// serialized with <paramref name="documentType"/>.
    /// </summary>
    public static string Compute<TDocument>(BsyncPushOperation<TDocument> operation, JsonTypeInfo<TDocument> documentType)
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(documentType);
        if (operation.ReceivedDocument is { } received)
        {
            return Hash(operation, received.Span);
        }

        var buffer = BsyncScratchJson.Write(operation.Document, documentType);
        try
        {
            return Compute(operation, buffer.WrittenSpan, documentType.Options);
        }
        finally
        {
            BsyncScratchJson.Release(buffer);
        }
    }

    /// <summary>
    /// The fingerprint of <paramref name="operation"/> over <paramref name="text"/>, an application's own canonical text of
    /// the document (the in-memory server without JSON metadata), unless the operation has a received document.
    /// </summary>
    internal static string Compute<TDocument>(BsyncPushOperation<TDocument> operation, string text)
        where TDocument : class, IBsyncEntity =>
        operation.ReceivedDocument is { } received ? Hash(operation, received.Span) : Hash(operation, Encoding.UTF8.GetBytes(text));

    /// <summary>
    /// Returns <paramref name="request"/> with each operation's <see cref="BsyncPushOperation{TDocument}.ReceivedDocument"/> set
    /// to the canonical form of its <c>document</c> in <paramref name="root"/>, the request body as received (before any
    /// schema projection). Operations are matched by position; when the body does not have the expected shape the request is
    /// returned unchanged, and the authorities fall back to their own serialization.
    /// </summary>
    public static BsyncPushRequest<TDocument> WithReceivedDocuments<TDocument>(JsonElement root, BsyncPushRequest<TDocument> request)
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Operations is not { Count: > 0 } operations
            || root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("operations", out var elements)
            || elements.ValueKind != JsonValueKind.Array
            || elements.GetArrayLength() != operations.Count)
        {
            return request;
        }

        // One buffer for every operation of the request: each canonical form is copied out once written.
        var output = new ArrayBufferWriter<byte>(1024);
        var received = new BsyncPushOperation<TDocument>[operations.Count];
        var index = 0;
        foreach (var element in elements.EnumerateArray())
        {
            var operation = operations[index];
            if (operation is not null
                && element.ValueKind == JsonValueKind.Object
                && element.TryGetProperty("document", out var document)
                && document.ValueKind == JsonValueKind.Object)
            {
                output.ResetWrittenCount();
                BsyncCanonicalJson.Write(document, output);
                received[index++] = operation with { ReceivedDocument = output.WrittenSpan.ToArray() };
            }
            else
            {
                received[index++] = operation!;
            }
        }

        return request with { Operations = received };
    }

    private static string Hash<TDocument>(BsyncPushOperation<TDocument> operation, ReadOnlySpan<byte> canonical)
        where TDocument : class, IBsyncEntity
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes(string.Create(
            CultureInfo.InvariantCulture,
            $"{operation.DocumentId.Length}:{operation.DocumentId}|{operation.BaseVersion}|{operation.Group}|{operation.GroupSize}|")));
        hash.AppendData(canonical);
        Span<byte> digest = stackalloc byte[32];
        hash.GetHashAndReset(digest);
        return Prefix + Convert.ToHexStringLower(digest)[..62];
    }
}
