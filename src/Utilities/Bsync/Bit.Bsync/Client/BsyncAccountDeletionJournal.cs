
namespace Bit.Bsync;

internal sealed record BsyncAccountDeletionJournal(int Version, string[] Resources, string[] Completed);
