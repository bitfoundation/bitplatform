﻿namespace Bit.BlazorUI;

public class BitNameSelectorPair<TItem, TProp>(string name)
{
    // The getter of the property the Name names, typed, made for the type of item last read (see GetValue): a component
    // reads a dozen of these for every item of its own type on every render, each a reflective read by name before (F4
    // of docs/plans/Performance/01-foundation.md).
    private ItemGetter? _getter;



    /// <summary>
    /// Custom class property name.
    /// </summary>
    public string Name { get; set; } = name;

    /// <summary>
    /// Custom class property selector.
    /// </summary>
    public Func<TItem, TProp?>? Selector { get; set; }



    /// <summary>
    /// The value of the property the <see cref="Name"/> names on an item, or <paramref name="defaultValue"/> where it is
    /// null or there is no such property: what <c>item.GetValueFromProperty(Name, defaultValue)</c> reads, through a
    /// typed getter made once for the item's type where the property is of type <typeparamref name="TProp"/>, and through
    /// that reflective read, which converts the value, otherwise.
    /// </summary>
    internal TProp? GetValue(TItem item, TProp? defaultValue = default)
    {
        if (item is null) return defaultValue;

        var type = item.GetType();
        var name = Name;
        var getter = _getter;
        if (getter is null || getter.Type != type || ReferenceEquals(getter.Name, name) is false)
        {
            // Replaced whole, so a read on another thread sees one getter or the other, never half of each.
            _getter = getter = new ItemGetter(type, name, ObjectExtensions.TypedGetter<TItem, TProp>(type, name));
        }

        if (getter.Read is null) return item.GetValueFromProperty(name, defaultValue);

        var value = getter.Read(item);
        return value is null ? defaultValue : value;
    }

    // The type of item and the name a getter was made for, and the getter, or null to read by reflection.
    private sealed class ItemGetter(Type type, string name, Func<TItem, TProp?>? read)
    {
        public Type Type { get; } = type;

        public string Name { get; } = name;

        public Func<TItem, TProp?>? Read { get; } = read;
    }
}
