
namespace Bit.Bsync;

/// <summary>A fresh, resource-locked account lifetime; never return a scope for a deleted or unavailable account.</summary>
public interface IBsyncBackgroundDownloadScope : IAsyncDisposable
{
    /// <summary>The account.</summary>
    BsyncAccountScope Account { get; }

    /// <summary>The account's blob cache, which imports verified downloads.</summary>
    BsyncManagedBlobCache Cache { get; }
}
