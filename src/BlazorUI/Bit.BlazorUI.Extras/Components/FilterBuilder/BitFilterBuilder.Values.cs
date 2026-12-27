using System.Collections;
using System.Globalization;

namespace Bit.BlazorUI;

public partial class BitFilterBuilder
{
    private const string LogicAll = "all";
    private const string LogicAny = "any";
    private const string LogicNone = "none";
    private const string LogicNotAll = "notall";

    private const string TextEditor = "text";
    private const string NumberEditor = "number";
    private const string DateEditor = "date";
    private const string DateTimeEditor = "datetime";
    private const string DateTimeOffsetEditor = "datetimeoffset";
    private const string TimeEditor = "time";
    private const string BooleanEditor = "boolean";
    private const string OptionsEditor = "options";

    private const string TrueItem = "true";
    private const string FalseItem = "false";

    // How many fields the picker lists before it has a search box.
    private const int FieldsWithoutSearch = 10;

    private BitDataGridFilterField? FieldOf(_BitFilterBuilderCondition condition) => _fieldsById.GetValueOrDefault(condition.FieldId);

    private static _BitFilterBuilderShape ShapeOf(BitDataGridFilterOperator op)
        => op is BitDataGridFilterOperator.Unspecified || BitDataGridFilterCondition.IsValueless(op) ? _BitFilterBuilderShape.None
            : BitDataGridFilterCondition.IsSet(op) ? _BitFilterBuilderShape.Set
            : BitDataGridFilterCondition.IsRange(op) ? _BitFilterBuilderShape.Range
            : _BitFilterBuilderShape.Single;

    // ---------------------------------------------------------------------------------- Values

    private static Type? TypeOf(BitDataGridFilterField? field) => field?.ValueType is { } type ? Nullable.GetUnderlyingType(type) ?? type : null;

    /// <summary>A value as one of the field's type, or as it is when it cannot be one.</summary>
    private static object? Typed(BitDataGridFilterField? field, object? value)
        => field?.ValueType is { } type && value is not null && BitDataGridFilterCondition.TryCoerce(value, type, out var typed) ? typed : BitDataGridFilterCondition.Unwrap(value);

    /// <summary>Turns what a condition was given to hold into values of its field's type, which its editors are promised and
    /// JSON has none of. One that cannot be stays as it is, to be seen and reported.</summary>
    private void TypeValue(_BitFilterBuilderCondition condition)
    {
        if (FieldOf(condition) is not { ValueType: not null } field) return;

        var value = condition.Value is List<object?> items ? items.ConvertAll(Read) : Read(condition.Value);
        if (SameValue(condition.Value, value) is false) condition.Value = value;

        object? Read(object? v) => Typed(field, v) ?? v;
    }

    private static bool SameValue(object? a, object? b)
        => a is List<object?> x && b is List<object?> y ? x.SequenceEqual(y) : Equals(a, b);

    /// <summary>What is left of a value as the operator changes from one kind of value to another.</summary>
    private static object? Reshape(object? value, BitDataGridFilterOperator from, BitDataGridFilterOperator to)
    {
        var (was, now) = (ShapeOf(from), ShapeOf(to));
        if (was == now) return value;

        var items = value as List<object?> ?? (value is null ? [] : [value]);
        var first = items.FirstOrDefault(v => v is not null);
        if (first is null) return null;

        return now switch
        {
            _BitFilterBuilderShape.Single => first,
            _BitFilterBuilderShape.Set => items.Where(v => v is not null).ToList(),
            _BitFilterBuilderShape.Range => new List<object?> { first, null },
            _ => null,
        };
    }

    /// <summary>Whether a value of another field can be one of this field's: not every value that converts, since a date
    /// is no text a person would look for and a number no member of a list it was never chosen from.</summary>
    private bool Fits(BitDataGridFilterField field, object? value)
    {
        if (value is null) return true;
        if (value is List<object?> items) return items.TrueForAll(v => Fits(field, v));

        var type = TypeOf(field);
        if (HasOptionList(field)) return OptionsOf(field).Exists(o => SameOption(o.Value, Typed(field, value)));
        if (type is null)
        {
            return field.EffectiveDataType switch
            {
                BitDataGridColumnDataType.Text => value is string,
                BitDataGridColumnDataType.Number => IsNumber(value),
                BitDataGridColumnDataType.Boolean => value is bool,
                _ => false,
            };
        }

        return value.GetType() == type
               || ((value is string || IsNumber(value)) && type != typeof(bool) && BitDataGridFilterCondition.TryCoerce(value, type, out var typed) && typed is not null);
    }

