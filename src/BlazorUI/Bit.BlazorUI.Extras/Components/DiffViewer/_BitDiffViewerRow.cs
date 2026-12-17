namespace Bit.BlazorUI;

// What a row of a BitDiffViewer shows.
internal enum _BitDiffViewerRowKind : byte
{
    // A line both texts have.
    Unchanged,
    // A line of the original the modified removed: alone in its row (inline), or opposite a filler (side by side).
    Removed,
    // A line the modified added: alone in its row (inline), or opposite a filler (side by side).
    Added,
    // Side by side, a removed line opposite the added line it was paired with.
    Changed
}

// A row of a BitDiffViewer: its place among the rows, what it shows, the line of each text in it (-1 for none) and the
// change it is a line of (-1 for an unchanged one).
internal readonly record struct _BitDiffViewerRow(int Index, _BitDiffViewerRowKind Kind, int Original, int Modified, int Change);