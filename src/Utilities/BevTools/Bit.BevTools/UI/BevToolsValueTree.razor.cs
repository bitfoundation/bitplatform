using Microsoft.AspNetCore.Components;

namespace Bit.BevTools;

public partial class BevToolsValueTree
{
    [Parameter, EditorRequired] public object? Root { get; set; }

    [Parameter] public string Name { get; set; } = "value";

    [Parameter, EditorRequired] public BevToolsObjectInspector Inspector { get; set; } = default!;

    /// <summary>When set, the root node itself is hidden and only its children are shown.</summary>
    [Parameter] public bool ChildrenOnly { get; set; }

    [Parameter] public System.Reflection.MemberInfo? Member { get; set; }
}
