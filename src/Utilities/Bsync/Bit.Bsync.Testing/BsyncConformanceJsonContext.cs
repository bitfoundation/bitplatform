using System.Text.Json.Serialization;

namespace Bit.Bsync;

/// <summary>Source-generated JSON metadata for <see cref="BsyncConformanceDocument"/> and its protocol messages.</summary>
[JsonSerializable(typeof(BsyncConformanceDocument))]
[JsonSerializable(typeof(BsyncPullRequest))]
[JsonSerializable(typeof(BsyncPullResult<BsyncConformanceDocument>))]
[JsonSerializable(typeof(BsyncPushRequest<BsyncConformanceDocument>))]
[JsonSerializable(typeof(BsyncPushResult<BsyncConformanceDocument>))]
public sealed partial class BsyncConformanceJsonContext : JsonSerializerContext;
