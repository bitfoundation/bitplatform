using System.Text.Json.Serialization;

namespace Bit.Bsync.Tests.TestSupport;

/// <summary>Source-generated JSON metadata so tests exercise the trim/AOT-safe code paths.</summary>
[JsonSerializable(typeof(Note))]
[JsonSerializable(typeof(BsyncPullRequest))]
[JsonSerializable(typeof(BsyncPullResult<Note>))]
[JsonSerializable(typeof(BsyncPushRequest<Note>))]
[JsonSerializable(typeof(BsyncPushResult<Note>))]
public sealed partial class NoteJsonContext : JsonSerializerContext;
