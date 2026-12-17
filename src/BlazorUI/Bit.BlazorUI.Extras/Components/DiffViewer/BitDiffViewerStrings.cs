namespace Bit.BlazorUI;

/// <summary>
/// The words of a <see cref="BitDiffViewer"/>: assign a customized instance to the viewer's
/// <see cref="BitDiffViewer.Strings"/> to translate or reword them. Every property defaults to the English text.
/// </summary>
public class BitDiffViewerStrings
{
    /// <summary>The strings a viewer uses when it is given none.</summary>
    internal static BitDiffViewerStrings Default { get; } = new();

    /// <summary>What screen readers hear before a line the modified text added.</summary>
    public string Added { get; set; } = "added";

    /// <summary>
    /// The name of the comparison for screen readers, with the names of the original ({0}) and the modified ({1}) text,
    /// when the viewer has no AriaLabel of its own.
    /// </summary>
    public string Comparison { get; set; } = "Comparison of {0} and {1}";

    /// <summary>What the modified text is called where it has no ModifiedTitle.</summary>
    public string Modified { get; set; } = "modified";

    /// <summary>What the viewer says when the two texts are the same, unless NoChangesText says otherwise.</summary>
    public string NoChanges { get; set; } = "No changes";

    /// <summary>What follows the last line of a text that has no line break at its end, where that line changed.</summary>
    public string NoNewline { get; set; } = "No newline at end of file";

    /// <summary>What the original text is called where it has no OriginalTitle.</summary>
    public string Original { get; set; } = "original";

    /// <summary>What screen readers hear before a line the modified text removed.</summary>
    public string Removed { get; set; } = "removed";

    /// <summary>The name of the scroll bar that scrolls the lines sideways when they are inline, in one column.</summary>
    public string ScrollLinesSideways { get; set; } = "Scroll the lines sideways";

    /// <summary>
    /// The name of the scroll bar under a side, with the name of that side's text ({0}), when they are side by side.
    /// </summary>
    public string ScrollSideways { get; set; } = "Scroll {0} sideways";

    /// <summary>What screen readers hear before a line both texts have.</summary>
    public string Unchanged { get; set; } = "unchanged";
}