using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Bit.Bsync.Tests.TestSupport;

/// <summary>Fails every insert of a context with <see cref="Error"/>, while there is one.</summary>
public sealed class FailingInsert(Exception? error) : DbCommandInterceptor
{
    public Exception? Error { get; set; } = error;

    /// <summary>How many inserts to fail before the rest pass.</summary>
    public int Remaining { get; set; } = int.MaxValue;

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Fail(command);
        return new(result);
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Fail(command);
        return new(result);
    }

    private void Fail(DbCommand command)
    {
        if (Error is { } error && Remaining > 0 && command.CommandText.Contains("INSERT INTO", StringComparison.Ordinal))
        {
            Remaining--;
            throw error;
        }
    }
}
