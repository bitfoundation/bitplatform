using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Bit.Bsync;

/// <summary>SQL Server feeds for <see cref="BitBsyncServer.AddBitBsyncServerServices"/> (D3).</summary>
public static partial class BitBsyncServerSqlServer
{
    /// <summary>
    /// Keeps every collection's feeds in the application's SQL Server database (schema <paramref name="schema"/>,
    /// created or migrated at startup). <paramref name="configure"/> may adjust each collection's options (it receives and
    /// returns a <c>BsyncSqlServerSyncAuthorityOptions&lt;T&gt;</c>, a record: <c>options with { … }</c>), for example limits
    /// or timeouts.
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
        return builder.UseStorage(CreateStorage(connectionString, schema, configure, createSchema));
    }

    /// <summary>
    /// As <see cref="UseSqlServer(BsyncServerBuilder, string, string, Func{object, object}?, bool)"/>, with each connection
    /// created by <paramref name="createConnection"/> (unopened): an access token callback (<c>AccessTokenCallback</c>) for
    /// Microsoft Entra ID, a <c>SqlCredential</c>, a retry provider, or a connection configured in the container.
    /// </summary>
    public static BsyncServerBuilder UseSqlServer(
        this BsyncServerBuilder builder,
        Func<IServiceProvider, Microsoft.Data.SqlClient.SqlConnection> createConnection,
        string schema = "bsync",
        Func<object, object>? configure = null,
        bool createSchema = true)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.UseStorage(CreateStorage(createConnection, schema, configure, createSchema));
    }

    /// <summary>
    /// The storage <see cref="UseSqlServer(BsyncServerBuilder, string, string, Func{object, object}?, bool)"/> registers, for
    /// one collection alone: <c>collection with { Storage = BitBsyncServerSqlServer.CreateStorage(otherDatabase) }</c>.
    /// </summary>
    public static IBsyncServerStorage CreateStorage(string connectionString, string schema = "bsync", Func<object, object>? configure = null, bool createSchema = true)
    {
        ArgumentException.ThrowIfNullOrEmpty(connectionString);
        return new Storage(connectionString, null, schema, configure, createSchema);
    }

    /// <summary>As <see cref="CreateStorage(string, string, Func{object, object}?, bool)"/>, with each connection created by <paramref name="createConnection"/>.</summary>
    public static IBsyncServerStorage CreateStorage(
        Func<IServiceProvider, Microsoft.Data.SqlClient.SqlConnection> createConnection,
        string schema = "bsync",
        Func<object, object>? configure = null,
        bool createSchema = true)
    {
        ArgumentNullException.ThrowIfNull(createConnection);
        return new Storage(null, createConnection, schema, configure, createSchema);
    }

    /// <summary>
    /// The SQL batches that create the authority's tables in <paramref name="schema"/> (<paramref name="fromVersion"/> 0)
    /// or upgrade them from an older schema version to the current one, for an application whose EF Core migrations own
    /// the schema: run each with <c>migrationBuilder.Sql(...)</c> and register the storage with <c>createSchema: false</c> (O2).
    /// </summary>
    public static IReadOnlyList<string> GetSchemaScript(string schema = "bsync", int fromVersion = 0) => BsyncSqlServerSchema.Script(schema, fromVersion);

    private sealed class Storage(
        string? connectionString,
        Func<IServiceProvider, Microsoft.Data.SqlClient.SqlConnection>? createConnection,
        string schema,
        Func<object, object>? configure,
        bool createSchema) : IBsyncServerStorage
    {
        public async Task<IBsyncAuthority<TDocument>> CreateAuthorityAsync<TDocument>(IServiceProvider services, BsyncServerCollection<TDocument> collection, CancellationToken cancellationToken)
            where TDocument : class, IBsyncEntity
        {
            var options = new BsyncSqlServerSyncAuthorityOptions<TDocument>
            {
                ConnectionString = connectionString,
                CreateConnection = createConnection is null ? null : () => createConnection(services),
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
                Logger = services.GetService<ILoggerFactory>()?.CreateLogger<BsyncSqlServerSyncAuthority<TDocument>>(),
            };
            return await BsyncSqlServerSyncAuthority<TDocument>.CreateAsync(
                configure?.Invoke(options) as BsyncSqlServerSyncAuthorityOptions<TDocument> ?? options,
                cancellationToken).ConfigureAwait(false);
        }
    }
}
