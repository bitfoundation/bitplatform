namespace Bit.BlazorUI;

/// <summary>
/// The words of a filter builder, and of the sentence <see cref="BitDataGridFilter.Describe"/> writes a filter tree as:
/// assign a customized instance to translate or reword them. Every property defaults to the English text. A condition's
/// pattern takes the field's title as {0} and its value as {1} (and the upper bound of a range as {2}), so a language can
/// put them in its own order.
/// </summary>
public class BitFilterBuilderStrings
{
    /// <summary>The strings used when none are given.</summary>
    internal static BitFilterBuilderStrings Default { get; } = new();

    /// <summary>The word that joins the parts of a group that matches all of them.</summary>
    public string And { get; set; } = "and";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.Between"/>.</summary>
    public string BetweenFormat { get; set; } = "{0} is between {1} and {2}";

    /// <summary>The missing (null) value, as one of the values of a list.</summary>
    public string BlankValue { get; set; } = "blank";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.Contains"/>.</summary>
    public string ContainsFormat { get; set; } = "{0} contains {1}";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.DoesNotContain"/>.</summary>
    public string DoesNotContainFormat { get; set; } = "{0} doesn't contain {1}";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.EndsWith"/>.</summary>
    public string EndsWithFormat { get; set; } = "{0} ends with {1}";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.Equals"/>.</summary>
    public string EqualsFormat { get; set; } = "{0} is {1}";

    /// <summary>The false value of a yes-or-no field.</summary>
    public string False { get; set; } = "No";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.GreaterThan"/>, and a
    /// <see cref="BitDataGridFilterOperator.NotBetween"/> with no lower bound.</summary>
    public string GreaterThanFormat { get; set; } = "{0} is greater than {1}";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.GreaterThanOrEqual"/>, and a
    /// <see cref="BitDataGridFilterOperator.Between"/> with no upper bound.</summary>
    public string GreaterThanOrEqualFormat { get; set; } = "{0} is at least {1}";

    /// <summary>A group of more than one part inside another ({0}, its parts).</summary>
    public string GroupFormat { get; set; } = "({0})";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.In"/>.</summary>
    public string InFormat { get; set; } = "{0} is any of {1}";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.IsEmpty"/>.</summary>
    public string IsEmptyFormat { get; set; } = "{0} is blank";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.IsNotEmpty"/>.</summary>
    public string IsNotEmptyFormat { get; set; } = "{0} is not blank";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.LessThan"/>, and a
    /// <see cref="BitDataGridFilterOperator.NotBetween"/> with no upper bound.</summary>
    public string LessThanFormat { get; set; } = "{0} is less than {1}";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.LessThanOrEqual"/>, and a
    /// <see cref="BitDataGridFilterOperator.Between"/> with no lower bound.</summary>
    public string LessThanOrEqualFormat { get; set; } = "{0} is at most {1}";

    /// <summary>What separates the values of a list.</summary>
    public string ListSeparator { get; set; } = ", ";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.NotBetween"/>.</summary>
    public string NotBetweenFormat { get; set; } = "{0} is not between {1} and {2}";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.NotEquals"/>.</summary>
    public string NotEqualsFormat { get; set; } = "{0} is not {1}";

    /// <summary>A negated group ({0}, its parts).</summary>
    public string NotFormat { get; set; } = "not ({0})";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.NotIn"/>.</summary>
    public string NotInFormat { get; set; } = "{0} is none of {1}";

    /// <summary>The word that joins the parts of a group that matches any of them.</summary>
    public string Or { get; set; } = "or";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.StartsWith"/>.</summary>
    public string StartsWithFormat { get; set; } = "{0} starts with {1}";

    /// <summary>A text value ({0}), set apart from the words around it.</summary>
    public string TextValueFormat { get; set; } = "\u201C{0}\u201D";

    /// <summary>The true value of a yes-or-no field.</summary>
    public string True { get; set; } = "Yes";
}
