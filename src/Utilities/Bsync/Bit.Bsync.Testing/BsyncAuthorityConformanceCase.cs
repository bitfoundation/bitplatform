namespace Bit.Bsync;

/// <summary>One authority conformance case.</summary>
/// <param name="Name">Stable name, including the invariant ids it checks.</param>
/// <param name="Requires">The optional capabilities the case needs (<see cref="BsyncAuthorityCapabilities.None"/> for core cases).</param>
/// <param name="RunAsync">Runs the case against authorities created by the driver.</param>
public sealed record BsyncAuthorityConformanceCase(string Name, BsyncAuthorityCapabilities Requires, Func<IBsyncAuthorityConformanceDriver, Task> RunAsync)
{
    /// <inheritdoc />
    public override string ToString() => Name;
}