    private static bool IsNumber(object value)
        => value is int or long or short or byte or sbyte or uint or ulong or ushort or decimal or double or float;

    // ---------------------------------------------------------------------------------- The lists of the pickers

    private static string LogicOf(_BitFilterBuilderGroup group) => (group.Logic, group.Negated) switch
    {
        (BitDataGridFilterLogic.Or, false) => LogicAny,
        (BitDataGridFilterLogic.Or, true) => LogicNone,
        (_, true) => LogicNotAll,
        _ => LogicAll,
    };

    private List<BitDropdownItem<string>> LogicItems(_BitFilterBuilderGroup group)
    {
        // A negated group says so even where groups cannot be negated: a filter that keeps the opposite of what it seems to
        // is worse than one more choice in the list.
        var key = FormattableString.Invariant($"{_renderKey}|{group.Negated}");
        if (group.LogicItems is { } cached && cached.Key == key) return cached.Items;

        List<BitDropdownItem<string>> items = [new() { Text = Words.All, Value = LogicAll }, new() { Text = Words.Any, Value = LogicAny }];
        if (ShowNegate || group.Negated)
        {
            items.Add(new() { Text = Words.None, Value = LogicNone });
            items.Add(new() { Text = Words.NotAll, Value = LogicNotAll });
        }

        group.LogicItems = (key, items);
        return items;
    }

    // A list for each picker, since the items of a dropdown know which of them is selected in it.
    private List<BitDropdownItem<string>> FieldItems(_BitFilterBuilderCondition condition)
    {
        var known = condition.FieldId.Length == 0 || _fieldsById.ContainsKey(condition.FieldId);
        var key = FormattableString.Invariant($"{_renderKey}|{(known ? null : condition.FieldId)}");
        if (condition.FieldItems is { } cached && cached.Key == key) return cached.Items;

        var items = new List<BitDropdownItem<string>>();
        // A condition on a field the builder does not have shows what it is about, though it cannot be picked again.
        if (known is false) items.Add(new() { Text = condition.FieldId, Value = condition.FieldId, IsDisabled = true });

        foreach (var group in _fieldsById.Values.GroupBy(f => string.IsNullOrWhiteSpace(f.Group) ? "" : f.Group).OrderBy(g => g.Key.Length > 0))
        {
            if (group.Key.Length > 0) items.Add(new() { Text = group.Key, ItemType = BitDropdownItemType.Header });
            items.AddRange(group.Select(f => new BitDropdownItem<string> { Text = TitleOf(f), Value = f.Id }));
        }

        condition.FieldItems = (key, items);
        return items;
    }

    private static string TitleOf(BitDataGridFilterField field) => field.Title ?? field.Id;

    private List<BitDropdownItem<string>> OperatorItems(_BitFilterBuilderCondition condition)
    {
        var field = FieldOf(condition);
        var operators = (field?.EffectiveOperators ?? []).Where(o => o is not BitDataGridFilterOperator.Unspecified && Enum.IsDefined(o)).Distinct().ToList();
        // One the field does not list is still what the condition says, so it is shown, and reported.
        var extra = condition.Operator is not BitDataGridFilterOperator.Unspecified && Enum.IsDefined(condition.Operator) && operators.Contains(condition.Operator) is false
            ? condition.Operator
            : BitDataGridFilterOperator.Unspecified;
        var key = FormattableString.Invariant($"{_renderKey}|{condition.FieldId}|{(int)extra}");
        if (condition.OperatorItems is { } cached && cached.Key == key) return cached.Items;

        var date = field?.IsDate is true;
        var items = operators.ConvertAll(o => new BitDropdownItem<string> { Text = OperatorText(o, date), Value = o.ToString() });
        if (extra is not BitDataGridFilterOperator.Unspecified) items.Insert(0, new() { Text = OperatorText(extra, date), Value = extra.ToString(), IsDisabled = true });

        condition.OperatorItems = (key, items);
        return items;
    }

