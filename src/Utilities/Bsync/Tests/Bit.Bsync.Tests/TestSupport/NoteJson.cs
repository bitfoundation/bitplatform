
namespace Bit.Bsync.Tests.TestSupport;

public static class NoteJson
{
    public static readonly Func<Note, Note> Clone = BsyncDocumentCloner.Json(NoteJsonContext.Default.Note);

    public static readonly Func<Note, string> Fingerprint = BsyncDocumentCloner.JsonFingerprint(NoteJsonContext.Default.Note);

    public static BsyncInMemorySyncServerOptions<Note> ServerOptions(
        IBsyncPhysicalClock? clock = null,
        Func<BsyncCallContext, BsyncPushOperation<Note>, Note?, string?>? validator = null,
        int maxOperationsPerPush = 1000) =>
        new()
        {
            Cloner = Clone,
            Fingerprint = Fingerprint,
            PhysicalClock = clock ?? new ManualClock(1_000),
            Validator = validator,
            MaxOperationsPerPush = maxOperationsPerPush,
        };
}
