using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Bit.BlazorUI;

/// <summary>
/// What a condition of a filter tree can be about. Described once and used three ways: by the <c>BitFilterBuilder</c>
/// (what to offer), by <see cref="BitDataGridFilter"/> when it applies a tree (which properties a tree may read: a
/// condition naming a field that is not listed is left out) and when it reads JSON (what type to read values as).
/// </summary>
public sealed class BitDataGridFilterField
{
    /// <summary>How a condition names the field: what its <see cref="BitDataGridFilterDescriptor.ColumnId"/> holds.
    /// Compared with case.</summary>
    public required string Id { get; set; }

    /// <summary>The data type that picks the field's operators and the editor of its value. With
    /// <see cref="BitDataGridColumnDataType.Auto"/> (the default) it is worked out from <see cref="ValueType"/>, as a grid
    /// column works it out from its property.</summary>
    public BitDataGridColumnDataType DataType { get; set; }

    /// <summary>The key of the editor the <c>BitFilterBuilder</c> edits the field's values with; the one of the data type
    /// when null.</summary>
    public string? Editor { get; set; }

    /// <summary>A heading the field is listed under in the field picker.</summary>
    public string? Group { get; set; }

    /// <summary>The only operators a condition on the field can use: one with any other is left out of a tree. When it is
    /// null, the builder offers the data type's, and a tree can use any the type of the property can compare by. An
    /// operator that type cannot compare by (text operators on a number) is left out whatever this says.</summary>
    public IReadOnlyList<BitDataGridFilterOperator>? Operators { get; set; }

    /// <summary>The values the field takes, when they come from a closed list. An enum field with none lists its
    /// members, named by their <c>[Display]</c> attribute.</summary>
    public IReadOnlyList<BitDataGridFilterOption>? Options { get; set; }

    /// <summary>The property of the rows the field reads, as a dotted path (<c>"Customer.City"</c>, case ignored);
    /// <see cref="Id"/> when null.</summary>
    public string? Path { get; set; }

    /// <summary>What the field is shown by; <see cref="Id"/> when null.</summary>
    public string? Title { get; set; }

    /// <summary>The type of the field's values, which values read from JSON or typed into an editor are turned into.
    /// When it is null, values are coerced when the tree is applied, against the type of the property itself.</summary>
    public Type? ValueType { get; set; }

    /// <summary>
    /// A field for each public readable property of <typeparamref name="TItem"/> of a simple type: text, numbers,
    /// booleans, enums, <see cref="DateTime"/>, <see cref="DateTimeOffset"/>, <see cref="DateOnly"/>,
    /// <see cref="TimeOnly"/>, <see cref="TimeSpan"/> and <see cref="Guid"/>, nullable or not. Each is titled by its
    /// <c>[Display]</c> name when it has one.
    /// </summary>
    public static List<BitDataGridFilterField> From<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>()
    {
        var fields = new List<BitDataGridFilterField>();
        foreach (var property in typeof(TItem).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.CanRead is false || property.GetIndexParameters().Length > 0) continue;

            var underlying = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            if (BitDataGridFilterCondition.SupportsEquality(underlying) is false) continue;

            fields.Add(new()
            {
                Id = property.Name,
                Title = DisplayName(property),
                ValueType = property.PropertyType,
            });
        }