    private string OperatorText(BitDataGridFilterOperator op, bool date) => op switch
    {
        BitDataGridFilterOperator.Contains => Words.OperatorContains,
        BitDataGridFilterOperator.DoesNotContain => Words.OperatorDoesNotContain,
        BitDataGridFilterOperator.StartsWith => Words.OperatorStartsWith,
        BitDataGridFilterOperator.EndsWith => Words.OperatorEndsWith,
        BitDataGridFilterOperator.Equals => Words.OperatorEquals,
        BitDataGridFilterOperator.NotEquals => Words.OperatorNotEquals,
        BitDataGridFilterOperator.GreaterThan => date ? Words.OperatorAfter : Words.OperatorGreaterThan,
        BitDataGridFilterOperator.GreaterThanOrEqual => date ? Words.OperatorOnOrAfter : Words.OperatorGreaterThanOrEqual,
        BitDataGridFilterOperator.LessThan => date ? Words.OperatorBefore : Words.OperatorLessThan,
        BitDataGridFilterOperator.LessThanOrEqual => date ? Words.OperatorOnOrBefore : Words.OperatorLessThanOrEqual,
        BitDataGridFilterOperator.Between => Words.OperatorBetween,
        BitDataGridFilterOperator.NotBetween => Words.OperatorNotBetween,
        BitDataGridFilterOperator.In => Words.OperatorIn,
        BitDataGridFilterOperator.NotIn => Words.OperatorNotIn,
        BitDataGridFilterOperator.IsEmpty => Words.OperatorIsEmpty,
        BitDataGridFilterOperator.IsNotEmpty => Words.OperatorIsNotEmpty,
        _ => op.ToString(),
    };

    // ---------------------------------------------------------------------------------- The editors of values

    private static bool HasOptionList(BitDataGridFilterField field) => field.HasOptions;

    /// <summary>The key of the built-in editor of the field's values.</summary>
    private static string DefaultEditorOf(BitDataGridFilterField field)
    {
        if (HasOptionList(field)) return OptionsEditor;

        return field.EffectiveDataType switch
        {
            BitDataGridColumnDataType.Number => NumberEditor,
            BitDataGridColumnDataType.Boolean => BooleanEditor,
            BitDataGridColumnDataType.Date => DateEditor,
            BitDataGridColumnDataType.DateTime => DateTimeEditor,
            BitDataGridColumnDataType.DateTimeOffset => DateTimeOffsetEditor,
            _ => TypeOf(field) == typeof(TimeOnly) ? TimeEditor : TextEditor,
        };
    }

    private string EditorOf(BitDataGridFilterField field)
    {
        if (string.IsNullOrWhiteSpace(field.Editor)) return DefaultEditorOf(field);
        if (ValueEditors?.ContainsKey(field.Editor) is true) return field.Editor;

        switch (field.Editor)
        {
            case TextEditor or NumberEditor or DateEditor or DateTimeEditor or DateTimeOffsetEditor or TimeEditor or BooleanEditor:
                return field.Editor;
            case OptionsEditor when HasOptionList(field):
                return field.Editor;
        }

        if (_unknownEditors.Add(field.Editor))
        {
            BitDiagnostics.ReportMisuse(_serviceProvider, typeof(BitFilterBuilder),
                $"The field '{field.Id}' names the value editor '{field.Editor}', which is neither a key of {nameof(ValueEditors)} nor a built-in one it can use; its values are edited by the editor of its type.");
        }

        return DefaultEditorOf(field);
    }

    /// <summary>The values the field lists: its options, or the members of its enum.</summary>
    private List<(object? Value, string Text)> OptionsOf(BitDataGridFilterField field)
    {
        if (field.Options is { Count: > 0 } options)
        {
            return [.. options.Where(o => o is not null).Select(o => Typed(field, o.Value) is var value ? (value, o.Text ?? PlainText(value)) : default)];
        }

        var type = TypeOf(field);
        if (type is not { IsEnum: true }) return [];

        var members = new List<(object?, string)>();
        foreach (var number in Enum.GetValuesAsUnderlyingType(type))
        {
            var member = Enum.ToObject(type, number);
            if (members.Exists(m => Equals(m.Item1, member)) is false) members.Add((member, PlainText(member)));
        }

        return members;
    }

