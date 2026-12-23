
namespace Bit.Bsync;

/// <summary>
/// Where a server keeps its feeds (D3). <c>UsePostgreSql</c> (Bit.Bsync.Server.PostgreSql), <c>UseSqlServer</c>
/// (Bit.Bsync.Server.SqlServer) and <see cref="BsyncServerBuilder.UseInMemory"/> provide one.
/// </summary>
public interface IBsyncServerStorage
{
    /// <summary>Creates (and, for a database, migrates) the authority of one collection, applying its hooks.</summary>
    Task<IBsyncAuthority<TDocument>> CreateAuthorityAsync<TDocument>(IServiceProvider services, BsyncServerCollection<TDocument> collection, CancellationToken cancellationToken)
        where TDocument : class, IBsyncEntity;
}
