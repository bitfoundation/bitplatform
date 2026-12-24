namespace Bit.BlazorUI;

/// <summary>
/// Why a <see cref="BitFileManagerProvider"/> refused or failed a call, as a <see cref="BitFileManagerException"/> says.
/// A file manager words each kind for the user, and offers to retry only what may succeed when tried again.
/// </summary>
public enum BitFileManagerErrorKind
{
    /// <summary>
    /// Any other failure.
    /// </summary>
    Other,

    /// <summary>
    /// The item or folder is not there (any more).
    /// </summary>
    NotFound,

    /// <summary>
    /// The user may not do this. A file manager never retries it.
    /// </summary>
    Denied,

    /// <summary>
    /// The folder already holds an item of that name, which <see cref="BitFileManagerException.Existing"/> is when the
    /// provider knows it.
    /// </summary>
    Conflict,

    /// <summary>
    /// The name is not one the store takes: empty, too long, or holding a character it does not allow.
    /// </summary>
    InvalidName,

    /// <summary>
    /// The folder to move or copy into cannot take the item: it is not a folder, or it is the item itself or one of the
    /// folders inside it.
    /// </summary>
    InvalidTarget,

    /// <summary>
    /// The file is larger than the store takes.
    /// </summary>
    TooLarge,

    /// <summary>
    /// The store has no room left for it.
    /// </summary>
    QuotaExceeded,

    /// <summary>
    /// The store cannot be reached for now (offline, busy, timed out). Trying again later may succeed.
    /// </summary>
    Unavailable,

    /// <summary>
    /// The provider cannot do this with this item, although it can do it with others (a folder has no content to
    /// download).
    /// </summary>
    NotSupported,
}
