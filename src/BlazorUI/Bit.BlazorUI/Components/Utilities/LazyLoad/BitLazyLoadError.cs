namespace Bit.BlazorUI;

/// <summary>
/// What went wrong while a <see cref="BitLazyLoad"/> loaded its assemblies, handed to its <see cref="BitLazyLoad.ErrorTemplate"/>.
/// </summary>
public sealed class BitLazyLoadError
{
    private readonly Func<Task> _retry;



    internal BitLazyLoadError(Exception exception, Func<Task> retry)
    {
        Exception = exception;
        _retry = retry;
    }



    /// <summary>
    /// What the load failed with, such as the network error of the download.
    /// </summary>
    public Exception Exception { get; }



    /// <summary>
    /// Loads the assemblies again, showing <see cref="BitLazyLoad.LoadingTemplate"/> meanwhile.
    /// </summary>
    public Task RetryAsync() => _retry();
}
