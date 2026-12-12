using Npgsql;

namespace Bit.Bsync;

/// <summary>PostgreSQL feeds for <see cref="BitBsyncServer.AddBitBsyncServerServices"/> (D3).</summary>
public static partial class BitBsyncServerPostgreSql
{
    /// <summary>
    /// Keeps every collection's feeds in the database of <paramref name="dataSource"/> (tables <c>bs_*</c>, created or
    /// migrated at startup). <paramref name="configure"/> may adjust each collection's options, for example limits. With
    /// <paramref name="createSchema"/> false the application's migrations create the tables from
    /// <see cref="GetSchemaScript"/> and the authorities only check the schema version.
    /// </summary>
    public static BsyncServerBuilder UsePostgreSql(
        this BsyncServerBuilder builder,
        NpgsqlDataSource dataSource,
        Func<object, object>? configure = null,
        bool createSchema = true)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(dataSource);
        return builder.UseStorage(new Storage(_ => dataSource, configure, createSchema));
    }

    /// <summary>As <see cref="UsePostgreSql(BsyncServerBuilder, NpgsqlDataSource, Func{object, object}?, bool)"/>, with the data source from the container.</summary>
    public static BsyncServerBuilder UsePostgreSql(this BsyncServerBuilder builder, Func<IServiceProvider, NpgsqlDataSource> dataSource, bool createSchema = true)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(dataSource);
        return builder.UseStorage(new Storage(dataSource, null, createSchema));
    }

    /// <summary>
    /// The SQL statements that create the authority's <c>bs_*</c> tables (<paramref name="fromVersion"/> 0) or upgrade
    /// them from an older schema version to the current one, for an application whose EF Core migrations own the schema:
    /// run each with <c>migrationBuilder.Sql(...)</c> and register the storage with <c>createSchema: false</c> (O2).
    /// </summary>
    public static IReadOnlyList<string> GetSchemaScript(int fromVersion = 0) => BsyncPostgreSqlSchema.Script(fromVersion);

    private sealed class Storage(Func<IServiceProvider, NpgsqlDataSource> dataSource, Func<object, object>? configure, bool createSchema) : IBsyncServerStorage
    {
        public async Task<IBsyncAuthority<TDocument>> CreateAuthorityAsync<TDocument>(IServiceProvider services, BsyncServerCollection<TDocument> collection, CancellationToken cancellationToken)
            where TDocument : class, IBsyncEntity
        {
            var options = new BsyncPostgreSqlSyncAuthorityOptions<TDocument>
            {
                DataSource = dataSource(services),
                DocumentType = collection.DocumentType,
                Collection = collection.Name,
                CanRead = collection.CanRead,
                CanWrite = collection.CanWrite,
                Validator = collection.Validator,
                ScopeFingerprint = collection.ScopeFingerprint,
                Readers = collection.Readers,
                PrincipalKey = collection.PrincipalKey,
                Rules = collection.Rules,
                CanChangeReaders = collection.CanChangeReaders,
                WriteHandler = collection.WriteHandler,
                CreateSchema = createSchema,
            };
            return await BsyncPostgreSqlSyncAuthority<TDocument>.CreateAsync(
                configure?.Invoke(options) as BsyncPostgreSqlSyncAuthorityOptions<TDocument> ?? options,
                cancellationToken).ConfigureAwait(false);
        }
    }
}
