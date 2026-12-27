namespace Bit.BlazorUI;

/// <summary>
/// The words of a filter builder, and of the sentence <see cref="BitDataGridFilter.Describe"/> writes a filter tree as:
/// assign a customized instance to translate or reword them. Every property defaults to the English text. The builder
/// draws its words again when it is given another instance, not when this one is changed in place. A condition's
/// pattern takes the field's title as {0} and its value as {1} (and the upper bound of a range as {2}), so a language can
/// put them in its own order.
/// </summary>
public class BitFilterBuilderStrings
{
    /// <summary>The strings used when none are given.</summary>
    internal static BitFilterBuilderStrings Default { get; } = new();

    /// <summary>Fills in one of the words, the English one where this is no valid format: a stray brace in a translation is a
    /// typo, not a reason to throw.</summary>
    internal string Format(IFormatProvider culture, Func<BitFilterBuilderStrings, string> format, params object?[] args)
    {
        try
        {
            return string.Format(culture, format(this), args);
        }
        catch (FormatException)
        {
            return string.Format(culture, format(Default), args);
        }
    }

    /// <summary>The button that adds a condition to a group.</summary>
    public string AddCondition { get; set; } = "Add condition";

    /// <summary>The button that adds a group inside a group.</summary>
    public string AddGroup { get; set; } = "Add group";

    /// <summary>A <see cref="BitDataGridFilterOperator.GreaterThan"/> condition on a date, and a
    /// <see cref="BitDataGridFilterOperator.NotBetween"/> with no lower bound.</summary>
    public string AfterFormat { get; set; } = "{0} is after {1}";

    /// <summary>The choice of a group that matches when all of its parts do.</summary>
    public string All { get; set; } = "All";

    /// <summary>What screen readers call a group that matches when all of its parts do.</summary>
    public string AllLabel { get; set; } = "All of the following conditions";

    /// <summary>The word that joins the parts of a group that matches all of them.</summary>
    public string And { get; set; } = "and";

    /// <summary>The choice of a group that matches when any of its parts does.</summary>
    public string Any { get; set; } = "Any";

    /// <summary>What screen readers call a group that matches when any of its parts does.</summary>
    public string AnyLabel { get; set; } = "Any of the following conditions";

    /// <summary>A <see cref="BitDataGridFilterOperator.LessThan"/> condition on a date, and a
    /// <see cref="BitDataGridFilterOperator.NotBetween"/> with no upper bound.</summary>
    public string BeforeFormat { get; set; } = "{0} is before {1}";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.Between"/>.</summary>
    public string BetweenFormat { get; set; } = "{0} is between {1} and {2}";

    /// <summary>The missing (null) value, as one of the values of a list.</summary>
    public string BlankValue { get; set; } = "blank";

    /// <summary>Said when every condition was removed at once.</summary>
    public string Cleared { get; set; } = "All conditions removed";

    /// <summary>Said when a condition was added.</summary>
    public string ConditionAdded { get; set; } = "Condition added";

    /// <summary>What screen readers call a condition: its place ({0}) among its group's conditions ({1}).</summary>
    public string ConditionLabelFormat { get; set; } = "Condition {0} of {1}";

    /// <summary>Said when a condition was removed.</summary>
    public string ConditionRemoved { get; set; } = "Condition removed";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.Contains"/>.</summary>
    public string ContainsFormat { get; set; } = "{0} contains {1}";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.DoesNotContain"/>.</summary>
    public string DoesNotContainFormat { get; set; } = "{0} doesn't contain {1}";

    /// <summary>Shown when there are no conditions, unless the builder has an EmptyText or an EmptyTemplate. Defaults
    /// to
    /// <see cref="BitStrings.NoItemsFound"/>, read from <see cref="BitStrings.Current"/> each time it is shown until
    /// a text
    /// of its own is set.</summary>
    public string EmptyText { get => _emptyText ?? BitStrings.Current.NoItemsFound; set => _emptyText = value; }
    private string? _emptyText;

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.EndsWith"/>.</summary>
    public string EndsWithFormat { get; set; } = "{0} ends with {1}";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.Equals"/>.</summary>
    public string EqualsFormat { get; set; } = "{0} is {1}";

