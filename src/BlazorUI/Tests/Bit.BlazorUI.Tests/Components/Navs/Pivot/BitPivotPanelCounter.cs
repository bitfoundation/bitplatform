using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Bit.BlazorUI.Tests.Components.Navs.Pivot;

/// <summary>A count a click raises, kept by the instance: the state a panel's content holds for its tab.</summary>
public class BitPivotPanelCounter : ComponentBase
{
    private int _count;

    [Parameter] public string Name { get; set; } = "";

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "button");
        builder.AddAttribute(1, "class", "counter");
        builder.AddAttribute(2, "onclick", EventCallback.Factory.Create(this, () => _count++));
        builder.AddContent(3, $"{Name}:{_count}");
        builder.CloseElement();
    }
}
