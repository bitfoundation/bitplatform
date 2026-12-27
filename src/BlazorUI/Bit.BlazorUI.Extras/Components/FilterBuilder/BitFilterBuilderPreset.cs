namespace Bit.BlazorUI;

/// <summary>A ready-made filter a <see cref="BitFilterBuilder"/> offers (<see cref="BitFilterBuilder.Presets"/>).</summary>
public sealed class BitFilterBuilderPreset
{
    /// <summary>The filter the builder shows a copy of once the preset is picked; null for one with no conditions, which
    /// matches everything.</summary>
    public BitDataGridFilterGroup? Filter { get; set; }

    /// <summary>What the preset is listed by. One without a name is not listed.</summary>
    public string? Name { get; set; }
}
