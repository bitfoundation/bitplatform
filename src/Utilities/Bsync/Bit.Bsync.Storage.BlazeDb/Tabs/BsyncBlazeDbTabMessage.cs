namespace Bit.Bsync;

/// <summary>
/// What the tabs sharing an account's BlazeDb database tell each other in multi-tab mode (one BroadcastChannel per
/// database): a follower's write for the writer tab (<see cref="Request"/>) and its answer (<see cref="Response"/>), that
/// the writer tab changed the database (<see cref="Changed"/>), and the sessions' own peer signals (<see cref="Peer"/>).
/// </summary>
/// <param name="Kind">One of the kind constants.</param>
/// <param name="From">The sending tab.</param>
internal sealed record BsyncBlazeDbTabMessage(string Kind, string From)
{
    public const string Request = "request";
    public const string Response = "response";
    public const string Changed = "changed";
    public const string Peer = "peer";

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
