using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace Bit.Bsync;

/// <summary>
/// Builds a client's synchronized collections in one place (D2): the server, the storage and the collections. Each
/// collection becomes an <see cref="IBsyncCollection{TDocument}"/> and a <see cref="BsyncSession{TDocument}"/> in the
/// container, wired with a JSON cloner, an HTTP transport, a per-account replica and the session features added with
/// <see cref="AddSessionFeature"/> (in browsers, for example, the tab lease, the peer channel and wake-ups). The
/// constructors and <c>AddLocalSyncCollection</c> remain for tests and custom hosts.
/// </summary>
/// <example>
/// <code>
/// builder.Services.AddBitBsyncServices(bsync => bsync
///     .UseHttp(new Uri(builder.HostEnvironment.BaseAddress))
///     .UseIndexedDb()
///     .AddCollection&lt;Note&gt;("notes", NotesJson.Default));
/// </code>
/// </example>
public sealed class BsyncClientBuilder
{
    private readonly List<Action> _collections = [];
    private readonly List<string> _names = [];
    // How many collections share each route prefix: collections under one prefix share a pull batch per account.
    private readonly Dictionary<string, int> _collectionsPerPrefix = new(StringComparer.Ordinal);

    // C3: one batcher per account and prefix, shared by its collections, so their pulls and pushes go out together. Held
    // weakly: the transports that use a batcher keep it alive, and once every replica of an account closed (each user who
    // ever signed in on a shared device would add one), its batcher is collected and its entry dropped. Guarded by itself.
    private readonly Dictionary<string, WeakReference<BsyncHttpPullBatch>> _batches = new(StringComparer.Ordinal);
    private Func<IServiceProvider, string, HttpClient>? _http;
    private IBsyncClientTransport? _transport;
    private Func<IServiceProvider, CancellationToken, Task<string>>? _account;
    private readonly List<IBsyncSessionFeature> _features = [];
    private bool _allowInWebHost;

    internal BsyncClientBuilder(IServiceCollection services) => Services = services;

    /// <summary>The container the collections are registered in.</summary>
    public IServiceCollection Services { get; }

    /// <summary>The server's base address, set by <see cref="UseHttp(Uri, Func{IServiceProvider, HttpClient}?)"/> (<see langword="null"/> after <see cref="UseTransport"/>).</summary>
    public Uri? Server { get; private set; }

    /// <summary>The replica storage, set by <see cref="UseStorage"/> or an extension such as <c>UseIndexedDb</c>.</summary>
    public IBsyncClientStorage? Storage { get; private set; }

    /// <summary>The names of the collections added so far.</summary>
    public IReadOnlyList<string> CollectionNames => [.. _names];

    /// <summary>The features every collection's session gets, in the order <see cref="AddSessionFeature"/> added them.</summary>
    public IReadOnlyList<IBsyncSessionFeature> SessionFeatures => _features;

    /// <summary>
    /// Replicates over HTTP with the server at <paramref name="server"/> (the endpoints of <c>MapBitBsync</c> or
    /// <c>MapBitBsyncCollections</c> under <c>sync/</c>). <paramref name="client"/> supplies the HTTP client, for example one
    /// that attaches credentials; by default one client with that base address is shared by every collection.
    /// </summary>
    /// <remarks>
    /// Every request names the account it replicates for in <see cref="HttpRequestMessage.Options"/>
    /// (<see cref="BsyncHttpSyncTransportOptions.AccountOption"/>), so a handler shared by every account can attach that
    /// account's credentials instead of the signed-in user's. With <see cref="UseAccount"/>, a request of an account that
    /// is no longer signed in is refused before it is sent, and that account's replica is closed (I24).
    /// </remarks>
    public BsyncClientBuilder UseHttp(Uri server, Func<IServiceProvider, HttpClient>? client = null)
    {
        ArgumentNullException.ThrowIfNull(server);
        HttpClient? shared = null;
        return UseHttpCore(server, client is null ? (_, _) => shared ??= new HttpClient { BaseAddress = server } : (services, _) => client(services));
    }

