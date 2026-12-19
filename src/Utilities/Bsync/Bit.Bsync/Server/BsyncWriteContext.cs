using System.Data.Common;

namespace Bit.Bsync;

/// <summary>One write offered to an <see cref="IBsyncWriteHandler{TDocument}"/>.</summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncWriteContext<TDocument>
    where TDocument : class, IBsyncEntity
{
    /// <summary>Creates the context.</summary>
    public BsyncWriteContext(BsyncCallContext caller, BsyncPushOperation<TDocument> operation, BsyncStoredDocument<TDocument>? current, DbConnection? connection, DbTransaction? transaction)
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(operation);
        Caller = caller;
        Operation = operation;
        Current = current;
        Connection = connection;
        Transaction = transaction;
    }

    /// <summary>Who is writing, in which scope. Use it, never identities inside the document.</summary>
    public BsyncCallContext Caller { get; }

    /// <summary>The operation: its id, the submitted document and the base version.</summary>
    public BsyncPushOperation<TDocument> Operation { get; }

    /// <summary>The submitted document (a copy; the handler may change and return it).</summary>
    public TDocument Submitted => Operation.Document;

    /// <summary>The version the replica based its write on, or <see langword="null"/> for a new document.</summary>
    public long? BaseVersion => Operation.BaseVersion;

    /// <summary>The currently stored document and version, if any (tombstones included).</summary>
    public BsyncStoredDocument<TDocument>? Current { get; }

    /// <summary>The authority's open connection, or <see langword="null"/> for an authority without a database.</summary>
    public DbConnection? Connection { get; }

    /// <summary>The authority's transaction (enlist every command in it), or <see langword="null"/> without a database.</summary>
    public DbTransaction? Transaction { get; }
}
