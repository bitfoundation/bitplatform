namespace Bit.BlazorUI;

/// <summary>
/// A call to the provider of a <see cref="BitFileManager"/> that failed, as its OnError reports it: the operation, the
/// item it was made for, what the provider threw, and the words the user was shown for it.
/// </summary>
public class BitFileManagerErrorEventArgs
{
    internal BitFileManagerErrorEventArgs(BitFileManagerOperationKind operation, string? id, Exception exception, string message)
    {
        Operation = operation;
        Id = id;
        Exception = exception;
        Message = message;
    }

    /// <summary>
    /// What the file manager asked the provider to do: read a folder (<see cref="BitFileManagerOperationKind.Read"/>) or
    /// list it (<see cref="BitFileManagerOperationKind.List"/>), and from the later stages the changes.
    /// </summary>
    public BitFileManagerOperationKind Operation { get; }

    /// <summary>
    /// The id of the item the call was made for, or null for the root asked of the provider.
    /// </summary>
    public string? Id { get; }

    /// <summary>
    /// What the provider threw: a <see cref="BitFileManagerException"/> for a refusal it meant, or any other exception,
    /// whose own message the user is never shown (it can hold a server's path or a connection string).
    /// </summary>
    public Exception Exception { get; }

    /// <summary>
    /// What the user was shown: the <see cref="BitFileManagerException.UserMessage"/> the provider wrote, or the file
    /// manager's own words for the kind of the error.
    /// </summary>
    public string Message { get; }
}