    /// <summary>The false value of a yes-or-no field.</summary>
    public string False { get; set; } = "No";

    /// <summary>What screen readers call the field picker of a condition.</summary>
    public string FieldLabel { get; set; } = "Field";

    /// <summary>The field picker of a condition that has no field yet.</summary>
    public string FieldPlaceholder { get; set; } = "Choose a field";

    /// <summary>The search box of the field picker, shown when there are many fields.</summary>
    public string FieldSearchPlaceholder { get; set; } = "Search fields";

    /// <summary>What screen readers call the editor of the lower bound of a range.</summary>
    public string FromLabel { get; set; } = "From";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.GreaterThan"/>, and a
    /// <see cref="BitDataGridFilterOperator.NotBetween"/> with no lower bound.</summary>
    public string GreaterThanFormat { get; set; } = "{0} is greater than {1}";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.GreaterThanOrEqual"/>, and a
    /// <see cref="BitDataGridFilterOperator.Between"/> with no upper bound.</summary>
    public string GreaterThanOrEqualFormat { get; set; } = "{0} is at least {1}";

    /// <summary>Said when a group was added.</summary>
    public string GroupAdded { get; set; } = "Group added";

    /// <summary>A group of more than one part inside another ({0}, its parts).</summary>
    public string GroupFormat { get; set; } = "({0})";

    /// <summary>Said when a group was removed.</summary>
    public string GroupRemoved { get; set; } = "Group removed";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.In"/>.</summary>
    public string InFormat { get; set; } = "{0} is any of {1}";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.IsEmpty"/>.</summary>
    public string IsEmptyFormat { get; set; } = "{0} is blank";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.IsNotEmpty"/>.</summary>
    public string IsNotEmptyFormat { get; set; } = "{0} is not blank";

    /// <summary>Shown at a group that holds nothing.</summary>
    public string IssueEmptyGroup { get; set; } = "Add a condition to this group, or remove it.";

    /// <summary>Shown at a condition whose list of values is empty.</summary>
    public string IssueEmptySet { get; set; } = "Add at least one value.";

    /// <summary>Shown at a condition whose value cannot be one of its field.</summary>
    public string IssueInvalidValue { get; set; } = "This value can't be used with the field.";

    /// <summary>Shown at a condition with no field.</summary>
    public string IssueMissingField { get; set; } = "Choose a field.";

    /// <summary>Shown at a condition with no operator.</summary>
    public string IssueMissingOperator { get; set; } = "Choose an operator.";

    /// <summary>Shown at a condition with no value.</summary>
    public string IssueMissingValue { get; set; } = "Enter a value.";

    /// <summary>Shown at a condition whose operator its field cannot be compared by.</summary>
    public string IssueOperatorNotAllowed { get; set; } = "This operator can't be used with the field.";

    /// <summary>Shown at a condition on a field the builder does not have.</summary>
    public string IssueUnknownField { get; set; } = "This field is no longer available.";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.LessThan"/>, and a
    /// <see cref="BitDataGridFilterOperator.NotBetween"/> with no upper bound.</summary>
    public string LessThanFormat { get; set; } = "{0} is less than {1}";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.LessThanOrEqual"/>, and a
    /// <see cref="BitDataGridFilterOperator.Between"/> with no lower bound.</summary>
    public string LessThanOrEqualFormat { get; set; } = "{0} is at most {1}";

    /// <summary>What separates the values of a list.</summary>
    public string ListSeparator { get; set; } = ", ";

    /// <summary>What screen readers call the picker of whether a group matches all or any of its parts.</summary>
    public string LogicLabel { get; set; } = "Match";

    /// <summary>The words before the picker of whether a group matches all or any of its parts.</summary>
    public string LogicPrefix { get; set; } = "Match";

    /// <summary>The words after the picker of whether a group matches all or any of its parts.</summary>
    public string LogicSuffix { get; set; } = "of the following";

