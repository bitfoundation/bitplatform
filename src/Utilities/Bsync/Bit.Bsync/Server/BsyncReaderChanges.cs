
namespace Bit.Bsync;

/// <summary>The A5 reader-change check, shared by every authority so they decide the same way.</summary>
internal static class BsyncReaderChanges
{
    /// <summary>
    /// Computes the readers the submitted document would grant and, when they differ from <paramref name="previous"/>,
    /// asks <paramref name="canChange"/>. Returns <see langword="null"/> to continue, or the operation's rejection:
    /// <c>forbidden</c> when the hook refuses, <c>server-error</c> when the <c>Readers</c> callback or the hook throws (A3).
    /// Deletes keep the previous readers, so they are not checked. <paramref name="isDeterministic"/> is the authority's
    /// check whether such a failure is lasting; any other one propagates and is retried.
    /// </summary>
    public static BsyncPushOutcome<TDocument>? Check<TDocument>(
        BsyncCallContext context,
        BsyncPushOperation<TDocument> operation,
        TDocument? current,
        IEnumerable<string>? previous,
        Func<TDocument, IEnumerable<string>>? readers,
        Func<BsyncCallContext, BsyncReaderChange<TDocument>, bool>? canChange,
        Func<Exception, bool> isDeterministic)
        where TDocument : class, IBsyncEntity
    {
        if (readers is null || operation.Document.Deleted)
        {
            return null;
        }

        try
        {
            var proposed = readers(operation.Document).Where(BsyncIds.IsValid).ToHashSet(StringComparer.Ordinal);
            if (canChange is null)
            {
                return null;
            }

            var before = (previous ?? []).Where(BsyncIds.IsValid).ToHashSet(StringComparer.Ordinal);
            return proposed.SetEquals(before) || canChange(context, new BsyncReaderChange<TDocument>(operation, current, before, proposed))
                ? null
                : BsyncPushOutcome<TDocument>.Rejected(operation.OperationId, BsyncPushErrorCodes.Forbidden);
        }
        catch (Exception failure) when (isDeterministic(failure))
        {
            return BsyncOperationFailures.Reject<TDocument>(operation.OperationId, BsyncPushErrorCodes.ServerError, failure);
        }
    }
}
