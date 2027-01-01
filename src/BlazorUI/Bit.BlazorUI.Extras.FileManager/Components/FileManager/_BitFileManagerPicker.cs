namespace Bit.BlazorUI;

// The folder picker of a BitFileManager's Move to and Copy to (BL-56 §7): a dialog showing one folder's subfolders at a time,
// gone into with Enter or a click and out of with Backspace or its Up button, whose primary button moves or copies the items
// into the folder it shows.
internal sealed class _BitFileManagerPicker
{
    public _BitFileManagerPicker(BitFileManagerOperationKind kind, List<BitFileManagerItem> items, IReadOnlyList<BitFileManagerItem> path)
    {
        Kind = kind;
        Items = items;
        Path = path;
    }

    // A move or a copy, and the items it is about.
    public BitFileManagerOperationKind Kind { get; }

    public List<BitFileManagerItem> Items { get; }

    // The folder it shows, last, and the folders it is in, from the root down.
    public IReadOnlyList<BitFileManagerItem> Path { get; set; }

    public BitFileManagerItem Folder => Path[^1];

    // The subfolders of the folder shown, sorted by name; null while they are listed.
    public List<BitFileManagerItem>? Folders { get; set; }

    public string? Error { get; set; }

    // The subfolder the arrow keys are on (aria-activedescendant), or -1.
    public int Active { get; set; } = -1;

    // What its listings go by: a folder gone into cancels the listing of the one left.
    public CancellationTokenSource? Cts { get; set; }
}
