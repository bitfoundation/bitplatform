
namespace Bit.Bsync;

/// <summary>The document type used by the conformance cases.</summary>
public sealed class BsyncConformanceDocument : IBsyncEntity
{
    /// <inheritdoc />
    public string Id { get; set; } = string.Empty;

    /// <inheritdoc />
    public BsyncHlcTimestamp UpdatedAt { get; set; }

    /// <inheritdoc />
    public bool Deleted { get; set; }

    /// <summary>Payload used to detect aliasing and lost updates.</summary>
    public string Title { get; set; } = string.Empty;
}
