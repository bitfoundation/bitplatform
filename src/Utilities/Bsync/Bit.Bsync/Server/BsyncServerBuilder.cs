using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace Bit.Bsync;

/// <summary>
/// Builds a server's synchronized collections (D3): the storage and the collections, with their hooks. Map their
/// endpoints with <c>app.MapBitBsync(…)</c> (Bit.Bsync.Server.AspNetCore), which fails closed (A1).
/// </summary>
/// <example>
/// <code>
/// builder.Services.AddBitBsyncServerServices(bsync => bsync
///     .UsePostgreSql(dataSource)
///     .AddCollection&lt;Note&gt;("notes", NotesJson.Default));
/// …
/// app.MapBitBsync(http => http.User.FindFirst("tenant")?.Value);
/// </code>
/// </example>
public sealed class BsyncServerBuilder
{
    private readonly List<BsyncServerCollections.IEntry> _entries = [];

    internal BsyncServerBuilder(IServiceCollection services) => Services = services;

    /// <summary>The container the collections are registered in.</summary>
    public IServiceCollection Services { get; }

    /// <summary>The storage, set by <see cref="UseStorage"/> or an extension such as <c>UsePostgreSql</c>.</summary>
    public IBsyncServerStorage? Storage { get; private set; }

    /// <summary>Keeps feeds in <paramref name="storage"/>.</summary>
    public BsyncServerBuilder UseStorage(IBsyncServerStorage storage)
    {
        Storage = storage ?? throw new ArgumentNullException(nameof(storage));
        return this;
    }

    /// <summary>Keeps feeds in memory: for tests, samples and demos only (everything is lost on restart).</summary>
    public BsyncServerBuilder UseInMemory() => UseStorage(new InMemoryServerStorage());