    private static bool SameOption(object? a, object? b)
        => a is string x && b is string y ? string.Equals(x, y, StringComparison.OrdinalIgnoreCase) : Equals(a, b);

    /// <summary>The value as text for a person to read, in the current culture.</summary>
    private string PlainText(object? value) => value switch
    {
        null => Words.BlankValue,
        string s => s,
        bool b => b ? Words.True : Words.False,
        Enum e => e.GetDisplayName() ?? e.ToString(),
        DateTime d => d.ToString(d.TimeOfDay == TimeSpan.Zero ? "d" : "g", CultureInfo.CurrentCulture),
        DateTimeOffset d => d.ToString(d.TimeOfDay == TimeSpan.Zero ? "d" : "g", CultureInfo.CurrentCulture),
        DateOnly d => d.ToString("d", CultureInfo.CurrentCulture),
        IFormattable f => f.ToString(null, CultureInfo.CurrentCulture),
        _ => value.ToString() ?? string.Empty,
    };

    /// <summary>The options as the items of the dropdown of <paramref name="editor"/>, each known by its place, and the
    /// places of the ones <paramref name="value"/> holds. A value that is not one of them is listed after them, so what
    /// the condition filters by is always seen.</summary>
    private (List<BitDropdownItem<string>> Items, List<object?> Values, List<string> Selected) OptionItems(_BitFilterBuilderEditor editor, BitDataGridFilterField field, object? value)
    {
        var key = FormattableString.Invariant($"{_renderKey}|{field.Id}");
        if (editor.Options is { } cached && cached.Key == key && Equals(cached.For, value)) return (cached.Items, cached.Values, cached.Selected);

        var options = OptionsOf(field);
        var selected = new List<string>();
        foreach (var member in value is List<object?> set ? set : value is null ? [] : [value])
        {
            var typed = Typed(field, member);
            var index = options.FindIndex(o => SameOption(o.Value, typed));
            if (index < 0)
            {
                index = options.Count;
                options.Add((typed, PlainText(typed)));
            }

            selected.Add(index.ToString(CultureInfo.InvariantCulture));
        }

        // The very items as long as they say the same, so picking one does not hand the open list another.
        var items = editor.Options is { } old && old.Key == key && old.Values.SequenceEqual(options.Select(o => o.Value))
            ? old.Items
            : options.ConvertAll(o => new BitDropdownItem<string> { Text = o.Text });
        for (var i = 0; i < items.Count; i++) items[i].Value = i.ToString(CultureInfo.InvariantCulture);

        var made = (key, value, items, options.ConvertAll(o => o.Value), selected);
        editor.Options = made;
        return (made.items, made.Item4, made.selected);
    }

    private static object? OptionAt(List<object?> values, string? index)
        => int.TryParse(index, NumberStyles.None, CultureInfo.InvariantCulture, out var i) && i < values.Count ? values[i] : null;

    private static decimal? ToDecimal(object? value)
        => value is not null && BitDataGridFilterCondition.TryCoerce(value, typeof(decimal), out var number) ? (decimal?)number : null;

    private static double? ToDouble(object? value)
        => value is not null && BitDataGridFilterCondition.TryCoerce(value, typeof(double), out var number) ? (double?)number : null;

    private static long? ToLong(object? value)
        => value is not null && BitDataGridFilterCondition.TryCoerce(value, typeof(long), out var number) ? (long?)number : null;

    /// <summary>The bounds of a whole number type narrower than <see cref="long"/>, whose field would otherwise take a number
    /// the type cannot hold.</summary>
    private static (string? Min, string? Max) BoundsOf(Type? type) => Type.GetTypeCode(type) switch
    {
        TypeCode.Byte => ("0", "255"),
        TypeCode.SByte => ("-128", "127"),
        TypeCode.Int16 => ("-32768", "32767"),
        TypeCode.UInt16 => ("0", "65535"),
        TypeCode.Int32 => ("-2147483648", "2147483647"),
        TypeCode.UInt32 => ("0", "4294967295"),
        _ => (null, null),
    };

    private static bool IsWholeNumber(Type? type)
        => type is { IsEnum: false } && Type.GetTypeCode(type) is TypeCode.Byte or TypeCode.SByte or TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64;

