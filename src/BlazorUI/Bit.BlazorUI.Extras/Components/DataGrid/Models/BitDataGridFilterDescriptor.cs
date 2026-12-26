namespace Bit.BlazorUI;

/// <summary>
/// Describes a filter applied to a single column, and a condition of a filter tree (a <see cref="BitDataGridFilterGroup"/>),
/// where <see cref="ColumnId"/> names a field (<see cref="BitDataGridFilterField.Id"/>).
/// </summary>
public sealed class BitDataGridFilterDescriptor : BitDataGridFilterNode
{
    /// <summary>The identifier of the column being filtered, or of the field in a filter tree. Immutable once the
    /// descriptor is created; a condition whose field is still to be picked holds an empty one.</summary>
    public required string ColumnId { get; init; }

    /// <summary>
    /// The filter operation to apply. Has no default: an omitted value stays
    /// <see cref="BitDataGridFilterOperator.Unspecified"/> so a descriptor created without an explicit
    /// operator is treated as invalid/omitted rather than silently filtering as "contains".
    /// </summary>
    public BitDataGridFilterOperator Operator { get; set; }

    /// <summary>
    /// The value to filter by. Its meaning depends on the selected <see cref="Operator"/> and it is
    /// unused for value-less operators such as <see cref="BitDataGridFilterOperator.IsEmpty"/> and
    /// <see cref="BitDataGridFilterOperator.IsNotEmpty"/>. For <see cref="BitDataGridFilterOperator.In"/> and
    /// <see cref="BitDataGridFilterOperator.NotIn"/> it is a collection of values (an <c>OnRead</c> consumer
    /// receives a <c>List&lt;object?&gt;</c> from the built-in editor, or whatever a <c>FilterTemplate</c> applied).
    /// For <see cref="BitDataGridFilterOperator.Between"/> and <see cref="BitDataGridFilterOperator.NotBetween"/> it is a
    /// collection of the two bounds, a null one open; the filter row sends neither operator, but an <c>OnRead</c> or
    /// <c>OnLoadMore</c> handler receives them when the app applies one or restores a state that holds one.
    /// <para>
    /// Server-side note for <c>OnRead</c> consumers: when an <see cref="BitDataGridFilterOperator.Equals"/>
    /// (or <see cref="BitDataGridFilterOperator.NotEquals"/>) filter targets a <see cref="System.DateTime"/>
    /// or <see cref="System.DateTimeOffset"/> column, the value is emitted as the selected calendar day at
    /// midnight (its time-of-day is zero). It is intended as a day-level match against each row's own
    /// calendar date, not an exact-instant comparison, so a remote consumer should compare on the date
    /// component (e.g. <c>row.Date == value.Date</c>) rather than the full timestamp.
    /// </para>
    /// </summary>
    public object? Value { get; set; }
}
