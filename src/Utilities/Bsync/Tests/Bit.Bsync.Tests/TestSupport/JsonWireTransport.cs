
namespace Bit.Bsync.Tests.TestSupport;

/// <summary>
/// Serializes every request and response through the wire JSON encoding (source-generated metadata),
/// so the engine only ever sees what a real network peer would have sent.
/// </summary>
public sealed class JsonWireTransport<T>(IBsyncTransport<T> inner, System.Text.Json.Serialization.JsonSerializerContext context) : IBsyncTransport<T>
    where T : class, IBsyncEntity
{
    public async Task<BsyncPullResult<T>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default)
    {
        var result = await inner.PullAsync(RoundTrip(request), cancellationToken);
        return RoundTrip(result);
    }

    public async Task<BsyncPushResult<T>> PushAsync(BsyncPushRequest<T> request, CancellationToken cancellationToken = default)
    {
        var result = await inner.PushAsync(RoundTrip(request), cancellationToken);
        return RoundTrip(result);
    }

    public IAsyncEnumerable<BsyncStreamEvent<T>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) =>
        inner.StreamAsync(since, cancellationToken);

    private TValue RoundTrip<TValue>(TValue value)
    {
        var typeInfo = (System.Text.Json.Serialization.Metadata.JsonTypeInfo<TValue>)context.GetTypeInfo(typeof(TValue))!;
        var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(value, typeInfo);
        return System.Text.Json.JsonSerializer.Deserialize(bytes, typeInfo)!;
    }
}
