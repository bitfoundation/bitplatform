using System.Data.Common;

namespace Bit.Bsync;

/// <summary>
/// The reference driver: one <see cref="BsyncInMemorySyncServer{TDocument}"/> per scope, as <see cref="BsyncScopedAuthority{TDocument}"/>
/// does. A new epoch restores every scope's server from its own backup with the version floor.
/// </summary>
public sealed class BsyncInMemoryAuthorityDriver : IBsyncAuthorityConformanceDriver
{
    /// <inheritdoc />
    public BsyncAuthorityCapabilities Capabilities => BsyncAuthorityCapabilities.All;

    /// <inheritdoc />
    public Task<BsyncAuthorityUnderTest> CreateAsync(BsyncAuthorityConformanceOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        return Task.FromResult<BsyncAuthorityUnderTest>(new InMemoryAuthorityUnderTest(options));
    }

    private sealed class InMemoryAuthorityUnderTest(BsyncAuthorityConformanceOptions options) : BsyncAuthorityUnderTest
    {
        private static readonly Func<BsyncConformanceDocument, BsyncConformanceDocument> Clone = BsyncDocumentCloner.Json(BsyncConformanceJsonContext.Default.BsyncConformanceDocument);
        private static readonly Func<BsyncConformanceDocument, string> Fingerprint = BsyncDocumentCloner.JsonFingerprint(BsyncConformanceJsonContext.Default.BsyncConformanceDocument);

        private readonly Dictionary<string, BsyncInMemorySyncServer<BsyncConformanceDocument>> _servers = new(StringComparer.Ordinal);
        private readonly object _gate = new();
        private Router? _router;

        // Feeds created after a new epoch start above it too (A2): the lost history may have issued any version below.
        private long _versionFloor;

        public override IBsyncAuthority<BsyncConformanceDocument> Authority => _router ??= new Router(this);

        public override Task PurgeTombstonesAsync(string scope, long throughVersion, CancellationToken cancellationToken = default)
        {
            For(scope).PurgeTombstones(throughVersion);
            return Task.CompletedTask;
        }

        public override Task PurgeReceiptsAsync(string scope, long throughVersion, CancellationToken cancellationToken = default)
        {
            For(scope).PurgeReceipts(throughVersion);
            return Task.CompletedTask;
        }

        public override Task BeginNewEpochAsync(long versionFloor, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                _versionFloor = Math.Max(_versionFloor, versionFloor);
                foreach (var scope in _servers.Keys.ToList())
                {
                    _servers[scope] = Create(_servers[scope].CreateBackup(), versionFloor);
                }
            }

            return Task.CompletedTask;
        }

        private BsyncInMemorySyncServer<BsyncConformanceDocument> For(string scope)
        {
            lock (_gate)
            {
                if (!_servers.TryGetValue(scope, out var server))
                {
                    _servers[scope] = server = Create(restoreFrom: null, _versionFloor);
                }

                return server;
            }
        }

        private BsyncInMemorySyncServer<BsyncConformanceDocument> Create(BsyncInMemorySyncServerBackup<BsyncConformanceDocument>? restoreFrom, long versionFloor)
        {
            var server = new BsyncInMemorySyncServer<BsyncConformanceDocument>(new BsyncInMemorySyncServerOptions<BsyncConformanceDocument>
            {
                Cloner = Clone,
                Fingerprint = Fingerprint,
                PhysicalClock = options.Clock,
                MaxClockSkew = options.MaxClockSkew,
                Validator = options.Validator,
                CanRead = options.CanRead,
                ScopeFingerprint = options.ScopeFingerprint,
                Readers = options.Readers,
                PrincipalKey = options.PrincipalKey,
                Rules = options.Rules,
                CanChangeReaders = options.CanChangeReaders,
                WriteHandler = options.WriteHandler,
                MaxDocumentBytes = options.MaxDocumentBytes,
                MaxPageBytes = options.MaxPageBytes,
                RestoreFrom = restoreFrom,
                VersionFloor = versionFloor,
            });
            server.Committed += commit => _router?.Announce(commit);
            return server;
        }

        private sealed class Router(InMemoryAuthorityUnderTest owner) : IBsyncAuthority<BsyncConformanceDocument>, IBsyncPublisher<BsyncConformanceDocument>, IBsyncCommitNotifier
        {
            public BsyncAuthorityLimits Limits { get; } = new(1000, 1000);

            public event Action<BsyncAuthorityCommit>? Committed;

            public string? HintPrincipal(BsyncCallContext caller) => ((IBsyncCommitNotifier)owner.For(caller.Scope)).HintPrincipal(caller);

            public IReadOnlyCollection<string>? HintPrincipals(BsyncCallContext caller, IReadOnlyCollection<BsyncSubscription> subscriptions) =>
                ((IBsyncCommitNotifier)owner.For(caller.Scope)).HintPrincipals(caller, subscriptions);

            public void Announce(BsyncAuthorityCommit commit) => Committed?.Invoke(commit);

            public Task<BsyncPullResult<BsyncConformanceDocument>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default)
            {
                ArgumentNullException.ThrowIfNull(context);
                return owner.For(context.Scope).PullAsync(context, request, cancellationToken);
            }

            public Task<BsyncPushResult<BsyncConformanceDocument>> PushAsync(BsyncCallContext context, BsyncPushRequest<BsyncConformanceDocument> request, CancellationToken cancellationToken = default)
            {
                ArgumentNullException.ThrowIfNull(context);
                return owner.For(context.Scope).PushAsync(context, request, cancellationToken);
            }

            public Task<BsyncPublishResult> UpsertAsync(string scope, BsyncConformanceDocument document, DbTransaction? transaction = null, CancellationToken cancellationToken = default) =>
                owner.For(scope).UpsertAsync(scope, document, transaction, cancellationToken);

            public Task<BsyncPublishResult> DeleteAsync(string scope, string id, DbTransaction? transaction = null, CancellationToken cancellationToken = default) =>
                owner.For(scope).DeleteAsync(scope, id, transaction, cancellationToken);

            public Task<BsyncPublishResult> ReplaceScopeAsync(string scope, IEnumerable<BsyncConformanceDocument> documents, DbTransaction? transaction = null, CancellationToken cancellationToken = default) =>
                owner.For(scope).ReplaceScopeAsync(scope, documents, transaction, cancellationToken);

            public async Task<BsyncPublishResult> PublishAsync(BsyncConformanceDocument document, IEnumerable<string> scopes, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
            {
                ArgumentNullException.ThrowIfNull(scopes);
                var result = BsyncPublishResult.None;
                foreach (var scope in scopes.Distinct(StringComparer.Ordinal))
                {
                    result = result.Add(await owner.For(scope).UpsertAsync(scope, document, transaction, cancellationToken).ConfigureAwait(false));
                }

                return result;
            }
        }
    }
}
