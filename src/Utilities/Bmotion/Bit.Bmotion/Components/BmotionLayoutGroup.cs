using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Bit.Bmotion;

/// <summary>
/// Namespaces the <c>LayoutId</c>s of descendant Bmotion components so the same id can be
/// reused by independent groups (motion.dev's <c>LayoutGroup</c>):
/// <code>
/// &lt;BmotionLayoutGroup Name="tabs-left"&gt;
///     ... &lt;Bmotion LayoutId="underline"&gt;&lt;span class="underline" /&gt;&lt;/Bmotion&gt; ...
/// &lt;/BmotionLayoutGroup&gt;
/// </code>
/// </summary>
public sealed partial class BmotionLayoutGroup : ComponentBase
{
    /// <summary>
    /// The namespace prefix for descendant LayoutIds. Without it (null or empty) the group namespaces nothing and
    /// only renders its content.
    /// </summary>
    [Parameter] public string? Name { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private BmotionLayoutGroupContext? _ctx;

    protected override void OnParametersSet()
    {
        if (_ctx?.Name != Name)
            _ctx = new BmotionLayoutGroupContext { Name = Name };
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<CascadingValue<BmotionLayoutGroupContext>>(0);
        builder.AddComponentParameter(1, "Value", _ctx);
        builder.AddComponentParameter(2, "IsFixed", false);
        builder.AddComponentParameter(3, "ChildContent", ChildContent);
        builder.CloseComponent();
    }
}