    /// <summary>
    /// Adds a synchronized collection. <paramref name="json"/> must declare <typeparamref name="TDocument"/> and the four
    /// protocol types. <paramref name="schemaId"/> defaults to <c>"{name}-v1"</c>, as on the client builder.
    /// </summary>
    public BsyncServerBuilder AddCollection<TDocument>(
        string name,
        JsonSerializerContext json,
        string? schemaId = null,
        Func<BsyncServerCollection<TDocument>, BsyncServerCollection<TDocument>>? configure = null)
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(json);
        return AddCollection(name, json.GetTypeInfo, json.GetType().Name, schemaId, configure);
    }

    /// <summary>
    /// Adds a synchronized collection whose JSON metadata comes from the resolver chain of <paramref name="json"/> (an
    /// application's <see cref="System.Text.Json.JsonSerializerOptions"/> combining several source-generated contexts).
    /// The resolvers must provide <typeparamref name="TDocument"/> and the four protocol types.
    /// </summary>
    public BsyncServerBuilder AddCollection<TDocument>(
        string name,
        System.Text.Json.JsonSerializerOptions json,
        string? schemaId = null,
        Func<BsyncServerCollection<TDocument>, BsyncServerCollection<TDocument>>? configure = null)
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(json);
        return AddCollection(name, type => BsyncJsonTypes<TDocument>.Resolve(json, type), "The JSON options' resolvers", schemaId, configure);
    }

    private BsyncServerBuilder AddCollection<TDocument>(
        string name,
        Func<Type, JsonTypeInfo?> resolve,
        string source,
        string? schemaId,
        Func<BsyncServerCollection<TDocument>, BsyncServerCollection<TDocument>>? configure)
        where TDocument : class, IBsyncEntity
    {
        if (!BsyncIds.IsValid(name))
        {
            throw new ArgumentException("The collection name must be a valid identifier.", nameof(name));
        }

        if (_entries.Any(e => e.Name == name))
        {
            throw new ArgumentException($"The collection '{name}' is already registered.", nameof(name));
        }

        var documentType = resolve(typeof(TDocument)) as JsonTypeInfo<TDocument>
            ?? throw new ArgumentException($"{source} has no metadata for {typeof(TDocument).Name}.", "json");
        var collection = new BsyncServerCollection<TDocument>(name, schemaId ?? name + "-v1", documentType, BsyncJsonTypes<TDocument>.From(resolve, source));
        collection = configure is null ? collection : configure(collection);
        var entry = new BsyncServerCollections.Entry<TDocument>(collection, () => Storage ?? throw new InvalidOperationException("Choose a storage in AddBitBsyncServerServices."));
        _entries.Add(entry);

        // The collection's authority, for in-process callers (Blazor Server's AddServerSyncCollection, publishers).
        Services.AddSingleton(sp => entry.Typed(sp));
        Services.AddSingleton<IBsyncRetentionTarget>(sp => entry.Typed(sp) as IBsyncRetentionTarget ?? NoRetention.Instance);
        return this;
    }

    internal BsyncServerCollections Complete()
    {
        if (Storage is null)
        {
            throw new InvalidOperationException("Choose where feeds live in AddBitBsyncServerServices: UsePostgreSql, UseSqlServer or UseInMemory.");
        }

        return new BsyncServerCollections([.. _entries]);
    }

    private sealed class NoRetention : IBsyncRetentionTarget
    {
        public static readonly NoRetention Instance = new();

        public Task<IReadOnlyDictionary<string, long>> GetFeedHeadsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<string, long>>(new Dictionary<string, long>());

        public Task<int> PurgeTombstonesAsync(string scope, long throughVersion, CancellationToken cancellationToken = default) => Task.FromResult(0);

        public Task<int> PurgeReceiptsAsync(string scope, long throughVersion, CancellationToken cancellationToken = default) => Task.FromResult(0);
    }

    private sealed class InMemoryServerStorage : IBsyncServerStorage
    {
        public Task<IBsyncAuthority<TDocument>> CreateAuthorityAsync<TDocument>(IServiceProvider services, BsyncServerCollection<TDocument> collection, CancellationToken cancellationToken)
            where TDocument : class, IBsyncEntity
        {
            if (collection.WriteHandler is not null)
            {
                throw new NotSupportedException("The in-memory storage runs no write handler with side effects; use PostgreSQL or SQL Server.");
            }

            return Task.FromResult<IBsyncAuthority<TDocument>>(new ScopedInMemory<TDocument>(collection));
        }
    }

    /// <summary>One in-memory server per scope, created on first use (tenants stay apart, as on a database).</summary>
    private sealed class ScopedInMemory<TDocument>(BsyncServerCollection<TDocument> collection) : IBsyncAuthority<TDocument>, IBsyncDocumentReader<TDocument>, IBsyncCommitNotifier, IBsyncAdministration
        where TDocument : class, IBsyncEntity
    {
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, BsyncInMemorySyncServer<TDocument>> _scopes = new(StringComparer.Ordinal);

        public event Action<BsyncAuthorityCommit>? Committed;

        public BsyncAuthorityLimits Limits => Server("default").Limits;

        public string? HintPrincipal(BsyncCallContext caller) => collection.PrincipalKey?.Invoke(caller);

        public string Epoch { get; } = "memory-" + Guid.NewGuid().ToString("N");

        public Task<IReadOnlyList<BsyncFeedState>> GetFeedStatesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<BsyncFeedState>>([.. _scopes.OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => s.Value.FeedState(s.Key))]);

        public Task BeginNewEpochAsync(long versionFloor, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("The in-memory storage keeps no backups to restore; restart it instead.");

        public Task<BsyncPullResult<TDocument>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default) =>
            Server(context.Scope).PullAsync(context, request, cancellationToken);

        public Task<BsyncPushResult<TDocument>> PushAsync(BsyncCallContext context, BsyncPushRequest<TDocument> request, CancellationToken cancellationToken = default) =>
            Server(context.Scope).PushAsync(context, request, cancellationToken);

        public Task<BsyncStoredDocument<TDocument>?> GetAsync(BsyncCallContext context, string id, CancellationToken cancellationToken = default) =>
            Server(context.Scope).GetAsync(context, id, cancellationToken);

        public Task<IReadOnlyList<BsyncStoredDocument<TDocument>>> ListAsync(BsyncCallContext context, int limit, string? afterId = null, CancellationToken cancellationToken = default) =>
            Server(context.Scope).ListAsync(context, limit, afterId, cancellationToken);

        private BsyncInMemorySyncServer<TDocument> Server(string scope) => _scopes.GetOrAdd(scope, key =>
        {
            var server = new BsyncInMemorySyncServer<TDocument>(new BsyncInMemorySyncServerOptions<TDocument>
            {
                Cloner = BsyncDocumentCloner.Json(collection.DocumentType),
                Fingerprint = BsyncDocumentCloner.JsonFingerprint(collection.DocumentType),
                CanRead = collection.CanRead,
                CanWrite = collection.CanWrite,
                Validator = collection.Validator,
                ScopeFingerprint = collection.ScopeFingerprint,
                Readers = collection.Readers,
                PrincipalKey = collection.PrincipalKey,
                Rules = collection.Rules,
                CanChangeReaders = collection.CanChangeReaders,
            });
            server.Committed += commit => Committed?.Invoke(commit with { Scope = key });
            return server;
        });
    }
}
