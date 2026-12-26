using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// Turns a value given in some other form - text typed into an editor, a number read from JSON - into a value of a
/// property's type. The grid's property accessors convert edits and filter operands through it, and the filter tree
/// converts the values it reads from JSON, where there is a type but no accessor.
/// </summary>
internal static class BitDataGridValueConversion
{
    /// <summary>
    /// Attempts to coerce an arbitrary value into <paramref name="propertyType"/>. Returns <c>false</c> when the value
    /// cannot be converted, letting callers reject invalid input rather than overwrite it.
    /// </summary>
    public static bool TryConvert(object? value, Type propertyType, out object? result)
    {
        // A cleared edit can arrive as an empty string (e.g. a select/text editor reset to "") rather
        // than null. Normalize it to null up front so the nullable-target handling below clears the
        // value - but only for non-string targets. For a string-typed property, "" is a legitimate
        // user edit (an intentionally emptied text cell) and must be preserved rather than nulled.
        if (value is string es && es.Length == 0 && propertyType != typeof(string))
            value = null;

        if (value is null)
        {
            // A cleared edit (null) must not silently become the type's default (e.g. 0 / MinValue for
            // a non-nullable value type), which would discard the user's intent. Only let null through
            // for nullable value types and reference types; reject it for non-nullable value targets.
            result = null;
            return propertyType.IsValueType is false || Nullable.GetUnderlyingType(propertyType) is not null;
        }

        if (propertyType.IsInstanceOfType(value))
        {
            result = value;
            return true;
        }

        var target = Nullable.GetUnderlyingType(propertyType) ?? propertyType;
        try
        {
            if (target.IsEnum)
                result = value is string s ? Enum.Parse(target, s, true) : Enum.ToObject(target, value);
            else if (target == typeof(Guid))
                result = value is Guid g ? g : Guid.Parse(value.ToString()!);
            else if (target == typeof(DateOnly))
                result = value is DateOnly d ? d : DateOnly.Parse(value.ToString()!, CultureInfo.InvariantCulture);
            else if (target == typeof(TimeOnly))
                result = value is TimeOnly t ? t : TimeOnly.Parse(value.ToString()!, CultureInfo.InvariantCulture);
            else if (target == typeof(DateTimeOffset))
                // DateTimeOffset is not IConvertible, so Convert.ChangeType below would throw for it;
                // handle it explicitly like the other date/time types above. Parse with the invariant
                // culture to match the ISO 8601 string the editors emit, so conversion is locale-stable.
                result = value is DateTimeOffset dto ? dto : DateTimeOffset.Parse(value.ToString()!, CultureInfo.InvariantCulture);
            else
                // Parse with the invariant culture so editor values are coerced consistently
                // regardless of the current thread culture (e.g. "1.5" must not be misread in a
                // comma-decimal locale where the editor still emits an invariant numeric string).
                result = Convert.ChangeType(value, target, CultureInfo.InvariantCulture);
            return true;
        }
        catch
        {
            result = null;
            return false;
        }
    }
}
