
namespace Bit.Bsync;

/// <summary>Reason a bounded maintenance invocation stopped.</summary>
public enum BsyncMaintenanceOutcome
{
    /// <summary>Every step completed a scan. The next invocation starts a fresh cycle.</summary>
    Completed,
    /// <summary>Item/byte/page limits were reached; durable progress is available.</summary>
    RemainingWork,
    /// <summary>Another account reader, worker, maintainer or deletion owner is active.</summary>
    Busy,
    /// <summary>Host-reported urgent work takes priority.</summary>
    UrgentWork,
    /// <summary>The cooperative deadline expired; started work and resource disposal were joined.</summary>
    BudgetExpired,
    /// <summary>An indivisible unit needs a larger byte/item allowance.</summary>
    RequiresLargerBudget,
}
