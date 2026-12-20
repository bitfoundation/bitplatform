using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Bit.Butil;

/// <summary>
/// JS interop serializes with reflection, which in a Native AOT app has no converter for an enum, a struct or an array of
/// value types, nor for a class with one of them in it. Such a value crosses as its boxed items, or as a
/// <see cref="JsonElement"/> that a <see cref="JsonTypeInfo{T}"/> generated at compile time writes or reads.
/// </summary>
internal static class JsInteropJson
{
    /// <summary>
    /// The items boxed in a list, which, unlike an object[], is never taken for the params array of the call it is the
    /// only argument of.
    /// </summary>
    internal static List<object> ToJsList<T>(this IEnumerable<T> items) where T : struct => items.Cast<object>().ToList();

    /// <summary>The value written by <paramref name="typeInfo"/>, or null for no value.</summary>
    internal static JsonElement? ToJs<T>(this T? value, JsonTypeInfo<T> typeInfo) where T : class
        => value is null ? null : JsonSerializer.SerializeToElement(value, typeInfo);

    /// <summary>The value read by <paramref name="typeInfo"/>, or the default when there is none, as during prerender.</summary>
    internal static T? Read<T>(this JsonElement element, JsonTypeInfo<T> typeInfo)
        => element.ValueKind is JsonValueKind.Undefined ? default : element.Deserialize(typeInfo);
}
