namespace Bit.Bsync;

/// <summary>A conditional transformation of one record, applied by <see cref="IBsyncLocalStore{TDocument}.UpdateAsync"/>.</summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
/// <param name="Id">The record id. The returned record's <c>Current.Id</c> must equal it.</param>
/// <param name="Transform">Maps the committed state to the new state, or to <see langword="null"/> for no change.</param>
public sealed record BsyncRecordUpdate<TDocument>(string Id, Func<BsyncRecord<TDocument>?, BsyncRecord<TDocument>?> Transform)
    where TDocument : class, IBsyncEntity
{
    /// <summary>
    /// Set by the engine for transforms that never change the record or documents they receive: a store may pass its own
    /// record instead of a copy, as the in-memory store does (D9).
    /// </summary>
    public bool Pure { get; internal init; }

    /// <summary>
    /// Set by the engine when it does not read the resulting record: a store may then return none and skip materializing
    /// it, as the built-in stores do (D9, P10, P13).
    /// </summary>
    public bool ResultUnused { get; internal init; }

    /// <summary>
    /// Set by the engine when the documents its transform adds are referenced nowhere else (a server's answer): a store
    /// that keeps documents in memory may keep them instead of copying them, as the in-memory store does (D9).
    /// </summary>
    public bool Adopt { get; internal init; }
}
