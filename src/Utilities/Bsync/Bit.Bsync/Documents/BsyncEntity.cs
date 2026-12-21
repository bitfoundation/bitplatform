
namespace Bit.Bsync;

/// <summary>
/// A base class with the <see cref="IBsyncEntity"/> members (D4), so a document declares only its own data:
/// <c>[BsyncDocument("notes")] public partial class Note : BsyncEntity { public string Text { get; set; } = ""; }</c>.
/// </summary>
public abstract class BsyncEntity : IBsyncEntity
{
    /// <inheritdoc />
    public string Id { get; set; } = Guid.CreateVersion7().ToString("N");

    /// <inheritdoc />
    public BsyncHlcTimestamp UpdatedAt { get; set; }

    /// <inheritdoc />
    public bool Deleted { get; set; }
}
