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
    /// What the viewer says above the lines when the texts differ too much to be compared in full within the MaxCost of
    /// the viewer, and part of them is shown as one changed block.
    /// </summary>
    public string Approximate { get; set; } = "Showing a simplified comparison: the texts differ too much to compare them line by line in full.";

    /// <summary>
    /// What a move to a change announces, with its number ({0}), the number of the changes ({1}) and its lines ({2}).
    /// </summary>
    public string ChangeAnnouncement { get; set; } = "Change {0} of {1}: {2}.";

    /// <summary>How many changes the summary above the lines counts ({0}), when there is more than one.</summary>
    public string ChangeCount { get; set; } = "{0} changes";

    /// <summary>What a reverted change announces, with its number ({0}).</summary>
    public string ChangeReverted { get; set; } = "Change {0} reverted.";

    /// <summary>What a change taken into the original announces, with its number ({0}).</summary>
    public string ChangeTaken { get; set; } = "Change {0} taken into the original.";

    /// <summary>
    /// What the viewer says above the lines while it compares long texts away from the render, before it draws them.
    /// </summary>
    public string Comparing { get; set; } = "Comparing...";

    /// <summary>
    /// The name of the comparison for screen readers, with the names of the original ({0}) and the modified ({1}) text,
    /// when the viewer has no AriaLabel of its own.
    /// </summary>
    public string Comparison { get; set; } = "Comparison of {0} and {1}";

    /// <summary>The name of the button of a fold that shows the next lines down from the lines above it ({0} of them).</summary>
    public string ExpandDown { get; set; } = "Show {0} more lines down";

    /// <summary>The name of the button of a fold that shows the next lines up from the lines below it ({0} of them).</summary>
    public string ExpandUp { get; set; } = "Show {0} more lines up";

    /// <summary>What the grid tells a screen reader of the keys that move between the changes.</summary>
    public string KeysHint { get; set; } = "F7 and Shift+F7 go to the next and the previous change.";

    /// <summary>What a move to a change says of the change's added line, with its number in the modified text ({0}).</summary>
    public string LineAdded { get; set; } = "line {0} added";

    /// <summary>
    /// What screen readers hear of the counts of the summary: the lines the modified text added ({0}) and removed ({1}).
    /// </summary>
    public string LineCounts { get; set; } = "{0} added, {1} removed";

    /// <summary>What a move to a change says of the change's removed line, with its number in the original text ({0}).</summary>
    public string LineRemoved { get; set; } = "line {0} removed";

    /// <summary>
    /// What a move to a change says of the change's added lines, with the numbers of the first ({0}) and the last ({1}) in
    /// the modified text.
    /// </summary>
    public string LinesAdded { get; set; } = "lines {0} to {1} added";

    /// <summary>
    /// What a move to a change says of the change's removed lines, with the numbers of the first ({0}) and the last ({1})
    /// in the original text.
    /// </summary>
    public string LinesRemoved { get; set; } = "lines {0} to {1} removed";

    /// <summary>What the modified text is called where it has no ModifiedTitle.</summary>
    public string Modified { get; set; } = "modified";

    /// <summary>The name of the button that goes to the next change.</summary>
    public string NextChange { get; set; } = "Next change";

    /// <summary>What the viewer says when the two texts are the same, unless NoChangesText says otherwise.</summary>
    public string NoChanges { get; set; } = "No changes";

    /// <summary>What follows the last line of a text that has no line break at its end, where that line changed.</summary>
    public string NoNewline { get; set; } = "No newline at end of file";

    /// <summary>How many changes the summary above the lines counts, when there is one.</summary>
    public string OneChange { get; set; } = "1 change";

    /// <summary>What the original text is called where it has no OriginalTitle.</summary>
    public string Original { get; set; } = "original";

    /// <summary>The name of the button that goes to the previous change.</summary>
    public string PreviousChange { get; set; } = "Previous change";

    /// <summary>What screen readers hear before a line the modified text removed.</summary>
    public string Removed { get; set; } = "removed";

    /// <summary>The word drawn on the button that reverts a change.</summary>
    public string Revert { get; set; } = "Revert";

    /// <summary>
    /// The name of the button that reverts a change, with its number ({0}); it starts with the word drawn on the button.
    /// </summary>
    public string RevertChange { get; set; } = "Revert change {0}";

    /// <summary>The name of the scroll bar that scrolls the lines sideways when they are inline, in one column.</summary>
    public string ScrollLinesSideways { get; set; } = "Scroll the lines sideways";

    /// <summary>
    /// The name of the scroll bar under a side, with the name of that side's text ({0}), when they are side by side.
    /// </summary>
    public string ScrollSideways { get; set; } = "Scroll {0} sideways";

    /// <summary>The name of a fold, which shows all the unchanged lines it hides ({0} of them).</summary>
    public string ShowUnchangedLines { get; set; } = "Show the {0} unchanged lines";

    /// <summary>The word drawn on the button that takes a change into the original.</summary>
    public string Take { get; set; } = "Take";

    /// <summary>
    /// The name of the button that takes a change into the original, with its number ({0}); it starts with the word drawn
    /// on the button.
    /// </summary>
    public string TakeChange { get; set; } = "Take change {0} into the original";

    /// <summary>What screen readers hear before a line both texts have.</summary>
    public string Unchanged { get; set; } = "unchanged";

    /// <summary>What a fold says of the unchanged lines it hides ({0} of them).</summary>
    public string UnchangedLines { get; set; } = "{0} unchanged lines";

    /// <summary>What a fold that was opened announces, with the number of the lines it showed ({0}).</summary>
    public string UnchangedLinesShown { get; set; } = "{0} unchanged lines shown.";

    /// <summary>What a move from the last change on to the first one adds to its announcement.</summary>
    public string WrappedToFirst { get; set; } = "Back at the first change.";

    /// <summary>What a move from the first change back to the last one adds to its announcement.</summary>
    public string WrappedToLast { get; set; } = "Back at the last change.";
}