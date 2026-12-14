
namespace Bit.Bsync;

/// <summary>The collections of <see cref="BitBsyncServer.AddBitBsyncServerServices"/>, resolved from the container.</summary>
public sealed class BsyncServerCollections
{
    private readonly IReadOnlyList<IEntry> _entries;

    internal BsyncServerCollections(IReadOnlyList<IEntry> entries) => _entries = entries;

    /// <summary>The registered collection names.</summary>
    public IReadOnlyList<string> Names => [.. _entries.Select(e => e.Name)];

    /// <summary>The schema ids the collections accept, for <c>SupportedSchemas</c>.</summary>
    public IReadOnlySet<string> SchemaIds => _entries.Select(e => e.SchemaId).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// The authority and JSON metadata of the collection registered as <paramref name="name"/> for
    /// <typeparamref name="TDocument"/>, or <see langword="false"/> when there is none (for a route group that maps some of
    /// the registered collections with its own scope resolver).
    /// </summary>
    public bool TryGet<TDocument>(IServiceProvider services, string name, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out IBsyncAuthority<TDocument>? authority, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out BsyncJsonTypes<TDocument>? json)
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(services);
        foreach (var entry in _entries)
        {
            if (entry is Entry<TDocument> typed && string.Equals(typed.Name, name, StringComparison.Ordinal))
            {
                authority = typed.Typed(services);
                json = typed.Json;
                return true;
            }
        }

        authority = null;
        json = null;
        return false;
    }

    /// <summary>Creates every authority (once) and passes each collection to <paramref name="visitor"/>.</summary>
    public void Visit(IServiceProvider services, IBsyncServerCollectionVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(visitor);
        foreach (var entry in _entries)
        {
            entry.Accept(services, visitor);
        }
    }

    internal interface IEntry
    {
        string Name { get; }

        string SchemaId { get; }

        /// <summary>Whether the collection names its own storage.</summary>
        bool HasStorage { get; }

        object Authority(IServiceProvider services);

        void Accept(IServiceProvider services, IBsyncServerCollectionVisitor visitor);
    }

    internal sealed class Entry<TDocument>(BsyncServerCollection<TDocument> collection, Func<IBsyncServerStorage> storage) : IEntry
        where TDocument : class, IBsyncEntity
    {
        private readonly Lock _gate = new();
        private IBsyncAuthority<TDocument>? _authority;

        public string Name => collection.Name;

        public string SchemaId => collection.SchemaId;

        public BsyncJsonTypes<TDocument> Json => collection.Json;

        public bool HasStorage => collection.Storage is not null;

        public IBsyncAuthority<TDocument> Typed(IServiceProvider services)
        {
            lock (_gate)
            {
                // Created on first use, normally while the endpoints are mapped at startup, so schema errors stop the host.
                // The decorator applies once, so every caller (endpoints, container, retention) shares the same instance.
                if (_authority is null)
                {
                    var created = (collection.Storage ?? storage()).CreateAuthorityAsync(services, collection, CancellationToken.None).GetAwaiter().GetResult();
                    _authority = collection.DecorateAuthority is { } decorate
                        ? decorate(services, created) ?? throw new InvalidOperationException($"The DecorateAuthority of collection '{collection.Name}' returned null.")
                        : created;
                }

                return _authority;
            }
        }

        public object Authority(IServiceProvider services) => Typed(services);

        public void Accept(IServiceProvider services, IBsyncServerCollectionVisitor visitor) => visitor.Visit(collection, Typed(services));
    }
}
