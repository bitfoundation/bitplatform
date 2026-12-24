
namespace Bit.Bsync;

/// <summary>Outcome of scheduling or executing bounded account work.</summary>
public enum BsyncBackgroundWorkOutcome
{
    /// <summary>The host accepted scheduling; this is not execution evidence.</summary>
    Scheduled,
    /// <summary>All requested work was completed.</summary>
    Completed,
    /// <summary>More work remains, including a competing execution owner.</summary>
    RemainingWork,
    /// <summary>The host declined/delayed execution.</summary>
    DeferredByHost,
    /// <summary>Valid network credentials are not available.</summary>
    CredentialsUnavailable,
    /// <summary>Local keys are locked/unavailable.</summary>
    KeyUnavailable,
    /// <summary>The host cannot satisfy the requested capability.</summary>
    Unsupported,
    /// <summary>Execution was canceled; durable work is preserved.</summary>
    Canceled,
    /// <summary>Execution failed; durable work is preserved.</summary>
    Failed,
}
