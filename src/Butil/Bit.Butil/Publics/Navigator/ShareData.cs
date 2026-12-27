namespace Bit.Butil;

/// <summary>
/// What the native share sheet is handed. At least one of the three has to be set; a member left null is
/// not sent. A URL that can't be parsed, or whose scheme can't be shared (e.g. <c>javascript:</c>), makes
/// the whole call fail rather than being dropped.
/// <br/>
/// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/share">Navigator.share()</see>
/// </summary>
public class ShareData
{
    // files?: File[];

    /// <summary>The body text to share.</summary>
    public string? Text { get; set; }

    /// <summary>The title to share.</summary>
    public string? Title { get; set; }

    /// <summary>
    /// The URL to share. Give it as an absolute one: anything else is resolved against the page's base URL
    /// instead of failing, so <c>"bitplatform.dev"</c> without its <c>https://</c> shares a wrong link into this site.
    /// </summary>
    public string? Url { get; set; }
}
