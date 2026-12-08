using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;

namespace Bit.Bsync;

/// <summary>Builder support for EF Core collections (D9).</summary>
public static class BsyncEntityFrameworkCollectionExtensions
{
    /// <summary>
    /// Applies the collection's replicated writes to an EF entity set (<see cref="BsyncEntityFrameworkWriteHandler{TDocument, TEntity, TContext}"/>):
    /// <c>AddCollection&lt;Order&gt;("orders", json, configure: c =&gt; c.WithEntityFramework(connection =&gt; new AppDb(…), orders))</c>.
    /// </summary>
    public static BsyncServerCollection<TDocument> WithEntityFramework<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TDocument,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TEntity,
        TContext>(this BsyncServerCollection<TDocument> collection, Func<DbConnection, TContext> createContext, BsyncEntitySet<TDocument, TEntity> set)
        where TDocument : class, IBsyncEntity, new()
        where TEntity : class, new()
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(collection);
        return collection with { WriteHandler = new BsyncEntityFrameworkWriteHandler<TDocument, TEntity, TContext>(createContext, set) };
    }
}
