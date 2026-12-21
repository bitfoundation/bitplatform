namespace Bit.Bsync;

/// <summary>
/// Which version was a feed's head when, for retention (table <c>bs_head_samples</c>). Added to the application's model by
/// <see cref="BitBsyncServerEntityFrameworkCore.AddBitBsync"/>.
/// </summary>
public sealed class BsyncHeadSampleRow
{
    /// <summary>The feed (<c>feed_id</c>).</summary>
    public long FeedId { get; set; }

    /// <summary>When the head was recorded, in Unix milliseconds (<c>recorded_at</c>).</summary>
    public long RecordedAt { get; set; }

    /// <summary>The head version (<c>version</c>).</summary>
    public long Version { get; set; }
}
