using System.Runtime.CompilerServices;

namespace Bit.BlazorUI;

/// <summary>
/// The widest label of a category list, remembered per list for as long as the list holds the same labels. A chart
/// builds new scales on every render, and a pan or a zoom renders on every frame, so measuring tens of thousands of
/// categories again each time would be paid per frame. Checking that the list still holds the very same strings - a
/// reference comparison each - is far cheaper than measuring them, and catches a list changed in place.
/// </summary>
internal static class BitChartCategoryWidths
{
    private static readonly ConditionalWeakTable<List<string>, Entry> Cache = new();

    public static double Widest(List<string> labels, double fontSize, string weight)
    {
        if (Cache.TryGetValue(labels, out var entry) && entry.Matches(labels, fontSize, weight)) return entry.Widest;

        var snapshot = new string[labels.Count];
        double widest = 0;
        for (int i = 0; i < snapshot.Length; i++)
        {
            snapshot[i] = labels[i];
            widest = Math.Max(widest, BitChartTextMeasure.Width(labels[i], fontSize, weight));
        }
        Cache.AddOrUpdate(labels, new Entry(snapshot, fontSize, weight, widest));
        return widest;
    }

    // Keyed by the callback, since the labels are what it writes. Lets go of the callback with the options holding it.
    private static readonly ConditionalWeakTable<Func<double, int, string>, Entry> CallbackCache = new();

    /// <summary>
    /// The widest label a tick callback writes for the whole category list. Its index argument is the position among the
    /// <paramref name="drawn"/> labels, so none past those is ever handed to it: a callback may look its text up by it.
    /// </summary>
    public static double Widest(List<string> labels, Func<double, int, string> callback, int drawn, double fontSize, string weight)
    {
        if (CallbackCache.TryGetValue(callback, out var entry) && entry.Matches(labels, fontSize, weight)) return entry.Widest;

        double widest = 0;
        for (int i = 0; i < labels.Count; i++)
        {
            widest = Math.Max(widest, BitChartTextMeasure.Width(callback(i, i % Math.Max(1, drawn)), fontSize, weight));
        }
        CallbackCache.AddOrUpdate(callback, new Entry([.. labels], fontSize, weight, widest));
        return widest;
    }

    private sealed class Entry(string[] labels, double fontSize, string weight, double widest)
    {
        public double Widest { get; } = widest;

        public bool Matches(List<string> current, double size, string currentWeight)
        {
            if (size != fontSize || currentWeight != weight || current.Count != labels.Length) return false;
            for (int i = 0; i < labels.Length; i++)
                if (!ReferenceEquals(current[i], labels[i])) return false;
            return true;
        }
    }
}
