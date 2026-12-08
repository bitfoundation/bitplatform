using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSerializable(typeof(BsyncAccountDeletionJournal))]
internal partial class BsyncAccountLifecycleJson : JsonSerializerContext;
