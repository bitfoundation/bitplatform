namespace Bit.BlazorUI;

// An operation of a BitFileManager over many items (BL-56 §7, §8): a delete, a move, a copy, an upload or a download, one
// provider call per item (an upload three files at a time), with its progress, its Cancel, and what it did once it is over.
// One runs at a time.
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

    // The files of an upload, one per item, in their order: the job's progress is the share of their bytes sent.
    public List<_BitFileManagerUpload>? Uploads { get; init; }

    // How many bytes of the files of an upload there are, and how many have gone.
    public long TotalBytes => Uploads?.Sum(u => u.Info.Size) ?? 0;

    public long SentBytes => Uploads?.Sum(u => Math.Min(u.Sent, u.Info.Size)) ?? 0;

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

    // The files of an upload going at once ask about their conflicts one at a time.
    public SemaphoreSlim Asking { get; } = new(1, 1);

    // What it says once it is over, in the status bar and the live region.
    public string? Summary { get; set; }
}
