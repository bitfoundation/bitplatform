namespace Bit.BlazorUI;

/// <summary>One value of a field whose values come from a closed list (<see cref="BitDataGridFilterField.Options"/>).</summary>
public sealed class BitDataGridFilterOption
{
    /// <summary>The text the value is shown by; the value's own text when null.</summary>
    public string? Text { get; set; }

    /// <summary>The value, of the field's type.</summary>
    public object? Value { get; set; }
}