    /// <summary>
    /// <see cref="UseHttp(Uri, Func{IServiceProvider, HttpClient}?)"/> with an HTTP client per account: <paramref name="client"/>
    /// receives the account a collection replicates for (as <see cref="UseAccount"/> resolved it) and returns a client whose
    /// credentials are that account's, so the previous account's work is never sent with the next account's credentials
    /// (I24). It is asked again whenever a replica opens; it may return the same client for the same account.
    /// </summary>
    public BsyncClientBuilder UseHttp(Uri server, Func<IServiceProvider, string, HttpClient> client)
    {
        ArgumentNullException.ThrowIfNull(server);
        ArgumentNullException.ThrowIfNull(client);
        return UseHttpCore(server, client);
    }

    private BsyncClientBuilder UseHttpCore(Uri server, Func<IServiceProvider, string, HttpClient> client)
    {
        Server = server;
        _http = client;
        _transport = null;
        return this;
    }

    /// <summary>
    /// Replicates through <paramref name="transport"/> instead of HTTP: an authority in the same process
    /// (<see cref="BsyncInProcessTransport{TDocument}"/>, for a desktop app with an embedded server or for tests) or a
    /// protocol of your own. Replaces <see cref="UseHttp(Uri, Func{IServiceProvider, HttpClient}?)"/>; the collections' route prefixes do not apply.
    /// </summary>
    public BsyncClientBuilder UseTransport(IBsyncClientTransport transport)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        Server = null;
        _http = null;
        return this;
    }

    /// <summary>Keeps replicas in <paramref name="storage"/>.</summary>
    public BsyncClientBuilder UseStorage(IBsyncClientStorage storage)
    {
        Storage = storage ?? throw new ArgumentNullException(nameof(storage));
        return this;
    }

    /// <summary>
    /// Adds <paramref name="feature"/> to every collection's session, whatever the storage: it runs after the storage and
    /// before each collection's own <c>configure</c>, in the order features are added. Adding the same instance again does
    /// nothing, so extensions such as <c>UseBrowserLifecycle</c> can be called more than once.
    /// </summary>
    public BsyncClientBuilder AddSessionFeature(IBsyncSessionFeature feature)
    {
        ArgumentNullException.ThrowIfNull(feature);
        if (!_features.Contains(feature))
        {
            _features.Add(feature);
        }

        return this;
    }

    /// <summary>
    /// Removes <paramref name="feature"/> if it was added, for example to opt out of one a storage extension added for you.
    /// Returns this builder.
    /// </summary>
    public BsyncClientBuilder RemoveSessionFeature(IBsyncSessionFeature feature)
    {
        ArgumentNullException.ThrowIfNull(feature);
        _features.Remove(feature);
        return this;
    }

    /// <summary>
    /// Lets the collections register in an ASP.NET Core container, which <c>AddLocalSyncCollection</c> otherwise refuses
    /// because a singleton replica there is shared by every user of the server. Call it only for a single-user app that
    /// hosts its own UI on a local web server (an Electron.NET, Photino or kiosk app, a desktop app with an embedded
    /// server), where the process belongs to one device and its user.
    /// </summary>
    public BsyncClientBuilder AllowInWebHost()
    {
        _allowInWebHost = true;
        return this;
    }

    /// <summary>Keeps replicas in memory: for tests and demos only (pending changes are lost when the process ends).</summary>
    public BsyncClientBuilder UseInMemory() => UseStorage(new InMemoryClientStorage());

    private sealed class InMemoryClientStorage : IBsyncClientStorage
    {
        public BsyncSessionOptions<TDocument> Configure<TDocument>(IServiceProvider services, BsyncCollection<TDocument> collection, BsyncSessionOptions<TDocument> options)
            where TDocument : class, IBsyncEntity
        {
            var clone = BsyncDocumentCloner.Json(collection.DocumentType);
            return options with
            {
                Host = "memory",
                // A random incarnation: the account text (a 64-character storage key, an e-mail address) is neither
                // bounded nor limited to the characters an HLC node id allows.
                OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<TDocument>(new BsyncInMemoryLocalStore<TDocument>(clone), Guid.NewGuid().ToString("N"))),
            };
        }
    }

    /// <summary>
    /// Resolves the signed-in account; each account has its own replicas. Default: <c>"default"</c> (single-user apps).
    /// It is also asked before every network request: a session still replicating an account that is no longer signed in
    /// sends nothing more and closes its replica, whose pending work and sync-rule subscriptions wait for that account's next
    /// sign-in (I24); its requests fail with <see cref="BsyncErrorCodes.AccountSwitched"/>. A resolver that throws fails the
    /// request as transient (<see cref="BsyncErrorCodes.Unavailable"/>): nothing is sent, and the session retries. Finish a
    /// signing-out account's upload before the resolver answers another account.
    /// </summary>
    public BsyncClientBuilder UseAccount(Func<IServiceProvider, CancellationToken, Task<string>> resolveAccount)
    {
        _account = resolveAccount ?? throw new ArgumentNullException(nameof(resolveAccount));
        return this;
    }

    /// <summary>
    /// Adds a synchronized collection. <paramref name="json"/> is the app's source-generated JSON context; it must
    /// declare <typeparamref name="TDocument"/> and the four protocol types (<c>BsyncPullRequest</c>, <c>BsyncPullResult&lt;T&gt;</c>,
    /// <c>BsyncPushRequest&lt;T&gt;</c>, <c>BsyncPushResult&lt;T&gt;</c>). <paramref name="schemaId"/> is sent as <c>Bsync-Schema</c>
    /// and must be one the server supports; default <c>"{name}-v1"</c>, the server builder's default too.
    /// <paramref name="routePrefix"/> is the server route group the collection is mapped in (default <c>sync</c>, as
    /// <c>MapBitBsync</c> maps); give collections of differently scoped groups their group's prefix, for example
    /// <c>sync/user</c> and <c>sync/tenant</c>. Collections under one prefix share a pull batch and a live stream.
    /// </summary>
    public BsyncClientBuilder AddCollection<TDocument>(
        string name,
        JsonSerializerContext json,
        string? schemaId = null,
        IEnumerable<BsyncIndex<TDocument>>? indexes = null,
        Func<BsyncSessionOptions<TDocument>, BsyncSessionOptions<TDocument>>? configure = null,
        string routePrefix = "sync")
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(json);
        return AddCollection(name, json.GetTypeInfo, json.GetType().Name, schemaId, indexes, configure, routePrefix);
    }

    /// <summary>
    /// Adds a synchronized collection whose JSON metadata comes from the resolver chain of <paramref name="json"/>, for an
    /// application that combines several source-generated contexts in one <see cref="System.Text.Json.JsonSerializerOptions"/>.
    /// The resolvers must provide <typeparamref name="TDocument"/> and the four protocol types; nothing falls back to
    /// reflection. The other parameters are those of the <see cref="JsonSerializerContext"/> overload.
    /// </summary>
    public BsyncClientBuilder AddCollection<TDocument>(
        string name,
        System.Text.Json.JsonSerializerOptions json,
        string? schemaId = null,
        IEnumerable<BsyncIndex<TDocument>>? indexes = null,
        Func<BsyncSessionOptions<TDocument>, BsyncSessionOptions<TDocument>>? configure = null,
        string routePrefix = "sync")
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(json);
        return AddCollection(name, type => BsyncJsonTypes<TDocument>.Resolve(json, type), "The JSON options' resolvers", schemaId, indexes, configure, routePrefix);
    }

    private BsyncClientBuilder AddCollection<TDocument>(
        string name,
        Func<Type, JsonTypeInfo?> resolve,
        string source,
        string? schemaId,
        IEnumerable<BsyncIndex<TDocument>>? indexes,
        Func<BsyncSessionOptions<TDocument>, BsyncSessionOptions<TDocument>>? configure,
        string routePrefix)
        where TDocument : class, IBsyncEntity
    {
        if (!BsyncIds.IsValid(name))
        {
            throw new ArgumentException("The collection name must be a valid identifier.", nameof(name));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(routePrefix);
        var prefix = routePrefix.Trim('/');

        var documentType = resolve(typeof(TDocument)) as JsonTypeInfo<TDocument>
            ?? throw new ArgumentException($"{source} has no metadata for {typeof(TDocument).Name}.", "json");
        var types = BsyncJsonTypes<TDocument>.From(resolve, source);
        var collection = new BsyncCollection<TDocument>(name, documentType, BsyncLocalStoreIndexing.Validate(indexes));
        var schema = schemaId ?? DefaultSchemaId(name);
        _collectionsPerPrefix[prefix] = _collectionsPerPrefix.GetValueOrDefault(prefix) + 1;
        _names.Add(name);
        _collections.Add(() => Services.AddSingleton(sp =>
        {
            // Each account's replica holds its own subscriptions: changes apply to the account whose replica is open.
            var subscriptions = new BsyncSubscriptions<TDocument> { ActiveAccount = () => sp.GetService<BsyncSession<TDocument>>()?.Account };
            subscriptions.Changed += () => sp.GetService<BsyncSession<TDocument>>()?.RequestSync();
            return subscriptions;
        }));
        _collections.Add(() => Services.AddLocalSyncCollection<TDocument>(
            sp =>
            {
                var custom = _transport;
                var http = custom is not null ? null : _http ?? throw new InvalidOperationException("Call UseHttp or UseTransport before AddBitBsyncServices completes.");
                var storage = Storage ?? throw new InvalidOperationException("Choose where replicas live (UseIndexedDb, UseSqlite or UseStorage).");
                // C1: the transport pulls per sync-rule subscription when the app subscribes; otherwise it passes through.
                var subscriptions = sp.GetRequiredService<BsyncSubscriptions<TDocument>>();
                var resolveAccount = _account;
                var options = new BsyncSessionOptions<TDocument>
                {
                    Cloner = BsyncDocumentCloner.Json(documentType),
                    DocumentType = documentType,
                    CollectionName = name,
                    CreateTransport = account =>
                    {
                        var network = custom is not null
                            ? custom.Create(sp, collection, account, schema) ?? throw new InvalidOperationException($"{custom.GetType().Name}.Create returned null.")
                            : new BsyncHttpSyncTransport<TDocument>(
                                http!(sp, account),
                                new BsyncHttpSyncTransportOptions
                                {
                                    Collection = name,
                                    SchemaId = schema,
                                    BasePath = prefix,
                                    Account = account,
                                    PullBatch = _collectionsPerPrefix[prefix] > 1 ? Batch(account + "\n" + prefix, () => new BsyncHttpPullBatch(http!(sp, account), schema, prefix) { Account = account }) : null,
                                },
                                types);
                        IBsyncTransport<TDocument> transport = new BsyncSubscriptionTransport<TDocument>(network, subscriptions) { Account = account };
                        if (resolveAccount is not null)
                        {
                            // I24: sessions switch account lazily; a stale one must never send with the next account's credentials.
                            // The guard wraps the subscriptions too: its refusal is no server refusal of a subscription.
                            transport = new BsyncAccountGuardTransport<TDocument>(transport, account, token => resolveAccount(sp, token),
                                stale => sp.GetService<BsyncSession<TDocument>>()?.CloseInBackground(stale));
                        }

                        return transport;
                    },
                    OpenReplica = static (_, _) => throw new InvalidOperationException("The storage did not set OpenReplica."),
                    LiveHints = true,
                };
                options = storage.Configure(sp, collection, options);
                foreach (var feature in _features)
                {
                    options = feature.Configure(sp, collection, options)
                        ?? throw new InvalidOperationException($"{feature.GetType().Name}.Configure returned null.");
                }

                return configure is null ? options : configure(options);
            },
            _account,
            _allowInWebHost));
        return this;
    }

    /// <summary>The batcher of <paramref name="key"/> (an account and a route prefix), created when no transport holds one.</summary>
    internal BsyncHttpPullBatch Batch(string key, Func<BsyncHttpPullBatch> create)
    {
        lock (_batches)
        {
            if (_batches.TryGetValue(key, out var held) && held.TryGetTarget(out var batch))
            {
                return batch;
            }

            // Entries whose batcher was collected belong to accounts none of whose replicas is open any more.
            foreach (var collected in _batches.Where(e => !e.Value.TryGetTarget(out _)).Select(e => e.Key).ToList())
            {
                _batches.Remove(collected);
            }

            batch = create();
            _batches[key] = new WeakReference<BsyncHttpPullBatch>(batch);
            return batch;
        }
    }

    /// <summary>How many batchers the builder tracks (tests).</summary>
    internal int BatchCount
    {
        get
        {
            lock (_batches)
            {
                return _batches.Count;
            }
        }
    }

    /// <summary>The schema id <c>AddCollection</c> uses when none is given: <c>"{name}-v1"</c>.</summary>
    public static string DefaultSchemaId(string name) => name + "-v1";

    internal void Complete()
    {
        if (Server is null && _transport is null)
        {
            throw new InvalidOperationException("Call UseHttp(server) or UseTransport(transport) in AddBitBsyncServices.");
        }

        if (Storage is null)
        {
            throw new InvalidOperationException("Choose where replicas live in AddBitBsyncServices: UseIndexedDb (Bit.Bsync.Blazor), UseSqlite (Bit.Bsync.Storage.Sqlite) or UseStorage.");
        }

        foreach (var register in _collections)
        {
            register();
        }
    }
}
