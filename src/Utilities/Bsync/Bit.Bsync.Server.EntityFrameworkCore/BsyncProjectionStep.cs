using System.Data.Common;

namespace Bit.Bsync;

/// <summary>Publishes one changed row of a <see cref="BsyncProjection"/> in the transaction that saves it.</summary>
internal abstract class BsyncProjectionStep
{
    /// <summary>Reads what only the database knows of the row as it was stored. Called in the transaction, before saving.</summary>
    public abstract Task PrepareAsync(CancellationToken cancellationToken);

    /// <summary>Publishes the row. Called after saving, before the changes are accepted.</summary>
    public abstract Task PublishAsync(DbTransaction transaction, CancellationToken cancellationToken);
}
