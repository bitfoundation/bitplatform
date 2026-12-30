namespace Bit.BlazorUI;

/// <summary>
/// An item an operation of a <see cref="BitFileManager"/> failed for, and why.
/// </summary>
public class BitFileManagerOperationFailure
{
    internal BitFileManagerOperationFailure(BitFileManagerItem item, Exception exception, string message)
    {
        Item = item;
        Exception = exception;
        Message = message;
    }



    /// <summary>
    /// The failure: a <see cref="BitFileManagerException"/> the provider threw, or any other exception, whose message is
    /// the app's alone.
    /// </summary>
    public Exception Exception { get; }

    /// <summary>
    /// The item the operation failed for.
    /// </summary>
    public BitFileManagerItem Item { get; }

    /// <summary>
    /// The words the user was shown: the provider's <see cref="BitFileManagerException.UserMessage"/>, or the file manager's
    /// own for its kind.
    /// </summary>
    public string Message { get; }
}
