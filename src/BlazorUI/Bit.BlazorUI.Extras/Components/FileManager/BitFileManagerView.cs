namespace Bit.BlazorUI;

/// <summary>
/// How a <see cref="BitFileManager"/> shows the items of a folder.
/// </summary>
public enum BitFileManagerView
{
    /// <summary>
    /// A row per item, under the column headers that sort them: the name, when it was last changed, its type and its size
    /// (or the app's <see cref="BitFileManager.Columns"/>).
    /// </summary>
    Details,

    /// <summary>
    /// A tile per item, as many to a row as fit: its thumbnail (or the large icon of its kind) and its name.
    /// </summary>
    Tiles
}
