namespace Bit.BlazorUI;

/// <summary>
/// A file to upload into a folder (<see cref="BitFileManagerProvider.UploadAsync"/>), or to ask an upload target for
/// (<see cref="BitFileManagerProvider.GetUploadTargetAsync"/>, where there is no <see cref="Content"/> yet).
/// </summary>
/// <remarks>
/// Everything here comes from the browser: the name and the size are what the user's file says of itself, and the
/// content may hold anything. A provider checks the name against its store's rules and the content's size as it reads it.
/// </remarks>
public sealed class BitFileManagerUpload
{
    /// <summary>
    /// The <see cref="BitFileManagerItem.Id"/> of the folder to upload into.
    /// </summary>
    public required string FolderId { get; init; }

    /// <summary>
    /// The file's name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The file's size in bytes, as the browser reported it.
    /// </summary>
    public long Size { get; init; }

    /// <summary>
    /// The file's media type, as the browser reported it, if it did.
    /// </summary>
    public string? ContentType { get; init; }

    /// <summary>
    /// When the file was last changed, as the browser reported it, if it did.
    /// </summary>
    public DateTimeOffset? Modified { get; init; }

    /// <summary>
    /// The file's content, read as the provider reads it. Null when an upload target is asked for. The file manager
    /// disposes it once the call is over.
    /// </summary>
    public Stream? Content { get; init; }

    /// <summary>
    /// What to do when the folder already holds an item of that name. Defaults to <see cref="BitFileManagerConflict.Fail"/>.
    /// </summary>
    public BitFileManagerConflict Conflict { get; init; } = BitFileManagerConflict.Fail;

    /// <summary>
    /// For a <see cref="BitFileManagerConflict.Replace"/>: the only item it may replace, as the user was shown it, any
    /// other one in the way being a conflict. Null, the default, replaces whichever item is there.
    /// </summary>
    public BitFileManagerItem? Existing { get; init; }

    /// <summary>
    /// Where the provider reports how many bytes of the content it has taken so far, if it can.
    /// </summary>
    public IProgress<long>? Progress { get; init; }
}
