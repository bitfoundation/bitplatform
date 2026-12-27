using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Bit.Bsync;

/// <summary>
/// Runs work once, in a transaction somebody else began and will retry. EF Core refuses a context with a retrying strategy
/// (<c>EnableRetryOnFailure</c>) in such a transaction, unless its work already runs inside a strategy: this one.
/// </summary>
internal sealed class BsyncEnlistedExecutionStrategy(DbContext context) : ExecutionStrategy(context, maxRetryCount: 0, maxRetryDelay: TimeSpan.Zero)
{
    /// <inheritdoc />
    protected override bool ShouldRetryOn(Exception exception) => false;
}