    /// <summary>What screen readers call a group inside another: what it matches ({0}) and how deep it is ({1}, 2 for
    /// a group right inside the outermost one).</summary>
    public string NestedGroupLabelFormat { get; set; } = "Group at level {1}: {0}";

    /// <summary>The choice of a negated group that matches when none of its parts does.</summary>
    public string None { get; set; } = "None";

    /// <summary>What screen readers call a group that matches when none of its parts does.</summary>
    public string NoneLabel { get; set; } = "None of the following conditions";

    /// <summary>Said when the filter was checked and nothing is wrong with it.</summary>
    public string NoProblems { get; set; } = "No problems";

    /// <summary>The choice of a negated group that matches when at least one of its parts does not.</summary>
    public string NotAll { get; set; } = "Not all";

    /// <summary>What screen readers call a group that matches when at least one of its parts does not.</summary>
    public string NotAllLabel { get; set; } = "Not all of the following conditions";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.NotBetween"/>.</summary>
    public string NotBetweenFormat { get; set; } = "{0} is not between {1} and {2}";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.NotEquals"/>.</summary>
    public string NotEqualsFormat { get; set; } = "{0} is not {1}";

    /// <summary>A negated group ({0}, its parts).</summary>
    public string NotFormat { get; set; } = "not ({0})";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.NotIn"/>.</summary>
    public string NotInFormat { get; set; } = "{0} is none of {1}";

    /// <summary>A <see cref="BitDataGridFilterOperator.GreaterThanOrEqual"/> condition on a date, and a
    /// <see cref="BitDataGridFilterOperator.Between"/> with no upper bound.</summary>
    public string OnOrAfterFormat { get; set; } = "{0} is on or after {1}";

    /// <summary>A <see cref="BitDataGridFilterOperator.LessThanOrEqual"/> condition on a date, and a
    /// <see cref="BitDataGridFilterOperator.Between"/> with no lower bound.</summary>
    public string OnOrBeforeFormat { get; set; } = "{0} is on or before {1}";

    /// <summary><see cref="BitDataGridFilterOperator.GreaterThan"/> on a date, as a choice of the operator
    /// picker.</summary>
    public string OperatorAfter { get; set; } = "is after";

    /// <summary><see cref="BitDataGridFilterOperator.LessThan"/> on a date, as a choice of the operator
    /// picker.</summary>
    public string OperatorBefore { get; set; } = "is before";

    /// <summary><see cref="BitDataGridFilterOperator.Between"/>, as a choice of the operator picker.</summary>
    public string OperatorBetween { get; set; } = "is between";

    /// <summary><see cref="BitDataGridFilterOperator.Contains"/>, as a choice of the operator picker.</summary>
    public string OperatorContains { get; set; } = "contains";

    /// <summary><see cref="BitDataGridFilterOperator.DoesNotContain"/>, as a choice of the operator picker.</summary>
    public string OperatorDoesNotContain { get; set; } = "doesn't contain";

    /// <summary><see cref="BitDataGridFilterOperator.EndsWith"/>, as a choice of the operator picker.</summary>
    public string OperatorEndsWith { get; set; } = "ends with";

    /// <summary><see cref="BitDataGridFilterOperator.Equals"/>, as a choice of the operator picker.</summary>
    public string OperatorEquals { get; set; } = "is";

    /// <summary><see cref="BitDataGridFilterOperator.GreaterThan"/>, as a choice of the operator picker.</summary>
    public string OperatorGreaterThan { get; set; } = "is greater than";

    /// <summary><see cref="BitDataGridFilterOperator.GreaterThanOrEqual"/>, as a choice of the operator
    /// picker.</summary>
    public string OperatorGreaterThanOrEqual { get; set; } = "is at least";

    /// <summary><see cref="BitDataGridFilterOperator.In"/>, as a choice of the operator picker.</summary>
    public string OperatorIn { get; set; } = "is any of";

    /// <summary><see cref="BitDataGridFilterOperator.IsEmpty"/>, as a choice of the operator picker.</summary>
    public string OperatorIsEmpty { get; set; } = "is blank";

