using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Bit.Bsync.Tests.SizeBudget;

/// <summary><c>Tests/SizeProbes/size-budget.json</c>: the recorded sizes and the budgets the gate holds them to.</summary>
public sealed partial class SizeBudgetFile
{
    public const string DefaultComment =
        "Port plan O13: the size budget Tests/Bit.Bsync.Tests.SizeBudget holds the Tests/SizeProbes apps to. Each budget is " +
        "the measured bytes plus the headroom, rounded up to a KiB. Rewritten by BSYNC_SIZE_BUDGET_WRITE=true; update the " +
        "table in src/Utilities/Bsync/README.md#trimming-and-aot with it.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        NewLine = "\n",
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    [JsonPropertyName("$comment")]
    public string? Comment { get; set; }

    /// <summary>The share a budget allows above the size it was recorded at (0.10 is 10%).</summary>
    public double Headroom { get; set; } = 0.10;

    /// <summary>By variant (<c>trimmed</c>, <c>aot</c>).</summary>
    public Dictionary<string, SizeBudgetVariant> Variants { get; set; } = [];

    public static SizeBudgetFile Load(string path) =>
        File.Exists(path) ? JsonSerializer.Deserialize<SizeBudgetFile>(File.ReadAllText(path), Json) ?? new() : new();

    /// <summary>Writes the file with every object that holds only numbers and strings on one line.</summary>
    public void Save(string path) =>
        File.WriteAllText(path, LeafObject().Replace(JsonSerializer.Serialize(this, Json), m => LineBreak().Replace(m.Value, " ")) + "\n");

    /// <summary>A budget <see cref="Headroom"/> above <paramref name="measured"/>, rounded up to the next KiB.</summary>
    public long BudgetFor(long measured) => (long)Math.Ceiling(Math.Max(0, measured) * (1 + Headroom) / 1024) * 1024;

    [GeneratedRegex(@"\{[^{}\[\]]*\}")]
    private static partial Regex LeafObject();

    [GeneratedRegex(@"\s*\n\s*")]
    private static partial Regex LineBreak();
}

/// <summary>One variant's recorded sizes and budgets.</summary>
public sealed class SizeBudgetVariant
{
    /// <summary>When and with which SDK the numbers were recorded.</summary>
    public string? Recorded { get; set; }

    public string? Sdk { get; set; }

    /// <summary>Every probe's absolute sizes when recorded, by probe and group: for reference, not gated.</summary>
    public Dictionary<string, Dictionary<string, SizeGroup>> Probes { get; set; } = [];

    /// <summary>The gated sizes.</summary>
    public List<SizeBudgetCheck> Budgets { get; set; } = [];
}

/// <summary>
/// One gated size: <see cref="Probe"/>'s bytes in <see cref="Group"/> and <see cref="Encoding"/>, less
/// <see cref="Minus"/>'s when it is set (the bytes Bsync adds), must not exceed <see cref="Budget"/>.
/// <see cref="Measured"/> is what it was when the budget was recorded.
/// </summary>
public sealed record SizeBudgetCheck(string Probe, string? Minus, string Group, string Encoding, long Measured, long Budget)
{
    [JsonIgnore]
    public string Name => Minus is null ? $"{Probe} (absolute)" : $"{Probe} - {Minus}";

    public long Measure(IReadOnlyDictionary<string, SizeMeasurement> measurements)
    {
        var size = measurements[Probe].Totals[Group];
        if (Minus is not null)
        {
            size -= measurements[Minus].Totals[Group];
        }

        return size.Get(Encoding);
    }
}
