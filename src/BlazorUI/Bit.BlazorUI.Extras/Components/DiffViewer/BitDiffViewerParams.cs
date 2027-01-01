using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// The parameters for <see cref="BitDiffViewer"/> component.
/// </summary>
/// <remarks>
/// What belongs here is what the diff viewers of an application agree on: how the texts are compared, laid out and folded,
/// the limits of the work, their strings and their look. The two texts, their titles and their language, what the user can
/// do with the changes (Actions) and the callback stay on the viewer.
/// </remarks>
public partial class BitDiffViewerParams : BitComponentBaseParams, IBitComponentParams
{
    /// <summary>
    /// Represents the parameter name used to identify the <see cref="BitDiffViewer"/> cascading parameters within <see cref="BitParams"/>.
    /// </summary>
    /// <remarks>
    /// This constant is typically used when referencing or accessing the BitDiffViewer value in
    /// parameterized APIs or configuration settings. Using this constant helps ensure consistency and reduces the risk
    /// of typographical errors.
    /// </remarks>
    public const string ParamName = $"{nameof(BitParams)}.{nameof(BitDiffViewer)}";



    // What BitParams reads of a params object by reflection is kept by its constructor rather than by the component
    // reading it, so the trimmer keeps it only for the params types an app creates.
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor, typeof(BitDiffViewerParams))]
    public BitDiffViewerParams() { }



    public string Name => ParamName;



    /// <summary>
    /// Custom CSS classes for different parts of the diff viewer.
    /// </summary>
    public BitDiffViewerClassStyles? Classes { get; set; }

    /// <summary>
    /// Folds the runs of unchanged lines away: a run is cut to the <see cref="ContextLines"/> next to the changes
    /// around it, and one row stands for the rest ("42 unchanged lines"), which shows them again on a click or Enter -
    /// all of them, or 20 more at a time down from the lines above it or up from the lines below it.
    /// </summary>
    public bool? CollapseUnchanged { get; set; }

    /// <summary>
    /// How many unchanged lines stay in view next to each change while <see cref="CollapseUnchanged"/> folds the rest.
    /// </summary>
    public int? ContextLines { get; set; }

    /// <summary>
    /// What the viewer shows in place of the lines when both texts are empty, in place of <see cref="EmptyText"/>.
    /// </summary>
    public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>
    /// What the viewer says in place of the lines when both texts are empty.
    /// </summary>
    public string? EmptyText { get; set; }

    /// <summary>
    /// Compares the texts with the case of their letters ignored: lines that differ only in it are unchanged.
    /// </summary>
    public bool? IgnoreCase { get; set; }

    /// <summary>
    /// The height of a line, in pixels: every row of the viewer is this high, which is what lets the list draw only the
    /// rows in view of a long comparison.
    /// </summary>
    public float? LineHeight { get; set; }

    /// <summary>
    /// Shows the line numbers of the texts beside their lines.
    /// </summary>
    public bool? LineNumbers { get; set; }

    /// <summary>
    /// How much work the comparison of the lines may do before it settles for a simpler answer (the MaxCost of
    /// <see cref="BitDiffOptions"/>): two long texts with little in common cost the most, and past the limit the rest
    /// of them is shown as one changed block, with a notice saying so.
    /// </summary>
    public long? MaxCost { get; set; }

    /// <summary>
    /// The longest text, in characters, that is highlighted: a longer side is drawn as plain text, which keeps a very
    /// large comparison quick to draw.
    /// </summary>
    public int? MaxHighlightLength { get; set; }

    /// <summary>
    /// What the viewer says above the lines when the two texts are the same under the options.
    /// </summary>
    public string? NoChangesText { get; set; }

    /// <summary>
    /// Shows the summary above the lines: how many changes there are and how many lines were added and removed, and the
    /// buttons that go to the previous and the next change (as Shift+F7 and F7 do).
    /// </summary>
    public bool? ShowSummary { get; set; }

    /// <summary>
    /// The words of the viewer, to translate or reword them.
    /// </summary>
    public BitDiffViewerStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the diff viewer.
    /// </summary>
    public BitDiffViewerClassStyles? Styles { get; set; }

    /// <summary>
    /// How the two texts are laid out: side by side, or inline in one column.
    /// </summary>
    public BitDiffView? View { get; set; }

    /// <summary>
    /// How the white space of the lines is compared: all of it (the default), or with the trailing white space, the
    /// changes in its amount, or all of it ignored, as git's --ignore-space-at-eol, -b and -w do.
    /// </summary>
    public BitDiffWhitespace? Whitespace { get; set; }

    /// <summary>
    /// Wraps the long lines at the edge of their side rather than scrolling the side sideways: a row is then as high as
    /// the longer of its two lines, and the list measures its rows as they are drawn.
    /// </summary>
    public bool? WordWrap { get; set; }



    /// <summary>
    /// Updates the properties of the specified <see cref="BitDiffViewer"/> instance with any values that have been set on
    /// this object, if those properties have not already been set on the <see cref="BitDiffViewer"/> itself.
    /// </summary>
    /// <remarks>
    /// Only properties that have a value set and have not already been set on the <paramref name="bitDiffViewer"/> will be updated.
    /// This method does not overwrite existing values on <paramref name="bitDiffViewer"/>.
    /// </remarks>
    /// <param name="bitDiffViewer">
    /// The <see cref="BitDiffViewer"/> instance whose properties will be updated. Cannot be null.
    /// </param>
    public void UpdateParameters(BitDiffViewer bitDiffViewer)
    {
        if (bitDiffViewer is null) return;

        UpdateBaseParameters(bitDiffViewer);

        if (Classes is not null)
        {
            bitDiffViewer.TakeFromCascade(nameof(Classes), Classes, static d => d.Classes, static (d, v) => d.Classes = v);
        }

        if (CollapseUnchanged.HasValue)
        {
            bitDiffViewer.TakeFromCascade(nameof(CollapseUnchanged), CollapseUnchanged.Value, static d => d.CollapseUnchanged, static (d, v) => d.CollapseUnchanged = v);
        }

        if (ContextLines.HasValue)
        {
            bitDiffViewer.TakeFromCascade(nameof(ContextLines), ContextLines.Value, static d => d.ContextLines, static (d, v) => d.ContextLines = v);
        }

        if (EmptyTemplate is not null)
        {
            bitDiffViewer.TakeFromCascade(nameof(EmptyTemplate), EmptyTemplate, static d => d.EmptyTemplate, static (d, v) => d.EmptyTemplate = v);
        }

        if (EmptyText.HasValue())
        {
            bitDiffViewer.TakeFromCascade(nameof(EmptyText), EmptyText, static d => d.EmptyText, static (d, v) => d.EmptyText = v);
        }

        if (IgnoreCase.HasValue)
        {
            bitDiffViewer.TakeFromCascade(nameof(IgnoreCase), IgnoreCase.Value, static d => d.IgnoreCase, static (d, v) => d.IgnoreCase = v);
        }

        if (LineHeight.HasValue)
        {
            bitDiffViewer.TakeFromCascade(nameof(LineHeight), LineHeight.Value, static d => d.LineHeight, static (d, v) => d.LineHeight = v);
        }

        if (LineNumbers.HasValue)
        {
            bitDiffViewer.TakeFromCascade(nameof(LineNumbers), LineNumbers.Value, static d => d.LineNumbers, static (d, v) => d.LineNumbers = v);
        }

        if (MaxCost.HasValue)
        {
            bitDiffViewer.TakeFromCascade(nameof(MaxCost), MaxCost.Value, static d => d.MaxCost, static (d, v) => d.MaxCost = v);
        }

        if (MaxHighlightLength.HasValue)
        {
            bitDiffViewer.TakeFromCascade(nameof(MaxHighlightLength), MaxHighlightLength.Value, static d => d.MaxHighlightLength, static (d, v) => d.MaxHighlightLength = v);
        }

        if (NoChangesText.HasValue())
        {
            bitDiffViewer.TakeFromCascade(nameof(NoChangesText), NoChangesText, static d => d.NoChangesText, static (d, v) => d.NoChangesText = v);
        }

        if (ShowSummary.HasValue)
        {
            bitDiffViewer.TakeFromCascade(nameof(ShowSummary), ShowSummary.Value, static d => d.ShowSummary, static (d, v) => d.ShowSummary = v);
        }

        if (Strings is not null)
        {
            bitDiffViewer.TakeFromCascade(nameof(Strings), Strings, static d => d.Strings, static (d, v) => d.Strings = v);
        }

        if (Styles is not null)
        {
            bitDiffViewer.TakeFromCascade(nameof(Styles), Styles, static d => d.Styles, static (d, v) => d.Styles = v);
        }

        if (View.HasValue)
        {
            bitDiffViewer.TakeFromCascade(nameof(View), View.Value, static d => d.View, static (d, v) => d.View = v);
        }

        if (Whitespace.HasValue)
        {
            bitDiffViewer.TakeFromCascade(nameof(Whitespace), Whitespace.Value, static d => d.Whitespace, static (d, v) => d.Whitespace = v);
        }

        if (WordWrap.HasValue)
        {
            bitDiffViewer.TakeFromCascade(nameof(WordWrap), WordWrap.Value, static d => d.WordWrap, static (d, v) => d.WordWrap = v);
        }
    }
}
