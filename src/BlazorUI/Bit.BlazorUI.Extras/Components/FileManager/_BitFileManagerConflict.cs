namespace Bit.BlazorUI;

// The question a BitFileManager asks when an item moved or copied has the name of one already where it goes (BL-56 §3, §7):
// Replace, Keep both or Skip, with "Do this for the next N conflicts". Closing the dialog cancels the operation.
internal sealed class _BitFileManagerConflict
{
    public _BitFileManagerConflict(BitFileManagerItem item, BitFileManagerItem target, int remaining)
    {
        Item = item;
        Target = target;
        Remaining = remaining;
    }

    // The item moved or copied, and the folder it goes into.
    public BitFileManagerItem Item { get; }

    public BitFileManagerItem Target { get; }

    // How many items are still to come after this one, which the answer can be given for too.
    public int Remaining { get; }

    public bool ApplyToNext { get; set; }

    // The answer, or null when the dialog was closed.
    public TaskCompletionSource<BitFileManagerConflict?> Answer { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
}
