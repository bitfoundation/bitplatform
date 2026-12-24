namespace Bit.BlazorUI;

/// <summary>
/// A call a <see cref="BitFileManagerProvider"/> refused or failed, and why.
/// </summary>
/// <remarks>
/// A file manager shows the user the <see cref="UserMessage"/> when the provider wrote one, and its own words for the
/// <see cref="Kind"/> otherwise. Any other exception a provider throws is shown as a sentence of the file manager's own
/// and handed to the app, since its message may hold what the user should not see (a server path, a connection string).
/// </remarks>
public class BitFileManagerException : Exception
{
    /// <summary>
    /// A refusal or failure of the given kind.
    /// </summary>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="userMessage">A message written for the user, which a file manager shows as it is; or null for its own words for the kind.</param>
    /// <param name="existing">For a conflict: the item in the way, if known.</param>
    /// <param name="innerException">The failure that caused this one, if any.</param>
    public BitFileManagerException(BitFileManagerErrorKind kind,
                                   string? userMessage = null,
                                   BitFileManagerItem? existing = null,
                                   Exception? innerException = null)
        : base(userMessage ?? DescribeKind(kind), innerException)
    {
        Kind = kind;
        UserMessage = userMessage;
        Existing = existing;
    }



    /// <summary>
    /// Why the call failed.
    /// </summary>
    public BitFileManagerErrorKind Kind { get; }

    /// <summary>
    /// The message the provider wrote for the user, or null when it wrote none.
    /// </summary>
    public string? UserMessage { get; }

    /// <summary>
    /// For a <see cref="BitFileManagerErrorKind.Conflict"/>: the item already of that name, if the provider knows it.
    /// </summary>
    public BitFileManagerItem? Existing { get; }



    private static string DescribeKind(BitFileManagerErrorKind kind) => kind switch
    {
        BitFileManagerErrorKind.NotFound => "The item was not found.",
        BitFileManagerErrorKind.Denied => "The operation is not allowed.",
        BitFileManagerErrorKind.Conflict => "An item of that name already exists.",
        BitFileManagerErrorKind.InvalidName => "The name is not valid.",
        BitFileManagerErrorKind.InvalidTarget => "The item cannot be put into that folder.",
        BitFileManagerErrorKind.TooLarge => "The file is too large.",
        BitFileManagerErrorKind.QuotaExceeded => "There is no room left for the file.",
        BitFileManagerErrorKind.Unavailable => "The storage cannot be reached for now.",
        BitFileManagerErrorKind.NotSupported => "The operation is not supported for this item.",
        _ => "The operation failed.",
    };
}
