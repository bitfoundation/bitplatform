using System.Collections;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>Assertions MSTest has no direct equivalent for.</summary>
public static class AssertEx
{
    /// <summary>Runs <paramref name="assert"/> on every item, reporting the index of the first failure.</summary>
    public static void All<T>(IEnumerable<T> items, Action<T> assert)
    {
        var index = 0;
        foreach (var item in items)
        {
            try
            {
                assert(item);
            }
            catch (AssertFailedException failure)
            {
                throw new AssertFailedException($"Item {index} failed: {failure.Message}", failure);
            }

            index++;
        }
    }

    /// <summary>Asserts that two dictionaries hold the same keys with equal values, in any order (as xunit did).</summary>
    public static void DictionaryEqual<TKey, TValue>(IEnumerable<KeyValuePair<TKey, TValue>> expected, IEnumerable<KeyValuePair<TKey, TValue>>? actual)
        where TKey : notnull
    {
        if (actual is null)
        {
            throw new AssertFailedException("Assert.DictionaryEqual failed. The actual dictionary is null.");
        }

        if (!AreDictionariesEqual(expected, actual, out var difference))
        {
            throw new AssertFailedException($"Assert.DictionaryEqual failed. {difference}");
        }
    }

    /// <summary>Asserts that two dictionaries differ in a key or a value.</summary>
    public static void DictionaryNotEqual<TKey, TValue>(IEnumerable<KeyValuePair<TKey, TValue>> expected, IEnumerable<KeyValuePair<TKey, TValue>> actual)
        where TKey : notnull
    {
        if (AreDictionariesEqual(expected, actual, out _))
        {
            throw new AssertFailedException("Assert.DictionaryNotEqual failed. The dictionaries are equal.");
        }
    }

    private static bool AreDictionariesEqual<TKey, TValue>(IEnumerable<KeyValuePair<TKey, TValue>> expected, IEnumerable<KeyValuePair<TKey, TValue>> actual, out string difference)
        where TKey : notnull
    {
        var left = expected.ToDictionary(pair => pair.Key, pair => pair.Value);
        var right = actual.ToDictionary(pair => pair.Key, pair => pair.Value);
        foreach (var (key, value) in left)
        {
            if (!right.TryGetValue(key, out var other))
            {
                difference = $"Key '{key}' is missing from the actual dictionary.";
                return false;
            }

            if (!EqualityComparer<TValue>.Default.Equals(value, other))
            {
                difference = $"Key '{key}': expected <{value}>, actual <{other}>.";
                return false;
            }
        }

        foreach (var key in right.Keys.Where(key => !left.ContainsKey(key)))
        {
            difference = $"Unexpected key '{key}' in the actual dictionary.";
            return false;
        }

        difference = string.Empty;
        return true;
    }
}

/// <summary>Rows for <see cref="DynamicDataAttribute"/>, written with a collection initializer.</summary>
public sealed class TestRows<T1> : IEnumerable<object?[]>
{
    private readonly List<object?[]> _rows = [];

    public void Add(T1 first) => _rows.Add([first]);

    public IEnumerator<object?[]> GetEnumerator() => _rows.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>Rows for <see cref="DynamicDataAttribute"/>, written with a collection initializer.</summary>
public sealed class TestRows<T1, T2> : IEnumerable<object?[]>
{
    private readonly List<object?[]> _rows = [];

    public void Add(T1 first, T2 second) => _rows.Add([first, second]);

    public IEnumerator<object?[]> GetEnumerator() => _rows.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>Rows for <see cref="DynamicDataAttribute"/>, written with a collection initializer.</summary>
public sealed class TestRows<T1, T2, T3> : IEnumerable<object?[]>
{
    private readonly List<object?[]> _rows = [];

    public void Add(T1 first, T2 second, T3 third) => _rows.Add([first, second, third]);

    public IEnumerator<object?[]> GetEnumerator() => _rows.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
