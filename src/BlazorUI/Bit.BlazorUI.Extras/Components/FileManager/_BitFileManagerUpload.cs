namespace Bit.BlazorUI;

// A file of an upload of a BitFileManager (BL-56 §8): picked, dropped or pasted into one of the file manager's hidden file
// inputs, which still holds it to be read, with the folders of its path in what was picked (a folder upload) to be made
// first, and how many of its bytes have gone so far: the stream read, the provider and the browser all report it here.
internal sealed class _BitFileManagerUpload : IProgress<long>
{
    private long _sent;

    public _BitFileManagerUpload(BitFileInput input, BitFileInputInfo info, BitFileManagerItem item, string[] folders)
    {
        Input = input;
        Info = info;
        Item = item;
        Folders = folders;
    }

    // The input that holds the file, and what it says of it.
    public BitFileInput Input { get; }

    public BitFileInputInfo Info { get; }

    // The file as the browser describes it, which the operation's events and its result name it by: its path in what was
    // picked as the id, which is no provider's, and the folder it goes into.
    public BitFileManagerItem Item { get; }

    // The names of the folders it is in, inside what was picked or dropped: made, or found, before it is sent.
    public string[] Folders { get; }

    // How many of its bytes have gone, read off the stream or told by the provider or the browser - on any thread.
    public long Sent => Interlocked.Read(ref _sent);

    public void Report(long sent)
    {
        long seen;
        do
        {
            seen = Interlocked.Read(ref _sent);
            if (sent <= seen) return;
        }
        while (Interlocked.CompareExchange(ref _sent, sent, seen) != seen);
    }

    public void Reset() => Interlocked.Exchange(ref _sent, 0);
}
