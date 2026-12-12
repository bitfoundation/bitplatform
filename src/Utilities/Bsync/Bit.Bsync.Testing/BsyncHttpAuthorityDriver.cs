
namespace Bit.Bsync;

/// <summary>
/// Runs the cases through the HTTP binding (docs/protocol.md §8): authorities come from an inner driver, the host
/// serves each one, and the cases talk to it with <see cref="BsyncHttpSyncTransport{TDocument}"/>. Retention and epoch
/// operations go to the inner driver.
/// </summary>
/// <param name="inner">Creates the authorities to serve.</param>
/// <param name="serve">Starts a server for one authority.</param>
public sealed class BsyncHttpAuthorityDriver(
    IBsyncAuthorityConformanceDriver inner,
    Func<IBsyncAuthority<BsyncConformanceDocument>, CancellationToken, Task<BsyncHttpConformanceServer>> serve) : IBsyncAuthorityConformanceDriver
{
    /// <summary>The collection name the server must map.</summary>
    public const string Collection = "conformance";

    /// <summary>The application schema id the server must accept.</summary>
    public const string SchemaId = "conformance-v1";

    /// <summary>The JSON metadata the server must use.</summary>
    public static BsyncJsonTypes<BsyncConformanceDocument> Json { get; } = BsyncJsonTypes<BsyncConformanceDocument>.From(BsyncConformanceJsonContext.Default);

    /// <inheritdoc />
    public BsyncAuthorityCapabilities Capabilities => inner.Capabilities;

    /// <inheritdoc />
    public async Task<BsyncAuthorityUnderTest> CreateAsync(BsyncAuthorityConformanceOptions options, CancellationToken cancellationToken = default)
    {
        var target = await inner.CreateAsync(options, cancellationToken).ConfigureAwait(false);
        try
        {
            return new HttpAuthorityUnderTest(target, await serve(target.Authority, cancellationToken).ConfigureAwait(false));
        }
        catch
        {
            await target.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private sealed class HttpAuthorityUnderTest(BsyncAuthorityUnderTest target, BsyncHttpConformanceServer server) : BsyncAuthorityUnderTest
    {
        public override IBsyncAuthority<BsyncConformanceDocument> Authority => target.Authority;

        public override IBsyncPublisher<BsyncConformanceDocument>? Publisher => target.Publisher;

        public override IBsyncTransport<BsyncConformanceDocument> Connect(BsyncCallContext caller) =>
            new BsyncHttpSyncTransport<BsyncConformanceDocument>(
                server.CreateClient(caller),
                new BsyncHttpSyncTransportOptions { Collection = Collection, SchemaId = SchemaId },
                Json);

        public override Task PurgeTombstonesAsync(string scope, long throughVersion, CancellationToken cancellationToken = default) =>
            target.PurgeTombstonesAsync(scope, throughVersion, cancellationToken);

        public override Task PurgeReceiptsAsync(string scope, long throughVersion, CancellationToken cancellationToken = default) =>
            target.PurgeReceiptsAsync(scope, throughVersion, cancellationToken);

        public override Task BeginNewEpochAsync(long versionFloor, CancellationToken cancellationToken = default) =>
            target.BeginNewEpochAsync(versionFloor, cancellationToken);

        public override async ValueTask DisposeAsync()
        {
            await server.DisposeAsync().ConfigureAwait(false);
            await target.DisposeAsync().ConfigureAwait(false);
        }
    }
}
