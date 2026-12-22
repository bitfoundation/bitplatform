using Microsoft.AspNetCore.Components;

namespace Bit.BevTools;

public partial class BevToolsValueTree
{
    [Parameter] public object? Root { get; set; }

    [Parameter] public string Name { get; set; } = "value";

    /// <summary>Reads the values the tree shows; without one nothing is rendered.</summary>
    [Parameter] public BevToolsObjectInspector? Inspector { get; set; }

    /// <summary>When set, the root node itself is hidden and only its children are shown.</summary>
    [Parameter] public bool ChildrenOnly { get; set; }

    [Parameter] public System.Reflection.MemberInfo? Member { get; set; }
}
