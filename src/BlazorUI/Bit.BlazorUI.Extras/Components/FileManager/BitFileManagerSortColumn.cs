namespace Bit.BlazorUI;

/// <summary>
/// What a <see cref="BitFileManager"/> sorts its items by. Folders always come before files, whatever the column and the
/// direction.
/// </summary>
public enum BitFileManagerSortColumn
{
    /// <summary>
    /// The name, in natural order ("file2" before "file10"), compared the way the current culture compares text, with its
    /// case ignored.
    /// </summary>
    Name,

    /// <summary>
    /// When the item was last changed; an item with no date comes first.
    /// </summary>
    Modified,

    /// <summary>
    /// The kind of the item ("Image", "PDF document"), then its name.
    /// </summary>
    Type,

    /// <summary>
    /// The size in bytes; an item whose size is not known (most folders) comes first.
    /// </summary>
    Size
}
