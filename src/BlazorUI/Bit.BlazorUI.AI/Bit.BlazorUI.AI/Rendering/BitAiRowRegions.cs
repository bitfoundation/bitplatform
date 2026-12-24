namespace Bit.BlazorUI;

/// <summary>
/// The rows of a table that may be streaming in, drawn in regions of <see cref="Size"/> rows each, so a frame draws the
/// regions holding a row it changed or added and no other.
/// </summary>
/// <remarks>
/// A region is a component (<see cref="BitAiKeyedRegion"/>), which costs some ten times the memory of a row of text cells.
/// One per row made a table that never changes - as most are - several times as expensive to create as its rows, while
/// drawing the few rows beside a changed one again costs next to nothing: their cells are the same text.
/// <br />
/// Until a row changes after it was drawn there is nothing to tell apart, so one region draws all of them, however many:
/// most tables stay that way. The first change splits them when there are more than a region draws, which draws them all
/// anew, once.
/// </remarks>
/// <param name="drawRow">Draws the row at an index.</param>
internal sealed class BitAiRowRegions(Action<RenderTreeBuilder, int> drawRow)
{
    /// <summary>How many rows a region draws once the rows are split.</summary>
    internal const int Size = 32;

    private readonly List<Region> _regions = [];
    private bool _split;

    /// <summary>Notes that the row at <paramref name="index"/> is not the one drawn there last.</summary>
    public void Changed(int index)
    {
        if (_regions.Count == 0) return;

        if (_split is false)
        {
            _split = true;

            // A region of more rows is not cut but replaced: it would keep the buffers all of them were drawn into.
            if (_regions[0].Count > Size) _regions.Clear();
        }

        if (index / Size < _regions.Count) _regions[index / Size].Version++;
    }

    /// <summary>Draws the first <paramref name="count"/> rows.</summary>
    /// <param name="builder">The builder to draw into.</param>
    /// <param name="count">How many rows are drawn.</param>
    /// <param name="epoch">Moves whenever every row is to be drawn again.</param>
    public void Render(RenderTreeBuilder builder, int count, int epoch)
    {
        var size = _split ? Size : count;

        for (var start = 0; start < count; start += size)
        {
            var index = start / size;
            if (index == _regions.Count) _regions.Add(new Region(drawRow, start));

            var region = _regions[index];
            region.Take(Math.Min(size, count - start));

            builder.OpenComponent<BitAiKeyedRegion>(0);
            builder.SetKey(region);
            builder.AddComponentParameter(1, nameof(BitAiKeyedRegion.ChildContent), region.Content);
            builder.AddComponentParameter(2, nameof(BitAiKeyedRegion.Epoch), epoch);
            builder.AddComponentParameter(3, nameof(BitAiKeyedRegion.Item), region);
            builder.AddComponentParameter(4, nameof(BitAiKeyedRegion.Version), region.Version);
            builder.CloseComponent();
        }
    }



    private sealed class Region
    {
        private readonly Action<RenderTreeBuilder, int> _drawRow;
        private readonly int _start;

        public Region(Action<RenderTreeBuilder, int> drawRow, int start)
        {
            _drawRow = drawRow;
            _start = start;
            Content = Draw;
        }

        public RenderFragment Content { get; }

        public int Count { get; private set; }

        public int Version { get; set; }

        public void Take(int count)
        {
            if (count == Count) return;

            Count = count;
            Version++;
        }

        private void Draw(RenderTreeBuilder builder)
        {
            for (var i = _start; i < _start + Count; i++) _drawRow(builder, i);
        }
    }
}
