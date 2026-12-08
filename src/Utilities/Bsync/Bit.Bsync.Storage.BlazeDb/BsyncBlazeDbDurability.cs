namespace Bit.Bsync;

/// <summary>When a <see cref="BsyncBlazeDbLocalStore{TDocument}"/> acknowledges a write.</summary>
public enum BsyncBlazeDbDurability
{
    /// <summary>
    /// After BlazeDb has flushed the commit to storage (<c>BlazeDbDatabase.FlushAsync</c>): an acknowledged write survives
    /// the process, the tab or the device being killed, subject to the storage honouring its flushes. A flush that fails
    /// takes the write back, so a write that throws was not committed. Default.
    /// </summary>
    Flushed = 0,

    /// <summary>
    /// As soon as the commit is in memory; BlazeDb's background flusher writes it to storage within its
    /// <c>FlushInterval</c> (100 ms by default). Faster, especially on OPFS and IndexedDB, where each flush rewrites the
    /// log file, but a crash, a closed tab or a reload in that interval loses the latest acknowledged writes (whole
    /// commits, never part of one).
    /// </summary>
    Background = 1,
}
