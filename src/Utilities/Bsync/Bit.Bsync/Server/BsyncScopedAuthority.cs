using System.Data.Common;

namespace Bit.Bsync;

/// <summary>
/// Routes each call to a separate authority per <see cref="BsyncCallContext.Scope"/>, so feeds, versions and
/// operation receipts of different scopes (tenants) are fully isolated (I07).
/// </summary>
/// <remarks>
/// For tests, samples and in-process hosting (P8): every scope ever seen keeps its authority for the router's lifetime
/// (nothing is evicted, since evicting an in-memory authority would lose its data), so memory grows with the number of
/// scopes. The database authorities isolate scopes themselves and need no router.
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncScopedAuthority<TDocument> : IBsyncAuthority<TDocument>, IBsyncDocumentReader<TDocument>, IBsyncCommitNotifier, IBsyncPublisher<TDocument>
    where TDocument : class, IBsyncEntity
{
    private readonly Func<string, IBsyncAuthority<TDocument>> _factory;
    private readonly Dictionary<string, IBsyncAuthority<TDocument>> _authorities = new(StringComparer.Ordinal);
    private readonly object _gate = new();
    private IBsyncAuthority<TDocument>? _first;

    /// <summary>Creates the router. <paramref name="factory"/> is called once per scope.</summary>
    public BsyncScopedAuthority(Func<string, IBsyncAuthority<TDocument>> factory, BsyncAuthorityLimits limits)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(limits);
        _factory = factory;
        Limits = limits;
    }

    /// <inheritdoc />
    public BsyncAuthorityLimits Limits { get; }

    /// <inheritdoc />
    public Task<BsyncPullResult<TDocument>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default) =>
        For(context).PullAsync(context, request, cancellationToken);

    /// <inheritdoc />
    public Task<BsyncPushResult<TDocument>> PushAsync(BsyncCallContext context, BsyncPushRequest<TDocument> request, CancellationToken cancellationToken = default) =>
        For(context).PushAsync(context, request, cancellationToken);

    /// <inheritdoc />
    public event Action<BsyncAuthorityCommit>? Committed;

    /// <inheritdoc />
    /// <remarks>Asks the authority of the caller's scope.</remarks>
    public string? HintPrincipal(BsyncCallContext caller) => (For(caller) as IBsyncCommitNotifier)?.HintPrincipal(caller);

    /// <inheritdoc />
    /// <remarks>Asks the authority of the caller's scope.</remarks>
    public IReadOnlyCollection<string>? HintPrincipals(BsyncCallContext caller, IReadOnlyCollection<BsyncSubscription> subscriptions) =>
        (For(caller) as IBsyncCommitNotifier)?.HintPrincipals(caller, subscriptions);

    /// <inheritdoc />
    /// <remarks>
    /// Asks the first authority the factory created, as every scope's authority is configured alike; <see langword="false"/>
    /// until a scope's authority exists (the endpoints ask again when a hint stream opens).
    /// </remarks>
    public bool HintsBypassReadFilter
    {
        get
        {
            lock (_gate)
            {
                return (_first as IBsyncCommitNotifier)?.HintsBypassReadFilter ?? false;
            }
        }
    }

    /// <inheritdoc />
    public Task<BsyncStoredDocument<TDocument>?> GetAsync(BsyncCallContext context, string id, CancellationToken cancellationToken = default) =>
        Reader(context).GetAsync(context, id, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncStoredDocument<TDocument>>> ListAsync(BsyncCallContext context, int limit, string? afterId = null, CancellationToken cancellationToken = default) =>
        Reader(context).ListAsync(context, limit, afterId, cancellationToken);

    /// <inheritdoc />
    public Task<BsyncPublishResult> UpsertAsync(string scope, TDocument document, DbTransaction? transaction = null, CancellationToken cancellationToken = default) =>
        Publisher(scope).UpsertAsync(scope, document, transaction, cancellationToken);

    /// <inheritdoc />
    public Task<BsyncPublishResult> DeleteAsync(string scope, string id, DbTransaction? transaction = null, CancellationToken cancellationToken = default) =>
        Publisher(scope).DeleteAsync(scope, id, transaction, cancellationToken);

    /// <inheritdoc />
    public Task<BsyncPublishResult> ReplaceScopeAsync(string scope, IEnumerable<TDocument> documents, DbTransaction? transaction = null, CancellationToken cancellationToken = default) =>
        Publisher(scope).ReplaceScopeAsync(scope, documents, transaction, cancellationToken);

    /// <inheritdoc />
    public async Task<BsyncPublishResult> PublishAsync(TDocument document, IEnumerable<string> scopes, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scopes);
        var result = BsyncPublishResult.None;
        foreach (var scope in scopes.Distinct(StringComparer.Ordinal))
        {
            result = result.Add(await Publisher(scope).UpsertAsync(scope, document, transaction, cancellationToken).ConfigureAwait(false));
        }

        return result;
    }

    private IBsyncPublisher<TDocument> Publisher(string scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return For(BsyncCallContext.Anonymous with { Scope = scope }) as IBsyncPublisher<TDocument>
            ?? throw new NotSupportedException("The per-scope authority does not support publishing.");
    }

    private IBsyncDocumentReader<TDocument> Reader(BsyncCallContext context) =>
        For(context) as IBsyncDocumentReader<TDocument>
        ?? throw new NotSupportedException("The per-scope authority does not support direct reads.");

    private IBsyncAuthority<TDocument> For(BsyncCallContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!BsyncIds.IsValid(context.Scope))
        {
            throw new BsyncTransportException(BsyncErrorCodes.Forbidden, "No valid scope for the caller.", isTransient: false);
        }

        lock (_gate)
        {
            if (!_authorities.TryGetValue(context.Scope, out var authority))
            {
                authority = _factory(context.Scope);
                _authorities[context.Scope] = authority;
                _first ??= authority;
                if (authority is IBsyncCommitNotifier notifier)
                {
                    notifier.Committed += commit => Committed?.Invoke(commit);
                }
            }

            return authority;
        }
    }
}
