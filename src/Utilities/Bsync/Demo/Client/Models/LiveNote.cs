namespace Bit.Bsync.Demo.Client.Models;

/// <summary>
/// The document of the live page: a short note every visitor of the demo shares. The browser keeps its copy in an
/// IndexedDB replica and replicates it over HTTP; the demo server keeps the feed in its SQLite database through the
/// EF Core authority. The same type serves both sides, which is all a Blazor Web App needs.
/// </summary>
public sealed class LiveNote : IBsyncEntity
{
    /// <summary>The longest text the demo server accepts: its data is public, so it stays small.</summary>
    public const int MaxTextLength = 280;

    /// <inheritdoc />
    public string Id { get; set; } = BsyncIds.NewGuid();

    /// <inheritdoc />
    public BsyncHlcTimestamp UpdatedAt { get; set; }

    /// <inheritdoc />
    public bool Deleted { get; set; }

    /// <summary>The note's text.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Whether the note is done, a second field two tabs can change independently.</summary>
    public bool Done { get; set; }

    /// <summary>A hand-written copy: no reflection, safe for trimming and AOT.</summary>
    public LiveNote Clone() => new()
    {
        Id = Id,
        UpdatedAt = UpdatedAt,
        Deleted = Deleted,
        Text = Text,
        Done = Done,
    };
}
