namespace Bit.Bsync;

/// <summary>What an <see cref="IBsyncPublisher{TDocument}"/> call changed.</summary>
/// <param name="Written">Documents created or changed (each got a new version).</param>
/// <param name="Unchanged">Documents whose content equalled the stored one (no new version).</param>
/// <param name="Deleted">Documents replaced by tombstones.</param>
public sealed record BsyncPublishResult(int Written, int Unchanged, int Deleted)
{
    /// <summary>Nothing changed.</summary>
    public static BsyncPublishResult None { get; } = new(0, 0, 0);

    /// <summary>Adds two results.</summary>
    public BsyncPublishResult Add(BsyncPublishResult other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return new(Written + other.Written, Unchanged + other.Unchanged, Deleted + other.Deleted);
    }
}
