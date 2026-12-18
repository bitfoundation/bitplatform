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
    Changed,
    // The unchanged lines folded away (CollapseUnchanged), standing in one row that shows them again.
    Fold
}

// A row of a BitDiffViewer: its place among the rows, what it shows, the line of each text in it (-1 for none) and the
// change it is a line of (-1 for an unchanged one). A fold has the first line it hides of each text, and the index of its
// _BitDiffViewerFold in place of a change.
internal readonly record struct _BitDiffViewerRow(int Index, _BitDiffViewerRowKind Kind, int Original, int Modified, int Change);

// A run of unchanged lines folded away: the run it is in (by the original's index of the run's first line, which keeps what
// was shown of it), its row, the first line it hides of each text, how many it hides, and which ends of it a step reveals
// from - the top, under the lines above it, and the bottom, over the lines below it. A run at the start of the texts has
// nothing above it to grow down from, and one at their end nothing below it to grow up from.
internal readonly record struct _BitDiffViewerFold(int Run, int Row, int Original, int Modified, int Count, bool Down, bool Up);

// What a fold is asked to show: all its lines, or a step more down from its top or up from its bottom.
internal enum _BitDiffViewerExpansion : byte
{
    All,
    Down,
    Up
}