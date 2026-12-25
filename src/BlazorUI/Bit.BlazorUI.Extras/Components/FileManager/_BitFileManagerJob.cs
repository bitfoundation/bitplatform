namespace Bit.BlazorUI;

// An operation of a BitFileManager over many items (BL-56 §7): a delete, a move or a copy, one provider call per item, with
// its progress, its Cancel, and what it did once it is over. One runs at a time.
internal sealed class _BitFileManagerJob
{
    public _BitFileManagerJob(BitFileManagerOperationKind kind, List<BitFileManagerItem> items, BitFileManagerItem? target, HashSet<string> targetChain)
    {
        Kind = kind;
        Items = items;
        Target = target;
        TargetChain = targetChain;
    }

    public BitFileManagerOperationKind Kind { get; }

    // The items it is about, as they were when it started.
    public List<BitFileManagerItem> Items { get; }

    // The folder a move or a copy goes into, and the ids of it and of every folder it is in: a folder cannot go into one of
    // them, which is refused before the provider is asked.
    public BitFileManagerItem? Target { get; }

    public HashSet<string> TargetChain { get; }

    // The folder a delete's items are in, which the result names.
    public string? FolderId { get; init; }

    // Whether it pastes a cut, which lets go of the items once they are moved.
    public bool FromCut { get; init; }

    // Whether the delete goes to the provider's trash, which its words say.
    public bool Trash { get; init; }

    public CancellationTokenSource Cts { get; } = new();

    public bool Running { get; set; } = true;

    // How many of the items it has got through, whatever came of each.
    public int Processed { get; set; }

    public List<BitFileManagerItem> Done { get; } = [];

    public List<BitFileManagerOperationFailure> Failed { get; } = [];

    public List<BitFileManagerItem> Skipped { get; } = [];

    public List<BitFileManagerItem> Canceled { get; } = [];

    // The answer to a conflict the user gave for every conflict still to come.
    public BitFileManagerConflict? Remembered { get; set; }

    // What it says once it is over, in the status bar and the live region.
    public string? Summary { get; set; }
}
