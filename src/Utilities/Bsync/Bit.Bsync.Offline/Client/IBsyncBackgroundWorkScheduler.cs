
namespace Bit.Bsync;

/// <summary>A platform adapter schedules a unique account job. It must not use the UI's live service scope.</summary>
public interface IBsyncBackgroundWorkScheduler
{
    /// <summary>Supported constraints/execution model.</summary>
    BsyncBackgroundCapabilities Capabilities { get; }
    /// <summary>Schedules/coalesces a request; Scheduled does not mean it ran.</summary>
    Task<BsyncBackgroundWorkOutcome> ScheduleAsync(BsyncBackgroundWorkRequest request, CancellationToken cancellationToken = default);
}
