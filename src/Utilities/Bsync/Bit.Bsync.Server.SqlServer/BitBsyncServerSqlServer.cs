namespace Bit.Bsync;

/// <summary>SQL Server feeds for <see cref="BitBsyncServer.AddBitBsyncServerServices"/> (D3).</summary>
public static partial class BitBsyncServerSqlServer
{
    /// <summary>
    /// Keeps every collection's feeds in the application's SQL Server database (schema <paramref name="schema"/>,
    /// created or migrated at startup). <paramref name="configure"/> may adjust each collection's options (it receives and
    /// returns a <c>BsyncSqlServerSyncAuthorityOptions&lt;T&gt;</c>), for example limits or timeouts.
    /// </summary>
    /// <remarks>
    /// With <paramref name="createSchema"/> false the application's migrations create the tables from
    /// <see cref="GetSchemaScript"/> and the authorities only check the schema version (O2).
    /// </remarks>
    public static BsyncServerBuilder UseSqlServer(
        this BsyncServerBuilder builder,
        string connectionString,
        string schema = "bsync",
        Func<object, object>? configure = null,
        bool createSchema = true)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrEmpty(connectionString);
        return builder.UseStorage(new Storage(connectionString, schema, configure, createSchema));
    }

    /// <summary>
    /// The SQL batches that create the authority's tables in <paramref name="schema"/> (<paramref name="fromVersion"/> 0)
    /// or upgrade them from an older schema version to the current one, for an application whose EF Core migrations own
    /// the schema: run each with <c>migrationBuilder.Sql(...)</c> and register the storage with <c>createSchema: false</c> (O2).
    /// </summary>
    public static IReadOnlyList<string> GetSchemaScript(string schema = "bsync", int fromVersion = 0) => BsyncSqlServerSchema.Script(schema, fromVersion);

    private sealed class Storage(string connectionString, string schema, Func<object, object>? configure, bool createSchema) : IBsyncServerStorage
    {
        public async Task<IBsyncAuthority<TDocument>> CreateAuthorityAsync<TDocument>(IServiceProvider services, BsyncServerCollection<TDocument> collection, CancellationToken cancellationToken)
            where TDocument : class, IBsyncEntity
        {
            var options = new BsyncSqlServerSyncAuthorityOptions<TDocument>
            {
                ConnectionString = connectionString,
                Schema = schema,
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
            return await BsyncSqlServerSyncAuthority<TDocument>.CreateAsync(
                configure?.Invoke(options) as BsyncSqlServerSyncAuthorityOptions<TDocument> ?? options,
                cancellationToken).ConfigureAwait(false);
        }
    }
}
