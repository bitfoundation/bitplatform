
namespace Bit.Bsync;

/// <summary>Three-way merges this numeric member as a counter (D4; <c>BsyncThreeWayMergeOptions.Counters</c>).</summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class BsyncMergeAsCounterAttribute : Attribute;
