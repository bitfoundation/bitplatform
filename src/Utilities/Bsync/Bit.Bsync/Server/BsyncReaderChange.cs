
namespace Bit.Bsync;

/// <summary>
/// A pushed write that would change who may read a document (A5), passed to an authority's <c>CanChangeReaders</c> hook
/// when read membership (ADR-015) is configured.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
/// <param name="Operation">The operation as submitted.</param>
/// <param name="Current">The stored document, or <see langword="null"/> when the write creates it.</param>
/// <param name="Previous">The principals that may read the document before the write; empty for a new document.</param>
/// <param name="Proposed">The principals the submitted document would grant read access to.</param>
public sealed record BsyncReaderChange<TDocument>(
    BsyncPushOperation<TDocument> Operation,
    TDocument? Current,
    IReadOnlySet<string> Previous,
    IReadOnlySet<string> Proposed)
    where TDocument : class, IBsyncEntity
{
    /// <summary>Principals the write would grant read access to.</summary>
    public IEnumerable<string> Added => Proposed.Where(p => !Previous.Contains(p));

    /// <summary>Principals the write would take read access away from.</summary>
    public IEnumerable<string> Removed => Previous.Where(p => !Proposed.Contains(p));
}
