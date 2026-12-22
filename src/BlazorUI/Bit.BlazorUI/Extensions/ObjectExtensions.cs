﻿using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;

namespace Bit.BlazorUI;

internal static class ObjectExtensions
{
    // These helpers sit on the render path of the item-based components (called one or more times per item
    // per render), so the property lookups are cached; the property set of a type is fixed for the lifetime
    // of the process, so the cache cannot go stale. Misses are cached too (as null): a custom item type
    // without one of the optional properties would otherwise pay the failed lookup on every call.
    private static readonly ConcurrentDictionary<(Type Type, string Name), ItemProperty?> _properties = new();

    // The implicit operator from a property's type to the type asked for, looked up once per pair of types - misses
    // included, which is nearly every pair - rather than on every read of a value of another type.
    private static readonly ConcurrentDictionary<(Type Target, Type Source), MethodInvoker?> _implicitOperators = new();

    // The item types are read by the name of a property, which the trimmer cannot follow. What keeps those properties is
    // the [DynamicallyAccessedMembers(PublicProperties)] on the TItem of every component that reads its items this way
    // (BitItemPropertyReadersContractTests pins that), so an app's item type keeps its public properties wherever it
    // is handed to one of them.
    [UnconditionalSuppressMessage("Trimming", "IL2080", Justification = "The public properties of the item types are kept by the DynamicallyAccessedMembers annotation on the TItem of every component that reads items by property name.")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "The public properties of the item types are kept by the DynamicallyAccessedMembers annotation on the TItem of every component that reads items by property name.")]
    private static ItemProperty? GetItemProperty(Type type, string propertyName) =>
        _properties.GetOrAdd((type, propertyName), static key => key.Type.GetProperty(key.Name) is { } info ? new ItemProperty(info) : null);

    // Whether the type of an item has a property of that name at all, to tell an item type that has nowhere to keep a
    // value apart from one whose property simply holds the default.
    internal static bool HasProperty(this object? obj, string propertyName)
    {
        return obj is not null && GetItemProperty(obj.GetType(), propertyName) is not null;
    }

    // The implicit operator is looked up on the type asked for, which the trimmer cannot see. The one the components
    // rely on - an icon given by its name - is called directly below, so it is kept; any other is an app's own type,
    // whose operator is kept when the app uses it, and a missing one falls back to Convert.ChangeType.
    internal static T? GetValueFromProperty<T>(this object? obj, string propertyName, T? defaultValue = default)
    {
        var value = obj is null ? null : GetItemProperty(obj.GetType(), propertyName)?.Get(obj);

        if (value is null)
        {
            return defaultValue;
        }

        var targetType = Target<T>.Type;

        if (targetType == typeof(object))
        {
            return (T)value;
        }

        if (targetType == typeof(string))
        {
            value = value.ToString();

            if (value is null) return defaultValue;
        }

        if (value is T tValue)
        {
            return tValue;
        }

        if (targetType == typeof(BitIconInfo) && value is string iconName)
        {
            return (BitIconInfo?)iconName is T icon ? icon : defaultValue;
        }

        if (ImplicitOperator(targetType, value.GetType()) is { } implicitOp)
        {
            var result = implicitOp.Invoke(null, value);
            return result is null ? defaultValue : (T)result;
        }

        return (T)Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
    }

    internal static void SetValueToProperty(this object? obj, string propertyName, object value)
    {
        if (obj is null) return;

        // A custom item type is free to expose a property the component only ever reads - a computed key,
        // an expanded flag driven from elsewhere - so a property that cannot be written to is left alone
        // rather than throwing from the middle of a render.
        GetItemProperty(obj.GetType(), propertyName)?.Set(obj, value);
    }

    /// <summary>
    /// A getter of the property of an item type typed as the component reads it - a call through a delegate rather than
    /// reflection - or <see langword="null"/> where one cannot be made: the property is missing, of another type than
    /// <typeparamref name="TProp"/> (read through <see cref="GetValueFromProperty"/>, which converts it), static, or on a
    /// type the delegate cannot be bound to (a struct, a subclass of <typeparamref name="TItem"/> declaring it).
    /// </summary>
    /// <remarks>
    /// The delegate is made from the property's own getter through <c>CreateDelegate</c>, whose type is known where it is
    /// called, so no code is made at run time and Native AOT is no different; a getter it cannot bind falls back to the
    /// reflection of <see cref="GetValueFromProperty"/> (F4 of docs/plans/Performance/01-foundation.md).
    /// </remarks>
    internal static Func<TItem, TProp?>? TypedGetter<TItem, TProp>(Type type, string propertyName) =>
        TypedGetters<TItem, TProp>.Made.GetOrAdd((type, propertyName), static key => MakeTypedGetter<TItem, TProp>(key.Type, key.Name));

    // The typed getters made, once per item type, property type, type of item read and name - misses included - so a
    // NameSelectors made anew on every render (one written inline in markup) finds its getters made rather than making
    // them again.
    private static class TypedGetters<TItem, TProp>
    {
        public static readonly ConcurrentDictionary<(Type Type, string Name), Func<TItem, TProp?>?> Made = new();
    }

    private static Func<TItem, TProp?>? MakeTypedGetter<TItem, TProp>(Type type, string propertyName)
    {
        if (GetItemProperty(type, propertyName) is not { } property) return null;

        var getter = property.Info.GetMethod;
        if (getter is null || getter.IsStatic || property.Info.PropertyType != typeof(TProp)) return null;

        try
        {
            return getter.CreateDelegate<Func<TItem, TProp?>>();
        }
        catch (Exception)
        {
            return null;
        }
    }

    // The implicit operator from a value's type to the target type, or null when there is none.
    [UnconditionalSuppressMessage("Trimming", "IL2080", Justification = "BitIconInfo's operator is called directly; another type's implicit operator is kept by the app's own use of it, and Convert.ChangeType is the fallback.")]
    private static MethodInvoker? ImplicitOperator(Type targetType, Type sourceType) =>
        _implicitOperators.GetOrAdd((targetType, sourceType), static key =>
            key.Target.GetMethod("op_Implicit", [key.Source]) is { } method ? Invoker(method) : null);

    private static MethodInvoker? Invoker(MethodInfo? method)
    {
        if (method is null) return null;

        try
        {
            return MethodInvoker.Create(method);
        }
        catch (Exception)
        {
            return null;
        }
    }

    // A property of an item type with the invokers of its getter and setter, made once: an invoker calls the accessor
    // without the checks and the argument array PropertyInfo.GetValue and SetValue go through on every call. Where one
    // cannot be made, the PropertyInfo is called as before.
    private sealed class ItemProperty(PropertyInfo info)
    {
        private readonly MethodInvoker? _getter = info.GetMethod is { IsStatic: false } getter ? Invoker(getter) : null;
        private readonly MethodInvoker? _setter = info.SetMethod is { IsStatic: false } setter ? Invoker(setter) : null;

        public PropertyInfo Info { get; } = info;

        public object? Get(object obj) => _getter is { } getter ? getter.Invoke(obj) : Info.GetValue(obj);

        public void Set(object obj, object value)
        {
            if (Info.CanWrite is false) return;

            if (_setter is { } setter) setter.Invoke(obj, value);
            else Info.SetValue(obj, value);
        }
    }

    // The type a value is converted to for T: its underlying type when T is nullable, worked out once per T.
    private static class Target<T>
    {
        public static readonly Type Type = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
    }
}
