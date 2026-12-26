namespace Bit.BlazorUI;

// A folder of a BitFileManager's folder tree (BL-56 §5, §11): its subfolders are listed the first time it is expanded, or
// taken from the listing of the folder when the list shows it, and a folder whose listing came back empty has no expander.
internal sealed class _BitFileManagerNode
{
    public _BitFileManagerNode(BitFileManagerItem item, _BitFileManagerNode? parent)
    {
        Item = item;
        Parent = parent;
    }

    // The folder, as last read: a listing that returns a newer instance of it takes the older one's place.
    public BitFileManagerItem Item { get; set; }

    public _BitFileManagerNode? Parent { get; }

    // Its subfolders, sorted by name; null until they are listed.
    public List<_BitFileManagerNode>? Children { get; set; }

    // The subfolders its last listing returned, the ones the app's Filter leaves out of the Children included, so another
    // Filter is applied without listing them again.
    public List<BitFileManagerItem>? Folders { get; set; }

    // Moves when what a listing of the tree's own still returns is out of date: the list listed the folder meanwhile, or the
    // folder is gone from the tree.
    public int Revision { get; set; }

    public bool Expanded { get; set; }

    // Whether its subfolders are being listed (aria-busy), and that listing, which a second expand waits for.
    public bool Loading { get; set; }

    public Task? Listing { get; set; }

    // Which listing of its subfolders is the latest: one that another took the place of leaves the two above alone.
    public int ListingVersion { get; set; }

    // Where it is in the tree as it is drawn: its row, in the drawing it was last in (Generation; an older one means it is
    // not drawn), its depth from 1 (the root), how many folders share its parent, and its place among them, from 1.
    public int Row { get; set; } = -1;

    public int Generation { get; set; } = -1;

    public int Level { get; set; }

    public int SetSize { get; set; }

    public int PosInSet { get; set; }

    // Whether it may have subfolders: until they are listed, as long as the provider does not say it has none.
    public bool CanExpand => Children is null ? Item.HasFolders is not false : Children.Count > 0;

    // Its handlers, made once, so a render hands the very same values to its element.
    public EventCallback<MouseEventArgs> OnClick { get; set; }

    public EventCallback<MouseEventArgs> OnToggle { get; set; }

    public EventCallback<KeyboardEventArgs> OnKeyDown { get; set; }
}
