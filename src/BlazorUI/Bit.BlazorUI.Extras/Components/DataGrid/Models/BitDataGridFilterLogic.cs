namespace Bit.BlazorUI;

/// <summary>How a <see cref="BitDataGridFilterGroup"/> combines the parts it holds.</summary>
public enum BitDataGridFilterLogic
{
    /// <summary>A row matches when it matches every part of the group.</summary>
    And = 0,

    /// <summary>A row matches when it matches any part of the group.</summary>
    Or = 1,
}
