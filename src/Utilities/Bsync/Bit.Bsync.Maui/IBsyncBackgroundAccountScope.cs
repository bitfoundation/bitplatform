
namespace Bit.Bsync;

/// <summary>A fresh account lifetime. The host validates account availability, protected keys and credentials here.</summary>
public interface IBsyncBackgroundAccountScope : IAsyncDisposable
{
    /// <summary>The account.</summary>
    BsyncAccountScope Account { get; }

    /// <summary>The account's background work dispatcher.</summary>
    BsyncBackgroundWorkDispatcher Dispatcher { get; }

    /// <summary>Runs the account's work (sync, transfers) within the dispatcher's budget.</summary>
    Task<BsyncBackgroundWorkOutcome> ExecuteAsync(CancellationToken cancellationToken);
}
