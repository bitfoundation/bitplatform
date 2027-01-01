
namespace Bit.BlazorUI;

/// <summary>Tooltip payload attached to an interactive data element.</summary>
public sealed class BitChartTooltipInfo
{
    // Made when asked for: only the tooltip on screen has any, and every element of the chart has one of these.
    private List<string>? _beforeBody;
    private List<string>? _afterBody;
    private List<string>? _footer;

    public string? Title { get; set; }
    public List<BitChartTooltipItem> Items { get; set; } = new();
    /// <summary>Lines rendered before the body (from the BeforeBody callback).</summary>
    public List<string> BeforeBody { get => _beforeBody ??= []; set => _beforeBody = value; }
    /// <summary>Lines rendered after the body (from the AfterBody callback).</summary>
    public List<string> AfterBody { get => _afterBody ??= []; set => _afterBody = value; }
    /// <summary>Footer lines (from the Footer callback).</summary>
    public List<string> Footer { get => _footer ??= []; set => _footer = value; }
    /// <summary>Anchor position (in chart pixel coordinates) the tooltip points at.</summary>
    public double AnchorX { get; set; }
    public double AnchorY { get; set; }
}
