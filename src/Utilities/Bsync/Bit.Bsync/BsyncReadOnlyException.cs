namespace Bit.Bsync;

/// <summary>A local write was attempted on a <see cref="BsyncMode.PullOnly"/> replica. Nothing was stored or queued.</summary>
public sealed class BsyncReadOnlyException : InvalidOperationException
{
    /// <summary>Creates the exception.</summary>
    public BsyncReadOnlyException()
        : base("This collection is pull-only: it replicates server data and accepts no local writes.")
    {
    }
}
