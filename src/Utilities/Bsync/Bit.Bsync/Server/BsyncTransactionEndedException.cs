namespace Bit.Bsync;

/// <summary>
/// A write handler's work ended the push's transaction, so it cannot be undone alone: the push runs again in a new
/// transaction, without calling the handler for this operation (<see cref="BsyncOperationFailures.PushAsync"/>).
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
/// <param name="operationId">The operation the handler was called for.</param>
/// <param name="failure">What the handler threw, or what it did wrong.</param>
/// <param name="decision">What the handler decided when it did not throw; <see langword="null"/> rejects the operation.</param>
internal sealed class BsyncTransactionEndedException<TDocument>(string operationId, Exception failure, BsyncWriteDecision<TDocument>? decision)
    : Exception("The write handler's work ended the push's transaction.")
    where TDocument : class, IBsyncEntity
{
    public string OperationId { get; } = operationId;

    // Not the inner exception: whether that one is transient must not decide about this one.
    public Exception Failure { get; } = failure;

    public BsyncWriteDecision<TDocument>? Decision { get; } = decision;
}
