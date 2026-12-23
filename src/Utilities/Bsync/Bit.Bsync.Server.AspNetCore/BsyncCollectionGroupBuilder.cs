using System.Text.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Bit.Bsync;

/// <summary>
/// Adds collections to a group mapped by <see cref="BsyncEndpoints.MapBitBsyncCollections"/>. Every collection shares the
/// group's <see cref="BsyncEndpointOptions"/> (scope resolver, schemas, limits) and the conventions put on the returned
/// route group (authorization policy, CORS, rate limiting).
/// </summary>
public sealed class BsyncCollectionGroupBuilder
{
    private readonly IEndpointRouteBuilder _group;
    private readonly BsyncEndpointOptions _options;
    private readonly Dictionary<string, IBsyncCommitNotifier> _notifiers = new(StringComparer.Ordinal);
    private readonly HashSet<string> _collections = new(StringComparer.Ordinal);

    internal BsyncCollectionGroupBuilder(IEndpointRouteBuilder group, BsyncEndpointOptions options)
    {
        _group = group;
        _options = options;
    }

    /// <summary>The collections whose authorities announce commits, for the group's multiplexed hint stream.</summary>
    internal IReadOnlyDictionary<string, IBsyncCommitNotifier> Notifiers => _notifiers;

    internal Dictionary<string, BsyncEndpoints.BatchPull> Pulls { get; } = new(StringComparer.Ordinal);

    internal Dictionary<string, BsyncEndpoints.BatchPull> Pushes { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// How a push batch is parsed: as deep as the deepest collection's serializer reads, plus the two levels the batch nests a
    /// push request in (<c>collections</c>, then the collection's name), with trailing commas or comments when any
    /// collection's serializer accepts them (each part is then deserialized by its own collection's serializer).
    /// </summary>
    internal JsonDocumentOptions PushDocumentOptions { get; private set; } = BsyncCanonicalJson.DocumentOptions(null, extraDepth: 2);

    /// <summary>Adds <paramref name="collection"/> served by <paramref name="authority"/>.</summary>
    /// <exception cref="ArgumentException">The collection was already added to this group.</exception>
    public BsyncCollectionGroupBuilder Add<TDocument>(string collection, IBsyncAuthority<TDocument> authority, BsyncJsonTypes<TDocument> json)
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(collection);
        if (!_collections.Add(collection))
        {
            throw new ArgumentException($"The collection '{collection}' is already mapped in this group.", nameof(collection));
        }

        BsyncEndpoints.MapCollection(_group, collection, authority, json, _options, prefix: string.Empty, multiplexedHints: true, batch: Pulls, pushBatch: Pushes);
        var reads = BsyncCanonicalJson.DocumentOptions(json.PushRequest.Options, extraDepth: 2);
        PushDocumentOptions = new JsonDocumentOptions
        {
            MaxDepth = Math.Max(PushDocumentOptions.MaxDepth, reads.MaxDepth),
            AllowTrailingCommas = PushDocumentOptions.AllowTrailingCommas || reads.AllowTrailingCommas,
            CommentHandling = PushDocumentOptions.CommentHandling == JsonCommentHandling.Skip || reads.CommentHandling == JsonCommentHandling.Skip ? JsonCommentHandling.Skip : JsonCommentHandling.Disallow,
        };
        if (authority is IBsyncCommitNotifier notifier)
        {
            _notifiers[collection] = notifier;
        }

        return this;
    }

    /// <summary>
    /// Adds <paramref name="collection"/>: the collection registered under that name with
    /// <see cref="BitBsyncServer.AddBitBsyncServerServices"/>, or else the <see cref="IBsyncAuthority{TDocument}"/> and
    /// <see cref="BsyncJsonTypes{TDocument}"/> registered in the application's services.
    /// </summary>
    public BsyncCollectionGroupBuilder Add<TDocument>(string collection)
        where TDocument : class, IBsyncEntity
    {
        var services = _group.ServiceProvider;
        return services.GetService<BsyncServerCollections>() is { } registered && registered.TryGet<TDocument>(services, collection, out var authority, out var json)
            ? Add(collection, authority, json)
            : Add(collection, services.GetRequiredService<IBsyncAuthority<TDocument>>(), services.GetRequiredService<BsyncJsonTypes<TDocument>>());
    }
}
