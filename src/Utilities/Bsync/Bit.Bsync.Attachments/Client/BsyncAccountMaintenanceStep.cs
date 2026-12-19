
namespace Bit.Bsync;

/// <summary>Named, versioned maintenance operation. Change Version when cursor meaning or behavior becomes incompatible.</summary>
/// <param name="Name">Stable portable name, unique within the plan.</param>
/// <param name="Version">Stable portable implementation version.</param>
/// <param name="ExecuteAsync">Uses only the scope's account; honors page limits, dry run and cancellation, and joins work before returning.</param>
public sealed record BsyncAccountMaintenanceStep(string Name, string Version,
    Func<BsyncAccountWorkScope, BsyncMaintenancePageRequest, CancellationToken, Task<BsyncMaintenancePageResult>> ExecuteAsync);