    private List<BitDropdownItem<string>> BooleanItems(_BitFilterBuilderEditor editor)
    {
        var key = _renderKey.ToString(CultureInfo.InvariantCulture);
        if (editor.Options is { } cached && cached.Key == key) return cached.Items;

        List<BitDropdownItem<string>> items = [new() { Text = Words.True, Value = TrueItem }, new() { Text = Words.False, Value = FalseItem }];
        editor.Options = (key, null, items, [], []);
        return items;
    }

    // ---------------------------------------------------------------------------------- Dates and times

    /// <summary>A date as the clock on the wall shows it, whatever its kind or offset: a date is compared by the day and the
    /// time written in it, so that is what is edited.</summary>
    private static DateTime? ToWall(object? value) => value switch
    {
        DateTime d => DateTime.SpecifyKind(d, DateTimeKind.Unspecified),
        DateTimeOffset d => d.DateTime,
        DateOnly d => d.ToDateTime(TimeOnly.MinValue),
        string s when DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) => DateTime.SpecifyKind(d, DateTimeKind.Unspecified),
        _ => null,
    };

    private static DateTimeOffset ToLocal(DateTime wall)
        // The first and the last day of the calendar have no room for the offset of the machine.
        => wall.Date == DateTime.MinValue.Date || wall.Date == DateTime.MaxValue.Date ? new(wall, TimeSpan.Zero) : new(wall);

    private static DateTimeOffset? ToPicked(object? value) => ToWall(value) is { } wall ? ToLocal(wall.Date) : null;

    /// <summary>A date and time as the kind of value the field holds, keeping the kind and the offset of the one it
    /// replaces.</summary>
    private static object FromWall(BitDataGridFilterField field, DateTime wall, object? replaced)
    {
        var type = TypeOf(field);
        if (type == typeof(DateOnly)) return DateOnly.FromDateTime(wall);
        if (HoldsOffset(field))
        {
            return replaced is DateTimeOffset { } old ? new DateTimeOffset(wall, old.Offset) : ToLocal(wall);
        }

        return replaced is DateTime { Kind: not DateTimeKind.Unspecified } dated ? DateTime.SpecifyKind(wall, dated.Kind) : wall;
    }

    private static bool HoldsOffset(BitDataGridFilterField field)
        => TypeOf(field) is { } type ? type == typeof(DateTimeOffset) : field.EffectiveDataType is BitDataGridColumnDataType.DateTimeOffset;

    private static object? WithDay(BitDataGridFilterField field, object? value, DateTimeOffset? picked)
        => picked is { } day ? FromWall(field, day.DateTime.Date + (ToWall(value)?.TimeOfDay ?? TimeSpan.Zero), value) : null;

    private static object? WithTime(BitDataGridFilterField field, object? value, TimeSpan? time)
        => ToWall(value) is { } wall ? FromWall(field, wall.Date + (time ?? TimeSpan.Zero), value) : null;

    /// <summary>The time of a date to show: none at midnight, which stands for the whole day.</summary>
    private static TimeSpan? TimeOf(object? value) => ToWall(value) is { } wall && wall.TimeOfDay != TimeSpan.Zero ? wall.TimeOfDay : null;

    private static TimeSpan? ToTime(object? value) => value switch
    {
        TimeOnly t => t.ToTimeSpan(),
        TimeSpan t => t,
        _ => null,
    };

    private static object? FromTime(TimeSpan? time) => time is { } t && t >= TimeSpan.Zero && t < TimeSpan.FromDays(1) ? TimeOnly.FromTimeSpan(t) : null;

    // ---------------------------------------------------------------------------------- Lists of values as tags

    /// <summary>The members of a list that are shown as tags, and the text of each. A null one, which matches the rows with no
    /// value, is a tag too, to be seen and removed like any other; where a row always has a value it matches nothing, and is
    /// left out.</summary>
    private (List<object?> Members, List<string> Texts) TagsOf(_BitFilterBuilderEditor editor, BitDataGridFilterField field, object? value)
    {
        var key = FormattableString.Invariant($"{_renderKey}|{CultureInfo.CurrentCulture.Name}");
        if (editor.TagTexts is { } cached && cached.Key == key && ReferenceEquals(cached.For, value)) return (cached.Members, cached.Texts);

        var members = (value as IEnumerable)?.Cast<object?>().Where(v => v is not null || field.ValueCanBeNull).ToList() ?? [];
        // The space of no width before the word keeps the tag of a null apart from the same word typed as text.
        var texts = members.ConvertAll(v => v is null ? "\u200B" + Words.BlankValue : TagText(v));
        editor.TagTexts = (key, value, members, texts);
        return (members, texts);
    }

    private static string TagText(object value) => value switch
    {
        string s => s,
        DateTime d => DateText(d),
        DateTimeOffset d => DateText(d),
        DateOnly d => d.ToString("d", CultureInfo.CurrentCulture),
        TimeOnly or TimeSpan or Guid => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "",
        IFormattable f => f.ToString(null, CultureInfo.CurrentCulture),
        _ => value.ToString() ?? "",
    };

    /// <summary>A date in the shortest way of the current culture that <see cref="TryReadDate(string, out DateTime)"/> reads back
    /// as the same one: its day alone at midnight, its time where it has one.</summary>
    private static string DateText(DateTime value)
    {
        foreach (var format in (string[])["d", "g", "G"])
        {
            var text = value.ToString(format, CultureInfo.CurrentCulture);
            if (TryReadDate(text, out DateTime read) && read == value) return text;
        }

        return value.ToString("O", CultureInfo.InvariantCulture);
    }

    /// <inheritdoc cref="DateText(DateTime)"/>
    private static string DateText(DateTimeOffset value)
    {
        foreach (var (format, offset) in ((string, string)[])[("d", ""), ("g", " zzz"), ("G", " zzz")])
        {
            var text = value.ToString(format, CultureInfo.CurrentCulture) + (offset.Length > 0 ? value.ToString(offset, CultureInfo.InvariantCulture) : "");
            if (TryReadDate(text, out DateTimeOffset read) && read.EqualsExact(value)) return text;
        }

        return value.ToString("O", CultureInfo.InvariantCulture);
    }

    private static bool TryReadDate(string text, out DateTime date)
        => DateTime.TryParseExact(text, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out date)
           || DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.RoundtripKind, out date);

    private static bool TryReadDate(string text, out DateTimeOffset date)
        => DateTimeOffset.TryParseExact(text, "O", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
           || DateTimeOffset.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out date);

    /// <summary>A typed tag as a value of the field, numbers and dates read in the current culture; false when it is none.</summary>
    private static bool TryReadTag(BitDataGridFilterField field, string text, out object? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var type = TypeOf(field);
        object read = text;
        if (field.EffectiveDataType is BitDataGridColumnDataType.Number)
        {
            if (type == typeof(double) || type == typeof(float))
            {
                if (double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out var d) is false) return false;
                read = d;
            }
            else
            {
                if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out var m) is false) return false;
                if ((IsWholeNumber(type) || type == typeof(ulong)) && decimal.Truncate(m) != m) return false;
                read = m;
            }
        }
        else if (field.IsDate)
        {
            var dayOnly = field.EffectiveDataType is BitDataGridColumnDataType.Date;
            if (dayOnly is false && HoldsOffset(field))
            {
                if (TryReadDate(text, out DateTimeOffset instant) is false) return false;
                read = instant;
            }
            else
            {
                if (TryReadDate(text, out DateTime d) is false) return false;
                read = FromWall(field, dayOnly ? d.Date : d, null);
            }
        }

        if (type is null)
        {
            value = read;
            return true;
        }

        return BitDataGridFilterCondition.TryCoerce(read, type, out value) && value is not null;
    }

    /// <summary>The tags as a list of values: the very member a tag stands for where the condition holds it already, since its
    /// text may say less than all of it (the kind of a date), and what is typed otherwise.</summary>
    private List<object?>? ReadTags(_BitFilterBuilderCondition condition, _BitFilterBuilderEditor editor, BitDataGridFilterField field, ICollection<string>? tags)
    {
        if (tags is null) return null;

        var (members, texts) = TagsOf(editor, field, condition.Value);
        var left = members.Zip(texts).ToList();
        return [.. tags.Select(tag =>
        {
            var index = left.FindIndex(m => m.Second == tag);
            if (index < 0) return TryReadTag(field, tag, out var value) ? value : tag;

            var member = left[index].First;
            left.RemoveAt(index);
            return member;
        })];
    }
}
