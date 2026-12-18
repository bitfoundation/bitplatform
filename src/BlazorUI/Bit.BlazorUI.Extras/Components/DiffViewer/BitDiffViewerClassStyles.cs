namespace Bit.BlazorUI;

public class BitDiffViewerClassStyles
{
    /// <summary>
    /// Custom CSS classes/styles for the root element of the BitDiffViewer.
    /// </summary>
    public string? Root { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the summary above the lines of the BitDiffViewer: the counts of the changes and of
    /// the added and removed lines, and the buttons that go to the previous and the next change.
    /// </summary>
    public string? Summary { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the bar of the titles above the lines of the BitDiffViewer.
    /// </summary>
    public string? Header { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the title of the original text of the BitDiffViewer.
    /// </summary>
    public string? OriginalTitle { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the title of the modified text of the BitDiffViewer.
    /// </summary>
    public string? ModifiedTitle { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for what the BitDiffViewer says above the lines when the two texts are the same.
    /// </summary>
    public string? NoChanges { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the notices the BitDiffViewer shows above the lines: that it is comparing long texts,
    /// and that the comparison it shows is a simplified one.
    /// </summary>
    public string? Notice { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for what the BitDiffViewer shows in place of the lines when both texts are empty.
    /// </summary>
    public string? Empty { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the list of the lines of the BitDiffViewer, which scrolls up and down.
    /// </summary>
    public string? List { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for every row of the BitDiffViewer: a line of each side, or of one.
    /// </summary>
    public string? Row { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for every cell of the line numbers (and the + and - markers) of the BitDiffViewer.
    /// </summary>
    public string? LineNumber { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for every cell of the text of a line of the BitDiffViewer.
    /// </summary>
    public string? Text { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for every button of a change of the BitDiffViewer (Revert and Take, as its Actions allow).
    /// </summary>
    public string? Action { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for every fold of the BitDiffViewer: the row standing for the unchanged lines it hides,
    /// with the buttons that show them again.
    /// </summary>
    public string? Fold { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for each side's scroll bar under the lines of the BitDiffViewer, which scrolls that side's
    /// text sideways.
    /// </summary>
    public string? ScrollBar { get; set; }
}