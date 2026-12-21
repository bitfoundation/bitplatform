namespace Bit.Bsync;

/// <summary>
/// Keeps feeds in memory, one in-memory server per scope (tenants stay apart, as on a database): for tests, samples and
/// demos only, since everything is lost on restart. <see cref="BsyncServerBuilder.UseInMemory"/> uses it for every
/// collection; set it as a collection's <see cref="BsyncServerCollection{TDocument}.Storage"/> for that collection alone.
/// </summary>
public sealed class BsyncInMemoryServerStorage : IBsyncServerStorage
{
    /// <inheritdoc />
    public Task<IBsyncAuthority<TDocument>> CreateAuthorityAsync<TDocument>(IServiceProvider services, BsyncServerCollection<TDocument> collection, CancellationToken cancellationToken)
        where TDocument : class, IBsyncEntity
    {
        if (collection.WriteHandler is not null)
        {
            throw new NotSupportedException("The in-memory storage runs no write handler with side effects; use PostgreSQL or SQL Server.");
        }

        return Task.FromResult<IBsyncAuthority<TDocument>>(new ScopedInMemory<TDocument>(collection));
    }

    /// <summary>One in-memory server per scope, created on first use (tenants stay apart, as on a database).</summary>
    private sealed class ScopedInMemory<TDocument>(BsyncServerCollection<TDocument> collection) : IBsyncAuthority<TDocument>, IBsyncDocumentReader<TDocument>, IBsyncCommitNotifier, IBsyncAdministration
        where TDocument : class, IBsyncEntity
    {
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, BsyncInMemorySyncServer<TDocument>> _scopes = new(StringComparer.Ordinal);
        private BsyncInMemorySyncServer<TDocument>? _limits;

        public event Action<BsyncAuthorityCommit>? Committed;

        // The limits are the same in every scope: read them from a server of no scope, so asking does not create a
        // "default" scope that then shows up in GetFeedStatesAsync.
        public BsyncAuthorityLimits Limits => (_limits ??= Create()).Limits;

        public string? HintPrincipal(BsyncCallContext caller) => collection.PrincipalKey?.Invoke(caller);

        public IReadOnlyCollection<string>? HintPrincipals(BsyncCallContext caller, IReadOnlyCollection<BsyncSubscription> subscriptions) => collection.Rules?.ResolveHints(caller, subscriptions);

        public bool HintsBypassReadFilter => collection.CanRead is not null && collection.PrincipalKey is null && collection.Rules is null;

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
            var server = Create();
            server.Committed += commit => Committed?.Invoke(commit with { Scope = key });
            return server;
        });

        private BsyncInMemorySyncServer<TDocument> Create() =>
            new(new BsyncInMemorySyncServerOptions<TDocument>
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
    }
}
