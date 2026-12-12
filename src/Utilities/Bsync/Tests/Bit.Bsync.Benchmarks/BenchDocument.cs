using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;
using BenchmarkDotNet.Running;
using Bit.Bsync;

/// <summary>A document of about 1 KiB (ADR-012 functional workload).</summary>
public sealed class BenchDocument : IBsyncEntity
{
    public string Id { get; set; } = string.Empty;

    public BsyncHlcTimestamp UpdatedAt { get; set; }

    public bool Deleted { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;

    public int Priority { get; set; }

    public int Category { get; set; }

    public DateTimeOffset Due { get; set; }
}
