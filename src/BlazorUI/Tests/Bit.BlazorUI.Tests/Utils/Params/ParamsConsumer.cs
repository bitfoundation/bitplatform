using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Bit.BlazorUI.Tests.Utils.Params;

/// <summary>
/// A component of an app's own that does not derive from BitComponentBase, which takes its params objects from the
/// scope of the nearest BitParams.
/// </summary>
public sealed class ParamsConsumer : ComponentBase
{
    [CascadingParameter] public BitParamsScope? ParamsScope { get; set; }

    public FakeParamsA? A => ParamsScope?.Get<FakeParamsA>("A");

    public FakeParamsB? B => ParamsScope?.Get<FakeParamsB>("B");

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.AddContent(0, $"{A?.Value}-{B?.Text}");
    }
}
