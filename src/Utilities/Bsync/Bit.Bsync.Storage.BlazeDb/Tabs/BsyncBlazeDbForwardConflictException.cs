namespace Bit.Bsync;

/// <summary>
/// Multi-tab mode: the writer tab did not apply a follower's write (a row changed since the follower read it, or the
/// writer changed): the follower runs the write again on fresh state (<see cref="BsyncBlazeDbTabStore{TDocument}"/>).
/// </summary>
internal sealed class BsyncBlazeDbForwardConflictException() : Exception("The writer tab did not apply the write; it runs again on fresh state.");
