namespace Bit.BlazorUI;

/// <summary>
/// The widest label the tick callback of a chart's category axis writes, remembered while the chart is drawn again for a
/// pan, a zoom or a resize, which happens on every frame. What a callback writes can change with nothing here telling -
/// it may read anything - so the chart clears it whenever it is handed new inputs or refreshed.
/// </summary>
internal sealed class BitChartCallbackWidths
{
    // Bounds what measuring a long list at every position would cost: past it, only the first positions are measured.
    private const int MaxCalls = 20_000;

    private Func<double, int, string>? _callback;
    private int _positions;
    private BitChartCategoryWidths.Entry? _entry;

    public void Clear() => _entry = null;

    /// <summary>
    /// The widest label over the views a zoom or a pan can bring up, which draw at most <paramref name="positions"/> labels:
    /// a category is the first of them in some view, the second in another, and so on, but never further on than the
    /// categories before it reach.
    /// </summary>
    public double Widest(List<string> labels, Func<double, int, string> callback, int positions, double fontSize, string weight)
    {
        if (ReferenceEquals(callback, _callback) && positions == _positions
            && _entry is { } entry && entry.Matches(labels, fontSize, weight)) return entry.Widest;

        double widest = 0;
        int measured = Math.Min(positions, Math.Max(2, MaxCalls / Math.Max(1, labels.Count)));
        try
        {
            for (int position = 0; position < measured; position++)
                for (int i = position; i < labels.Count; i++)
                    widest = Math.Max(widest, BitChartTextMeasure.Width(callback(i, position), fontSize, weight));
        }
        catch (Exception)
        {
            // None of these labels is drawn yet, and the callback may have no text for one that never is, such as a
            // position past the texts it looks up: what was measured until then stands. The labels drawn are measured
            // on their own, and an exception writing one of those is let through.
        }

        (_callback, _positions) = (callback, positions);
        _entry = new([.. labels], fontSize, weight, widest);
        return widest;
    }
}