        return fields;
    }

    /// <summary>The data type in force: <see cref="DataType"/>, or the one <see cref="ValueType"/> stands for.</summary>
    internal BitDataGridColumnDataType EffectiveDataType
        => DataType is not BitDataGridColumnDataType.Auto ? DataType : InferDataType(ValueType);

    /// <summary>The text a row shows its value by, which the text operators then match in memory: what a grid column with a
    /// <c>ValueText</c> writes. Null for the value's own text; an <see cref="IQueryable{T}"/> provider always matches that.</summary>
    internal Func<object?, string>? ShownText { get; init; }

    /// <summary>Whether the field's values come from a list: its <see cref="Options"/>, or the members of its enum.</summary>
    internal bool HasOptions
        => Options is { Count: > 0 } || (ValueType is { } t && (Nullable.GetUnderlyingType(t) ?? t).IsEnum);

    /// <summary>Whether the field's values are dates, whose order is worded as coming before and after.</summary>
    internal bool IsDate => EffectiveDataType is BitDataGridColumnDataType.Date or BitDataGridColumnDataType.DateTime or BitDataGridColumnDataType.DateTimeOffset;

    /// <summary>Whether a row can have no value for the field, as far as the field says: its type can hold null or is not
    /// known, or its path goes through another property, which can be null.</summary>
    internal bool ValueCanBeNull
        => ValueType is not { IsValueType: true } type || Nullable.GetUnderlyingType(type) is not null || (Path ?? Id).Contains('.');

    /// <summary>Whether a condition on the field may use <paramref name="op"/>: any, when the app lists none.</summary>
    internal bool Allows(BitDataGridFilterOperator op) => Operators is null || Operators.Contains(op);

    /// <summary>The operators to offer: <see cref="Operators"/>, or the defaults of the field's kind.</summary>
    internal IReadOnlyList<BitDataGridFilterOperator> EffectiveOperators => Operators ?? DefaultOperators(this);

    /// <summary>The data type a property of <paramref name="type"/> is shown and filtered as.</summary>
    internal static BitDataGridColumnDataType InferDataType(Type? type)
    {
        if (type is null) return BitDataGridColumnDataType.Text;

        var t = Nullable.GetUnderlyingType(type) ?? type;
        if (t == typeof(bool)) return BitDataGridColumnDataType.Boolean;
        if (t.IsEnum) return BitDataGridColumnDataType.Enum;
        if (t == typeof(DateOnly)) return BitDataGridColumnDataType.Date;
        // DateTime carries a time component, so use a time-aware editor rather than the date-only
        // control DateOnly uses. DateTimeOffset additionally carries a UTC offset that a plain
        // datetime-local control cannot represent, so it gets its own offset-preserving path.
        if (t == typeof(DateTime)) return BitDataGridColumnDataType.DateTime;
        if (t == typeof(DateTimeOffset)) return BitDataGridColumnDataType.DateTimeOffset;
        if (t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte)
            || t == typeof(sbyte) || t == typeof(ushort) || t == typeof(uint) || t == typeof(ulong)
            || t == typeof(double) || t == typeof(float) || t == typeof(decimal))
            return BitDataGridColumnDataType.Number;
        return BitDataGridColumnDataType.Text;
    }

    /// <summary>The fields by id, the first of two that share one winning.</summary>
    internal static Dictionary<string, BitDataGridFilterField> ById(IEnumerable<BitDataGridFilterField> fields)
    {
        var byId = new Dictionary<string, BitDataGridFilterField>(StringComparer.Ordinal);
        foreach (var field in fields)
        {
            if (field?.Id is { Length: > 0 } id) byId.TryAdd(id, field);
        }

        return byId;
    }

    private static readonly BitDataGridFilterOperator[] TextOperators =
    [
        BitDataGridFilterOperator.Contains, BitDataGridFilterOperator.DoesNotContain,
        BitDataGridFilterOperator.StartsWith, BitDataGridFilterOperator.EndsWith,
        BitDataGridFilterOperator.Equals, BitDataGridFilterOperator.NotEquals,
        BitDataGridFilterOperator.In, BitDataGridFilterOperator.NotIn,
        BitDataGridFilterOperator.IsEmpty, BitDataGridFilterOperator.IsNotEmpty,
    ];

    private static readonly BitDataGridFilterOperator[] NumberOperators =
    [
        BitDataGridFilterOperator.Equals, BitDataGridFilterOperator.NotEquals,
        BitDataGridFilterOperator.GreaterThan, BitDataGridFilterOperator.GreaterThanOrEqual,
        BitDataGridFilterOperator.LessThan, BitDataGridFilterOperator.LessThanOrEqual,
        BitDataGridFilterOperator.Between, BitDataGridFilterOperator.NotBetween,
        BitDataGridFilterOperator.In, BitDataGridFilterOperator.NotIn,
        BitDataGridFilterOperator.IsEmpty, BitDataGridFilterOperator.IsNotEmpty,
    ];

    private static readonly BitDataGridFilterOperator[] DateOperators =
    [
        BitDataGridFilterOperator.Equals, BitDataGridFilterOperator.NotEquals,
        BitDataGridFilterOperator.GreaterThan, BitDataGridFilterOperator.GreaterThanOrEqual,
        BitDataGridFilterOperator.LessThan, BitDataGridFilterOperator.LessThanOrEqual,
        BitDataGridFilterOperator.Between, BitDataGridFilterOperator.NotBetween,
        BitDataGridFilterOperator.IsEmpty, BitDataGridFilterOperator.IsNotEmpty,
    ];

    private static readonly BitDataGridFilterOperator[] BooleanOperators =
    [
        BitDataGridFilterOperator.Equals, BitDataGridFilterOperator.NotEquals,
        BitDataGridFilterOperator.IsEmpty, BitDataGridFilterOperator.IsNotEmpty,
    ];

    private static readonly BitDataGridFilterOperator[] OptionOperators =
    [
        BitDataGridFilterOperator.Equals, BitDataGridFilterOperator.NotEquals,
        BitDataGridFilterOperator.In, BitDataGridFilterOperator.NotIn,
        BitDataGridFilterOperator.IsEmpty, BitDataGridFilterOperator.IsNotEmpty,
    ];

    private static IReadOnlyList<BitDataGridFilterOperator> DefaultOperators(BitDataGridFilterField field)
    {
        if (field.HasOptions) return OptionOperators;

        switch (field.EffectiveDataType)
        {
            case BitDataGridColumnDataType.Number: return NumberOperators;
            case BitDataGridColumnDataType.Boolean: return BooleanOperators;
            case BitDataGridColumnDataType.Enum: return OptionOperators;
            case BitDataGridColumnDataType.Date or BitDataGridColumnDataType.DateTime or BitDataGridColumnDataType.DateTimeOffset:
                return DateOperators;
        }

        // Text, or a type shown as text that is not text (a Guid, a TimeSpan): the text operators only for text itself.
        var type = field.ValueType is { } v ? Nullable.GetUnderlyingType(v) ?? v : null;
        if (type is null || type == typeof(string)) return TextOperators;
        return BitDataGridFilterCondition.SupportsOrdering(type) ? DateOperators : OptionOperators;
    }

    private static string? DisplayName(PropertyInfo property)
    {
        try
        {
            return property.GetCustomAttribute<DisplayAttribute>()?.GetName() is { Length: > 0 } name ? name : null;
        }
        catch (Exception e) when (e is InvalidOperationException or System.Resources.MissingManifestResourceException)
        {
            return null;
        }
    }
}
