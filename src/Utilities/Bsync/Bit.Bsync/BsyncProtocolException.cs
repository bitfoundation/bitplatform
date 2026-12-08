namespace Bit.Bsync;

/// <summary>
/// Thrown when a peer violates the replication protocol (for example a push response that reports an
/// unknown or duplicated operation, or a pull page that does not advance). The engine raises it before
/// applying any part of the offending message, so local state is left unchanged.
/// </summary>
public class BsyncProtocolException : Exception
{
    /// <summary>Creates the exception.</summary>
    public BsyncProtocolException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with an inner cause.</summary>
    public BsyncProtocolException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
