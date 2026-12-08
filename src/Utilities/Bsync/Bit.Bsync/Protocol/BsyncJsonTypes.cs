using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Bit.Bsync;

/// <summary>
/// The source-generated JSON metadata a transport or endpoint needs for one document type. Build it from the
/// application's <see cref="JsonSerializerContext"/>, or from <see cref="JsonSerializerOptions"/> whose resolver chain
/// combines several contexts; either must provide <c>[JsonSerializable]</c> metadata for <see cref="BsyncPullRequest"/>,
/// <see cref="BsyncPullResult{TDocument}"/>, <see cref="BsyncPushRequest{TDocument}"/> and
/// <see cref="BsyncPushResult{TDocument}"/>.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed record BsyncJsonTypes<TDocument>(
    JsonTypeInfo<BsyncPullRequest> PullRequest,
    JsonTypeInfo<BsyncPullResult<TDocument>> PullResult,
    JsonTypeInfo<BsyncPushRequest<TDocument>> PushRequest,
    JsonTypeInfo<BsyncPushResult<TDocument>> PushResult)
    where TDocument : class, IBsyncEntity
{
    /// <summary>Resolves all four types from <paramref name="context"/>.</summary>
    /// <exception cref="InvalidOperationException">A type is missing from the context.</exception>
    public static BsyncJsonTypes<TDocument> From(JsonSerializerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return From(context.GetTypeInfo, context.GetType().Name);
    }

    /// <summary>
    /// Resolves all four types through the resolver chain of <paramref name="options"/>, for an application whose single
    /// <see cref="JsonSerializerOptions"/> chains several source-generated contexts. There is no reflection fallback: every
    /// type must come from a resolver, as in trimmed and AOT-compiled apps.
    /// </summary>
    /// <exception cref="InvalidOperationException">A type is missing from the resolvers.</exception>
    public static BsyncJsonTypes<TDocument> From(JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return From(type => Resolve(options, type), "The JSON options' resolvers");
    }

    internal static BsyncJsonTypes<TDocument> From(Func<Type, JsonTypeInfo?> resolve, string source) =>
        new(Get<BsyncPullRequest>(resolve, source),
            Get<BsyncPullResult<TDocument>>(resolve, source),
            Get<BsyncPushRequest<TDocument>>(resolve, source),
            Get<BsyncPushResult<TDocument>>(resolve, source));

    /// <summary>The metadata the resolvers of <paramref name="options"/> provide for <paramref name="type"/>, or null.</summary>
    internal static JsonTypeInfo? Resolve(JsonSerializerOptions options, Type type) =>
        options.TypeInfoResolver?.GetTypeInfo(type, options);

    private static JsonTypeInfo<T> Get<T>(Func<Type, JsonTypeInfo?> resolve, string source) =>
        resolve(typeof(T)) as JsonTypeInfo<T>
        ?? throw new InvalidOperationException(
            $"{source} has no metadata for {typeof(T).Name}; add [JsonSerializable(typeof(...))] for the four Bsync protocol types.");
}
