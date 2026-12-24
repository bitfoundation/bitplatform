using Bit.Bsync.Demo.Client.Models;

namespace Bit.Bsync.Demo.Client.Services;

/// <summary>Thrown by <see cref="SimulatedConnection"/> when a device is toggled offline.</summary>
public sealed class OfflineException : Exception
{
    /// <summary>Creates the exception.</summary>
    public OfflineException()
        : base("The device is offline. Local reads and writes still work; sync will resume when back online.")
    {
    }
}
