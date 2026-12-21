
namespace Bit.Bsync;

/// <summary>Options for <see cref="BsyncHttpSyncTransport{TDocument}"/>.</summary>
public sealed class BsyncHttpSyncTransportOptions
{
    /// <summary>The collection name used in the endpoint path.</summary>
    public required string Collection { get; init; }

    /// <summary>
    /// The application's schema identifier for this collection, sent as <c>Bsync-Schema</c>. The server
    /// refuses requests from schemas it does not support (<c>upgrade-required</c>).
    /// </summary>
    public required string SchemaId { get; init; }

    /// <summary>Path prefix of the endpoints, relative to <see cref="HttpClient.BaseAddress"/>. Default <c>sync</c>.</summary>
    public string BasePath { get; init; } = "sync";

    /// <summary>Per-request timeout. A timed-out push has an unknown outcome and is retried. Default 30 seconds.</summary>
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Shared by the transports of one account's collections in a server group: their pulls go in one request when the
    /// server offers <c>pull-batch</c> (task C3). <see langword="null"/>: each collection pulls on its own.
    /// </summary>
    public BsyncHttpPullBatch? PullBatch { get; init; }

    /// <summary>
    /// The account the transport replicates for, or <see langword="null"/>. When set, every request carries it in
    /// <see cref="HttpRequestMessage.Options"/> under <see cref="AccountOption"/>, so a handler shared by every account
    /// attaches that account's credentials (or refuses to send without them) instead of whichever account is signed in
    /// now (I24). The client builder sets it.
    /// </summary>
    public string? Account { get; init; }

    /// <summary>
    /// The request option that names the account a request replicates for (<see cref="Account"/>,
    /// <see cref="BsyncHttpPullBatch.Account"/> and the multiplexed hint stream of <see cref="BsyncHttpSyncHints"/>).
    /// </summary>
    public static HttpRequestOptionsKey<string> AccountOption { get; } = new("Bit.Bsync.Account");

    /// <summary>Names <paramref name="account"/> on <paramref name="request"/> (<see cref="AccountOption"/>), if there is one.</summary>
    internal static void Stamp(HttpRequestMessage request, string? account)
    {
        if (account is not null)
        {
            request.Options.Set(AccountOption, account);
        }
    }
}
