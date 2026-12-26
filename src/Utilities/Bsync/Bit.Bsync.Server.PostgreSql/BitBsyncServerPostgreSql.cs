using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Bit.Bsync;

/// <summary>PostgreSQL feeds for <see cref="BitBsyncServer.AddBitBsyncServerServices"/> (D3).</summary>
public static partial class BitBsyncServerPostgreSql
{
    /// <summary>
    /// Keeps every collection's feeds in the database of <paramref name="dataSource"/> (tables <c>bs_*</c>, created or
    /// migrated at startup). <paramref name="configure"/> may adjust each collection's options, for example limits: it
    /// receives a <c>BsyncPostgreSqlSyncAuthorityOptions&lt;T&gt;</c>, a record, and returns the changed copy
    /// (<c>options with { … }</c>). With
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
        return builder.UseStorage(CreateStorage(dataSource, configure, createSchema));
    }

    /// <summary>As <see cref="UsePostgreSql(BsyncServerBuilder, NpgsqlDataSource, Func{object, object}?, bool)"/>, with the data source from the container.</summary>
    public static BsyncServerBuilder UsePostgreSql(this BsyncServerBuilder builder, Func<IServiceProvider, NpgsqlDataSource> dataSource, bool createSchema = true)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.UseStorage(CreateStorage(dataSource, null, createSchema));
    }

    /// <summary>
    /// As <see cref="UsePostgreSql(BsyncServerBuilder, NpgsqlDataSource, Func{object, object}?, bool)"/>, with the data source
    /// from the container and <paramref name="configure"/> to adjust each collection's options (it receives and returns a
    /// <c>BsyncPostgreSqlSyncAuthorityOptions&lt;T&gt;</c>, for example <c>NotifyChannel</c> or <c>CrossInstanceHints</c>).
    /// </summary>
    public static BsyncServerBuilder UsePostgreSql(this BsyncServerBuilder builder, Func<IServiceProvider, NpgsqlDataSource> dataSource, Func<object, object>? configure, bool createSchema = true)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.UseStorage(CreateStorage(dataSource, configure, createSchema));
    }

    /// <summary>
    /// The storage <see cref="UsePostgreSql(BsyncServerBuilder, NpgsqlDataSource, Func{object, object}?, bool)"/> registers,
    /// for one collection alone: <c>collection with { Storage = BitBsyncServerPostgreSql.CreateStorage(otherDataSource) }</c>
    /// keeps that collection's feeds in another database.
    /// </summary>
    public static IBsyncServerStorage CreateStorage(NpgsqlDataSource dataSource, Func<object, object>? configure = null, bool createSchema = true)
    {
        ArgumentNullException.ThrowIfNull(dataSource);
        return new Storage(_ => dataSource, configure, createSchema);
    }

    /// <summary>As <see cref="CreateStorage(NpgsqlDataSource, Func{object, object}?, bool)"/>, with the data source from the container.</summary>
    public static IBsyncServerStorage CreateStorage(Func<IServiceProvider, NpgsqlDataSource> dataSource, Func<object, object>? configure = null, bool createSchema = true)
    {
        ArgumentNullException.ThrowIfNull(dataSource);
        return new Storage(dataSource, configure, createSchema);
    }

    /// <summary>
    /// Announces the commits of an application that keeps its feeds through EF Core on PostgreSQL
    /// (<c>UseEntityFrameworkCore</c>) to its other server processes with <c>LISTEN</c>/<c>NOTIFY</c>, so a device connected
    /// to one hears of a write made through another at once. The feeds stay in the application's own tables and migrations;
    /// this creates none. The EF Core authority keeps polling beside it
    /// (<c>CommitPollInterval</c>), which finds the commits whose notification was lost. <see cref="UsePostgreSql(BsyncServerBuilder, NpgsqlDataSource, Func{object, object}?, bool)"/>
    /// has these hints built in and does not need it.
    /// </summary>
    /// <remarks>
    /// PostgreSQL has no permission for <c>LISTEN</c>: every role that can connect to the database can read the notifications,
    /// which name the collection and the scope of each commit, never a document. Only use it where all of them may know that;
    /// another <paramref name="channel"/> keeps deployments apart, not listeners out. A hint also wakes every stream of
    /// the scope on the other processes, whoever can read the changed document (<see cref="IBsyncCommitRelay"/>). Leave it out
    /// and rely on the poll where either matters.
    /// </remarks>
    /// <param name="builder">The builder.</param>
    /// <param name="dataSource">The database every server process shares; one of its connections listens. It needs a direct connection or a session-mode pooler.</param>
    /// <param name="channel">
    /// The <c>NOTIFY</c> channel: lower-case letters, digits and underscores, starting with a letter or underscore, at most
    /// 63 characters. Give each deployment its own when several share a database.
    /// </param>
    public static BsyncServerBuilder UsePostgreSqlCommitHints(this BsyncServerBuilder builder, NpgsqlDataSource dataSource, string channel = BsyncPostgreSqlCommitChannel.DefaultName)
    {
        ArgumentNullException.ThrowIfNull(dataSource);
        return builder.UsePostgreSqlCommitHints(_ => dataSource, channel);
    }

    /// <summary>As <see cref="UsePostgreSqlCommitHints(BsyncServerBuilder, NpgsqlDataSource, string)"/>, with the data source from the container.</summary>
    public static BsyncServerBuilder UsePostgreSqlCommitHints(this BsyncServerBuilder builder, Func<IServiceProvider, NpgsqlDataSource> dataSource, string channel = BsyncPostgreSqlCommitChannel.DefaultName)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(dataSource);
        BsyncPostgreSqlCommitChannel.Validate(channel, nameof(channel));
        builder.Services.AddSingleton<IBsyncCommitRelay>(services =>
            new BsyncPostgreSqlCommitRelay(dataSource(services), channel, services.GetService<ILoggerFactory>()?.CreateLogger<BsyncPostgreSqlCommitRelay>()));
        return builder;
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
                Logger = services.GetService<ILoggerFactory>()?.CreateLogger<BsyncPostgreSqlSyncAuthority<TDocument>>(),
            };
            return await BsyncPostgreSqlSyncAuthority<TDocument>.CreateAsync(
                configure?.Invoke(options) as BsyncPostgreSqlSyncAuthorityOptions<TDocument> ?? options,
                cancellationToken).ConfigureAwait(false);
        }
    }
}
