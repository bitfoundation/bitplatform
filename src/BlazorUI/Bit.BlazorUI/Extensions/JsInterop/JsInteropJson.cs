using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Bit.BlazorUI;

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

    /// <summary>The value written by <paramref name="typeInfo"/>.</summary>
    internal static JsonElement ToJs<T>(this T value, JsonTypeInfo<T> typeInfo) => JsonSerializer.SerializeToElement(value, typeInfo);

    /// <summary>The value read by <paramref name="typeInfo"/>, or the default when there is none, as during prerender.</summary>
    internal static T? Read<T>(this JsonElement element, JsonTypeInfo<T> typeInfo)
        => element.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null ? default : element.Deserialize(typeInfo);

    /// <summary>The items of a JSON array read with <paramref name="read"/>, or null when it is not an array.</summary>
    internal static TItem[]? ReadArray<TItem>(this JsonElement array, Func<JsonElement, TItem> read)
        => array.ValueKind is JsonValueKind.Array ? [.. array.EnumerateArray().Select(read)] : null;

    /// <summary><see cref="IJSRuntimeExtensions.Invoke{TValue}(IJSRuntime, string, object?[])"/> for a value <paramref name="typeInfo"/> reads.</summary>
    internal static async ValueTask<T?> InvokeJson<T>(this IJSRuntime jsRuntime, string identifier, JsonTypeInfo<T> typeInfo, params object?[]? args)
        => (await jsRuntime.Invoke<JsonElement>(identifier, args)).Read(typeInfo);

    /// <summary><see cref="IJSRuntimeExtensions.Invoke{TValue}(IJSRuntime, string, object?[])"/> for an array of value types.</summary>
    internal static async ValueTask<TItem[]?> InvokeArray<TItem>(this IJSRuntime jsRuntime, string identifier, Func<JsonElement, TItem> read, params object?[]? args)
        => (await jsRuntime.Invoke<JsonElement>(identifier, args)).ReadArray(read);

    /// <summary>The same as <see cref="InvokeJson{T}(IJSRuntime, string, JsonTypeInfo{T}, object?[])"/>, for a synchronous function.</summary>
    internal static async ValueTask<T?> InvokeJsonSync<T>(this IJSRuntime jsRuntime, string identifier, JsonTypeInfo<T> typeInfo, params object?[]? args)
        => (await jsRuntime.InvokeSync<JsonElement>(identifier, args)).Read(typeInfo);

    /// <summary><see cref="IJSRuntimeFastExtensions.InvokeSync{TValue}(IJSRuntime, string, object?[])"/> for an array of value types.</summary>
    internal static async ValueTask<TItem[]?> InvokeArraySync<TItem>(this IJSRuntime jsRuntime, string identifier, Func<JsonElement, TItem> read, params object?[]? args)
        => (await jsRuntime.InvokeSync<JsonElement>(identifier, args)).ReadArray(read);
}
