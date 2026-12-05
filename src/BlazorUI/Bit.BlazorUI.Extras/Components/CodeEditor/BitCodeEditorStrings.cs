namespace Bit.BlazorUI;

/// <summary>
/// The words of <see cref="BitCodeEditor"/> that screen readers read out, in English by default.
/// </summary>
public class BitCodeEditorStrings
{
    /// <summary>The name of the editor when it has no Label or AriaLabel.</summary>
    public string Editor { get; set; } = "Code editor";

    /// <summary>The description of the editor, with the name of its language ({0}).</summary>
    public string LanguageDescription { get; set; } = "{0} code";

    /// <summary>How to leave the editor while Tab indents, part of its description.</summary>
    public string TabHint { get; set; } = "Tab indents. Press Escape, then Tab, to move on.";

    /// <summary>The name of the search panel.</summary>
    public string Search { get; set; } = "Find and replace";

    /// <summary>The label of the box the text to find is typed into.</summary>
    public string Find { get; set; } = "Find";

    /// <summary>The label of the box the replacement is typed into.</summary>
    public string Replace { get; set; } = "Replace";

    /// <summary>The button that shows or hides the replace box.</summary>
    public string ToggleReplace { get; set; } = "Toggle replace";

    /// <summary>The toggle that tells upper and lower case apart.</summary>
    public string MatchCase { get; set; } = "Match case";

    /// <summary>The toggle that matches whole words only.</summary>
    public string WholeWord { get; set; } = "Match whole word";

    /// <summary>The toggle that reads the text to find as a regular expression.</summary>
    public string RegularExpression { get; set; } = "Use regular expression";

    /// <summary>The button that selects the previous match.</summary>
    public string PreviousMatch { get; set; } = "Previous match";

    /// <summary>The button that selects the next match.</summary>
    public string NextMatch { get; set; } = "Next match";

    /// <summary>The button that replaces the selected match.</summary>
    public string ReplaceOne { get; set; } = "Replace";

    /// <summary>The button that replaces every match.</summary>
    public string ReplaceAll { get; set; } = "Replace all";

    /// <summary>The button that closes the search panel.</summary>
    public string CloseSearch { get; set; } = "Close";

    /// <summary>Where the selected match stands, with its position ({0}) and the number of matches ({1}).</summary>
    public string MatchCount { get; set; } = "{0} of {1}";

    /// <summary>What the search panel says when nothing matches.</summary>
    public string NoMatches { get; set; } = "No results";

    /// <summary>What the search panel says when the regular expression is not valid.</summary>
    public string InvalidPattern { get; set; } = "Invalid expression";
}
