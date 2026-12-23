namespace Bit.Bsync;

/// <summary>
/// A conditional save or conflict resolution was refused because the document changed since the caller read it
/// (<c>BsyncEngine.WriteAsync(document, expected)</c>, <c>BsyncEngine.ResolveConflictAsync(id, resolved, expectedServer)</c>).
/// Nothing was stored or queued: read the document (or the conflict) again and apply the edit or decision to it.
/// </summary>
public sealed class BsyncStaleWriteException : InvalidOperationException
{
    /// <summary>Creates the exception.</summary>
    /// <param name="documentId">The id of the document that changed.</param>
    /// <param name="expected">
    /// The revision the caller expected, or <see langword="null"/> when it expected no document (a create-only save,
    /// <see cref="BsyncHlcTimestamp.MinValue"/> passed as the expected revision).
    /// </param>
    /// <param name="actual">The revision found, or <see langword="null"/> when there was none.</param>
    public BsyncStaleWriteException(string documentId, BsyncHlcTimestamp? expected, BsyncHlcTimestamp? actual)
        : base($"The document '{documentId}' changed since it was read (expected revision {Describe(expected)}, found {Describe(actual)}); nothing was written. Read it again and apply the change to it.")
    {
        DocumentId = documentId;
        Expected = expected;
        Actual = actual;
    }

    /// <summary>The id of the document that changed.</summary>
    public string DocumentId { get; }

    /// <summary>
    /// The revision (origin timestamp) the caller expected, or <see langword="null"/> when it expected no document (a
    /// create-only save).
    /// </summary>
    public BsyncHlcTimestamp? Expected { get; }

    /// <summary>The revision (origin timestamp) found, or <see langword="null"/> when there was none.</summary>
    public BsyncHlcTimestamp? Actual { get; }

    private static string Describe(BsyncHlcTimestamp? timestamp) => timestamp is { } value ? value.Encode() : "none";
}
