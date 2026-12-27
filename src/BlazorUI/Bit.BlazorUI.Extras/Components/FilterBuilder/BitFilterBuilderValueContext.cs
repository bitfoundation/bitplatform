namespace Bit.BlazorUI;

/// <summary>
/// What a value editor of a <see cref="BitFilterBuilder"/> (<see cref="BitFilterBuilder.ValueEditors"/>) is given: the value
/// to show, what it is a value of, and <see cref="SetValueAsync"/> to change it.
/// </summary>
/// <remarks>
/// For <see cref="BitDataGridFilterOperator.In"/> and <see cref="BitDataGridFilterOperator.NotIn"/> the value is the list of
/// all of them. For <see cref="BitDataGridFilterOperator.Between"/> and <see cref="BitDataGridFilterOperator.NotBetween"/>
/// the editor is drawn twice, once for each bound, and the value is that bound alone. The operators that take no value
/// draw no editor.
/// </remarks>
public sealed class BitFilterBuilderValueContext
{
    private readonly Func<object?, Task> _setValue;

    internal BitFilterBuilderValueContext(Func<object?, Task> setValue) => _setValue = setValue;

    /// <summary>What to name the editor by for screen readers (its <c>aria-label</c>): <i>Value</i>, or <i>From</i> and
    /// <i>To</i> for the bounds of a range.</summary>
    public required string AriaLabel { get; init; }

    /// <summary>Whether the builder is disabled, and the editor with it.</summary>
    public bool Disabled { get; init; }

    /// <summary>The field the condition is about.</summary>
    public required BitDataGridFilterField Field { get; init; }

    /// <summary>The message of what is wrong with the value, once the builder shows it: the editor is invalid while there
    /// is one. The builder writes the message under the condition itself.</summary>
    public string? Issue { get; init; }

    /// <summary>The operator of the condition.</summary>
    public BitDataGridFilterOperator Operator { get; init; }

    /// <summary>Whether the builder is read-only, and the editor with it: a value it sets is not taken.</summary>
    public bool ReadOnly { get; init; }

    /// <summary>The value to show: one of the field's type, a list of them (see the remarks), or null when there is none
    /// yet. A value that could not be turned into the field's type is given as it is.</summary>
    public object? Value { get; init; }

    /// <summary>Sets the value, which is turned into one of the field's type; null leaves the condition without one.</summary>
    public Task SetValueAsync(object? value) => _setValue(value);
}
