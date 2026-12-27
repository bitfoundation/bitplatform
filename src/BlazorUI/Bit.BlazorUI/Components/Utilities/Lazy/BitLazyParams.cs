using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// The parameters for <see cref="BitLazy"/> component.
/// </summary>
/// <remarks>
/// It carries how the lazy sections of an app are put off - how early they render, whether a prerender writes them out
/// and what stands in for them meanwhile. What each one renders stays on each of them.
/// </remarks>
public partial class BitLazyParams : BitComponentBaseParams, IBitComponentParams
{
    /// <summary>
    /// Represents the parameter name used to identify the <see cref="BitLazy"/> cascading parameters within <see cref="BitParams"/>.
    /// </summary>
    /// <remarks>
    /// This constant is typically used when referencing or accessing the BitLazy value in
    /// parameterized APIs or configuration settings. Using this constant helps ensure consistency and reduces the risk
    /// of typographical errors.
    /// </remarks>
    public const string ParamName = $"{nameof(BitParams)}.{nameof(BitLazy)}";



    // What BitParams reads of a params object by reflection is kept by its constructor rather than by the component
    // reading it, so the trimmer keeps it only for the params types an app creates.
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor, typeof(BitLazyParams))]
    public BitLazyParams() { }



    public string Name => ParamName;



    /// <summary>
    /// Custom CSS classes for the different parts of the lazy.
    /// </summary>
    public BitLazyClassStyles? Classes { get; set; }

    /// <summary>
    /// The content shown in place of the content until it is rendered.
    /// </summary>
    public RenderFragment? PlaceholderTemplate { get; set; }

    /// <summary>
    /// Renders the content during prerendering too, so it is in the HTML the server sends.
    /// </summary>
    public bool? Prerender { get; set; }

    /// <summary>
    /// How far outside the viewport the content is rendered, as a CSS margin.
    /// </summary>
    public string? RootMargin { get; set; }

    /// <summary>
    /// Custom CSS styles for the different parts of the lazy.
    /// </summary>
    public BitLazyClassStyles? Styles { get; set; }



    /// <summary>
    /// Updates the properties of the specified <see cref="BitLazy"/> instance with any values that have been set on
    /// this object, if those properties have not already been set on the <see cref="BitLazy"/>.
    /// </summary>
    /// <remarks>
    /// Only properties that have a value set and have not already been set on the <paramref name="bitLazy"/> will be updated.
    /// This method does not overwrite existing values on <paramref name="bitLazy"/>.
    /// </remarks>
    /// <param name="bitLazy">
    /// The <see cref="BitLazy"/> instance whose properties will be updated. Cannot be null.
    /// </param>
    public void UpdateParameters(BitLazy bitLazy)
    {
        if (bitLazy is null) return;

        UpdateBaseParameters(bitLazy);

        if (Classes is not null)
        {
            bitLazy.TakeFromCascade(nameof(Classes), Classes, static l => l.Classes, static (l, v) => l.Classes = v);
        }

        if (PlaceholderTemplate is not null)
        {
            bitLazy.TakeFromCascade(nameof(PlaceholderTemplate), PlaceholderTemplate, static l => l.PlaceholderTemplate, static (l, v) => l.PlaceholderTemplate = v);
        }

        if (Prerender.HasValue)
        {
            bitLazy.TakeFromCascade(nameof(Prerender), Prerender.Value, static l => l.Prerender, static (l, v) => l.Prerender = v);
        }

        if (RootMargin.HasValue())
        {
            bitLazy.TakeFromCascade(nameof(RootMargin), RootMargin, static l => l.RootMargin, static (l, v) => l.RootMargin = v);
        }

        if (Styles is not null)
        {
            bitLazy.TakeFromCascade(nameof(Styles), Styles, static l => l.Styles, static (l, v) => l.Styles = v);
        }
    }
}
