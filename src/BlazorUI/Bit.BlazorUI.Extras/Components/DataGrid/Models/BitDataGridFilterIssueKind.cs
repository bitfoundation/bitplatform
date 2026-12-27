namespace Bit.BlazorUI;

/// <summary>What is wrong with a part of a filter tree (<see cref="BitDataGridFilterIssue.Kind"/>).</summary>
public enum BitDataGridFilterIssueKind
{
    /// <summary>The condition names no field.</summary>
    MissingField,

    /// <summary>The condition names a field that is not one of the fields given.</summary>
    UnknownField,

    /// <summary>The condition has no operator (<see cref="BitDataGridFilterOperator.Unspecified"/>, or a number no
    /// member stands for).</summary>
    MissingOperator,

    /// <summary>The condition's operator is not one its field lists (<see cref="BitDataGridFilterField.Operators"/>), or not
    /// one the type of its values can be compared by.</summary>
    OperatorNotAllowed,

    /// <summary>The operator needs a value and the condition has none: null, blank text, or a range with neither
    /// bound.</summary>
    MissingValue,

    /// <summary>The value cannot be of the field's type, or is not of the shape the operator needs (a list for
    /// <see cref="BitDataGridFilterOperator.In"/>, two bounds for <see cref="BitDataGridFilterOperator.Between"/>).</summary>
    InvalidValue,

    /// <summary>The list of an <see cref="BitDataGridFilterOperator.In"/> or a
    /// <see cref="BitDataGridFilterOperator.NotIn"/> condition holds no value.</summary>
    EmptySet,

    /// <summary>A group below the root holds nothing.</summary>
    EmptyGroup,

    /// <summary>The group is nested deeper than a tree may be (<see cref="BitDataGridFilter.MaxDepth"/>); it and what it
    /// holds are left out.</summary>
    TooDeep,

    /// <summary>The tree holds more parts than it may (<see cref="BitDataGridFilter.MaxNodes"/>); the parts past the
    /// limit are left out. Reported once, on the first part left out.</summary>
    TooLarge,

    /// <summary>The path of the condition's field names no property of the rows. Only
    /// <see cref="BitDataGridFilter.Validate{TItem}"/>, which knows their type, reports it.</summary>
    UnknownProperty,
}
