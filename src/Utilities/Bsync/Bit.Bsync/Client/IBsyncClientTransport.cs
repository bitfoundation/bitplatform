namespace Bit.Bsync;

/// <summary>
/// How a client built with <see cref="BitBsync.AddBitBsyncServices"/> reaches the server, when it is not HTTP
/// (<see cref="BsyncClientBuilder.UseHttp(Uri, Func{IServiceProvider, HttpClient}?)"/>): an authority in the same process (a desktop app with an embedded server,
/// tests), or a protocol of your own (SignalR, gRPC, a message bus). Register it with
/// <see cref="BsyncClientBuilder.UseTransport"/>.
/// </summary>
/// <remarks>
/// The builder wraps each transport in a <see cref="BsyncSubscriptionTransport{TDocument}"/>, so sync-rule subscriptions
/// work over it too. A transport must keep the contract of <see cref="IBsyncTransport{TDocument}"/>: a push that throws
/// after it may have reached the server has an unknown outcome and is resent with the same operation ids, and documents in
/// results belong to the caller.
/// </remarks>
public interface IBsyncClientTransport
{
    /// <summary>
    /// Creates the transport of <paramref name="collection"/> for <paramref name="account"/> (its credentials belong to that
    /// account). <paramref name="schemaId"/> is the collection's schema id (<c>AddCollection</c>'s <c>schemaId</c>), which a
    /// wire protocol sends to the server as the HTTP transport sends <c>Bsync-Schema</c>.
    /// </summary>
    IBsyncTransport<TDocument> Create<TDocument>(IServiceProvider services, BsyncCollection<TDocument> collection, string account, string schemaId)
        where TDocument : class, IBsyncEntity;
}