    /// <summary><see cref="BitDataGridFilterOperator.IsNotEmpty"/>, as a choice of the operator picker.</summary>
    public string OperatorIsNotEmpty { get; set; } = "is not blank";

    /// <summary>What screen readers call the operator picker of a condition.</summary>
    public string OperatorLabel { get; set; } = "Operator";

    /// <summary><see cref="BitDataGridFilterOperator.LessThan"/>, as a choice of the operator picker.</summary>
    public string OperatorLessThan { get; set; } = "is less than";

    /// <summary><see cref="BitDataGridFilterOperator.LessThanOrEqual"/>, as a choice of the operator picker.</summary>
    public string OperatorLessThanOrEqual { get; set; } = "is at most";

    /// <summary><see cref="BitDataGridFilterOperator.NotBetween"/>, as a choice of the operator picker.</summary>
    public string OperatorNotBetween { get; set; } = "is not between";

    /// <summary><see cref="BitDataGridFilterOperator.NotEquals"/>, as a choice of the operator picker.</summary>
    public string OperatorNotEquals { get; set; } = "is not";

    /// <summary><see cref="BitDataGridFilterOperator.NotIn"/>, as a choice of the operator picker.</summary>
    public string OperatorNotIn { get; set; } = "is none of";

    /// <summary><see cref="BitDataGridFilterOperator.GreaterThanOrEqual"/> on a date, as a choice of the operator
    /// picker.</summary>
    public string OperatorOnOrAfter { get; set; } = "is on or after";

    /// <summary><see cref="BitDataGridFilterOperator.LessThanOrEqual"/> on a date, as a choice of the operator
    /// picker.</summary>
    public string OperatorOnOrBefore { get; set; } = "is on or before";

    /// <summary>The operator picker of a condition that has no operator yet.</summary>
    public string OperatorPlaceholder { get; set; } = "Choose an operator";

    /// <summary><see cref="BitDataGridFilterOperator.StartsWith"/>, as a choice of the operator picker.</summary>
    public string OperatorStartsWith { get; set; } = "starts with";

    /// <summary>The word that joins the parts of a group that matches any of them.</summary>
    public string Or { get; set; } = "or";

    /// <summary>Said when a preset ({0}, its name) replaced the filter.</summary>
    public string PresetAppliedFormat { get; set; } = "{0} applied";

    /// <summary>The button that opens the menu of the ready-made filters.</summary>
    public string Presets { get; set; } = "Presets";

    /// <summary>Said when the filter was checked and several things ({0}) are wrong with it.</summary>
    public string ProblemsFormat { get; set; } = "{0} problems";

    /// <summary>Said when the filter was checked and one thing is wrong with it.</summary>
    public string ProblemText { get; set; } = "1 problem";

    /// <summary>The word between the two bounds of a range.</summary>
    public string RangeSeparator { get; set; } = "and";

    /// <summary>The button that removes a condition.</summary>
    public string RemoveCondition { get; set; } = "Remove condition";

    /// <summary>The button that removes a group with everything in it.</summary>
    public string RemoveGroup { get; set; } = "Remove group";

    /// <summary>A condition of <see cref="BitDataGridFilterOperator.StartsWith"/>.</summary>
    public string StartsWithFormat { get; set; } = "{0} starts with {1}";

    /// <summary>A text value ({0}), set apart from the words around it.</summary>
    public string TextValueFormat { get; set; } = "\u201C{0}\u201D";

    /// <summary>What screen readers call the editor of the time of a date; {0} is what the editor of its day is
    /// called.</summary>
    public string TimeLabelFormat { get; set; } = "{0}, time";

    /// <summary>What screen readers call the editor of the upper bound of a range.</summary>
    public string ToLabel { get; set; } = "To";

    /// <summary>The true value of a yes-or-no field.</summary>
    public string True { get; set; } = "Yes";

    /// <summary>What screen readers call the editor of the value of a condition.</summary>
    public string ValueLabel { get; set; } = "Value";
}
