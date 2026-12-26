namespace Bit.Bsync;

/// <summary>
/// What the tabs sharing an account's BlazeDb database tell each other in multi-tab mode (one BroadcastChannel per
/// database): a follower's write for the writer tab (<see cref="Request"/>), that the writer took it up before its
/// <see cref="Deadline"/> (<see cref="Accepted"/>) and its answer (<see cref="Response"/>), that the writer tab changed the
/// database (<see cref="Changed"/>), the sessions' own peer signals (<see cref="Peer"/>), and the database's key when the
/// application shares it between tabs (<see cref="KeyRequest"/>, <see cref="KeyAnswer"/>).
/// </summary>
/// <remarks>
/// Tabs of another version of the app may share the channel: a property a tab does not know is skipped when it reads the
/// message, and a kind it does not know is ignored. A request without a <see cref="Deadline"/> (from a tab of an earlier
/// version) is applied whenever the writer gets to it, as that version expects; the writer neither accepts it nor records it.
/// </remarks>
/// <param name="Kind">One of the kind constants.</param>
/// <param name="From">The sending tab.</param>
internal sealed record BsyncBlazeDbTabMessage(string Kind, string From)
{
    public const string Request = "request";
    public const string Response = "response";
    public const string Changed = "changed";
    public const string Peer = "peer";

    /// <summary>
    /// The writer took a request up before its <see cref="Deadline"/> and is applying it: the follower waits for the
    /// answer for as long as the writer holds the lock, since the write may land.
    /// </summary>
    public const string Accepted = "accepted";

    /// <summary>
    /// A tab that opens the database asks the tabs that have it open for its key
    /// (<see cref="BsyncBlazeDbOptions.ShareEncryptionKey"/>), and one that has it open answers with <see cref="KeyAnswer"/>.
    /// </summary>
    public const string KeyRequest = "key-request";

    /// <summary>The answer to a <see cref="KeyRequest"/>, carrying <see cref="Key"/>, or none when the account has no key.</summary>
    public const string KeyAnswer = "key-answer";

    /// <summary>The database's key, in a <see cref="KeyAnswer"/> only.</summary>
    public byte[]? Key { get; init; }

    /// <summary>The tab a response is for.</summary>
    public string? To { get; init; }

    /// <summary>Pairs a request with its response.</summary>
    public string? Id { get; init; }

    /// <summary>A peer signal's collection.</summary>
    public string? Collection { get; init; }

    /// <summary>A peer signal.</summary>
    public BsyncPeerSignal Signal { get; init; }

    /// <summary>The document ids of a peer signal, when it names them.</summary>
    public string[]? Ids { get; init; }

    /// <summary>The collections a <see cref="Changed"/> message is about.</summary>
    public string[]? Collections { get; init; }

    /// <summary>
    /// When the follower stops waiting for a request's acceptance, in Unix milliseconds of the clock the tabs share: the
    /// writer refuses a request it takes up later without applying it, so a follower that heard nothing by then (and a
    /// grace for the acceptance to arrive) knows the write never lands and runs it again. Null in a request from a tab of
    /// an earlier version.
    /// </summary>
    public long? Deadline { get; init; }

    /// <summary>A request's rows.</summary>
    public BsyncBlazeDbChangeSet? Changes { get; init; }

    /// <summary>Whether the writer applied a request (false: a row had changed since the follower read it).</summary>
    public bool Ok { get; init; }

    /// <summary>
    /// Why the writer refused a request it can never apply (the tabs run incompatible versions of the app): the follower
    /// fails the write at once instead of running it again. Null for a request refused only because a row changed.
    /// </summary>
    public string? Error { get; init; }
}
