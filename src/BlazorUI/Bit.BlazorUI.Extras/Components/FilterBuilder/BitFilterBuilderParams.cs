using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// The parameters for <see cref="BitFilterBuilder"/> component.
/// </summary>
/// <remarks>
/// What belongs here is what the filter builders of an application agree on: the value editors of its own, how deep groups
/// nest, whether they can be negated, whether the filter is written out under them, their strings and their look. The
/// filter, the fields it is made of and the presets over those fields stay on the builder. The builder of a BitDataGrid is
/// one of them too: what the grid says of it itself wins over what is here.
/// </remarks>
public partial class BitFilterBuilderParams : BitComponentBaseParams, IBitComponentParams
{
    /// <summary>
    /// Represents the parameter name used to identify the <see cref="BitFilterBuilder"/> cascading parameters within <see cref="BitParams"/>.
    /// </summary>
    /// <remarks>
    /// This constant is typically used when referencing or accessing the BitFilterBuilder value in
    /// parameterized APIs or configuration settings. Using this constant helps ensure consistency and reduces the risk
    /// of typographical errors.
    /// </remarks>
    public const string ParamName = $"{nameof(BitParams)}.{nameof(BitFilterBuilder)}";



    // What BitParams reads of a params object by reflection is kept by its constructor rather than by the component
    // reading it, so the trimmer keeps it only for the params types an app creates.
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor, typeof(BitFilterBuilderParams))]
    public BitFilterBuilderParams() { }



    public string Name => ParamName;



    /// <summary>
    /// Custom CSS classes for different parts of the filter builder.
    /// </summary>
    public BitFilterBuilderClassStyles? Classes { get; set; }

    /// <summary>
    /// What a builder with no conditions shows, in place of <see cref="EmptyText"/>.
    /// </summary>
    public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>
    /// What a builder with no conditions says.
    /// </summary>
    public string? EmptyText { get; set; }

    /// <summary>
    /// How deep groups can nest, the outermost one being the first: 3 by default, and 1 for a list of conditions with
    /// no groups in it.
    /// </summary>
    public int? MaxDepth { get; set; }

    /// <summary>
    /// Whether the filter can be read and not changed: its controls are read-only, and there are no buttons to add or
    /// remove anything, nor <c>Presets</c>.
    /// </summary>
    public bool? ReadOnly { get; set; }

    /// <summary>
    /// Whether every group can be negated: its picker offers <i>None</i> and <i>Not all</i> besides <i>All</i> and
    /// <i>Any</i>.
    /// </summary>
    public bool? ShowNegate { get; set; }

    /// <summary>
    /// Whether the filter is written out as a sentence under the builder, as <see cref="BitDataGridFilter.Describe"/>
    /// writes it: the conditions still missing something are left out, and there is no sentence when none is left.
    /// </summary>
    public bool? ShowSummary { get; set; }

    /// <summary>
    /// The words of the builder, to translate or reword them.
    /// </summary>
    public BitFilterBuilderStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the filter builder.
    /// </summary>
    public BitFilterBuilderClassStyles? Styles { get; set; }

    /// <summary>
    /// The app's own value editors by key, beside the built-in ones and in place of those they share a key with: a
    /// field uses the one its <see cref="BitDataGridFilterField.Editor"/> names.
    /// </summary>
    public IReadOnlyDictionary<string, RenderFragment<BitFilterBuilderValueContext>>? ValueEditors { get; set; }



    /// <summary>
    /// Updates the properties of the specified <see cref="BitFilterBuilder"/> instance with any values that have been set on
    /// this object, if those properties have not already been set on the <see cref="BitFilterBuilder"/> itself.
    /// </summary>
    /// <remarks>
    /// Only properties that have a value set and have not already been set on the <paramref name="bitFilterBuilder"/> will be updated.
    /// This method does not overwrite existing values on <paramref name="bitFilterBuilder"/>.
    /// </remarks>
    /// <param name="bitFilterBuilder">
    /// The <see cref="BitFilterBuilder"/> instance whose properties will be updated. Cannot be null.
    /// </param>
    public void UpdateParameters(BitFilterBuilder bitFilterBuilder)
    {
        if (bitFilterBuilder is null) return;

        UpdateBaseParameters(bitFilterBuilder);

        if (Classes is not null)
        {
            bitFilterBuilder.TakeFromCascade(nameof(Classes), Classes, static f => f.Classes, static (f, v) => f.Classes = v);
        }

        if (EmptyTemplate is not null)
        {
            bitFilterBuilder.TakeFromCascade(nameof(EmptyTemplate), EmptyTemplate, static f => f.EmptyTemplate, static (f, v) => f.EmptyTemplate = v);
        }

        if (EmptyText.HasValue())
        {
            bitFilterBuilder.TakeFromCascade(nameof(EmptyText), EmptyText, static f => f.EmptyText, static (f, v) => f.EmptyText = v);
        }

        if (MaxDepth.HasValue)
        {
            bitFilterBuilder.TakeFromCascade(nameof(MaxDepth), MaxDepth.Value, static f => f.MaxDepth, static (f, v) => f.MaxDepth = v);
        }

        if (ReadOnly.HasValue)
        {
            bitFilterBuilder.TakeFromCascade(nameof(ReadOnly), ReadOnly.Value, static f => f.ReadOnly, static (f, v) => f.ReadOnly = v);
        }

        if (ShowNegate.HasValue)
        {
            bitFilterBuilder.TakeFromCascade(nameof(ShowNegate), ShowNegate.Value, static f => f.ShowNegate, static (f, v) => f.ShowNegate = v);
        }

        if (ShowSummary.HasValue)
        {
            bitFilterBuilder.TakeFromCascade(nameof(ShowSummary), ShowSummary.Value, static f => f.ShowSummary, static (f, v) => f.ShowSummary = v);
        }

        if (Strings is not null)
        {
            bitFilterBuilder.TakeFromCascade(nameof(Strings), Strings, static f => f.Strings, static (f, v) => f.Strings = v);
        }

        if (Styles is not null)
        {
            bitFilterBuilder.TakeFromCascade(nameof(Styles), Styles, static f => f.Styles, static (f, v) => f.Styles = v);
        }

        if (ValueEditors is not null)
        {
            bitFilterBuilder.TakeFromCascade(nameof(ValueEditors), ValueEditors, static f => f.ValueEditors, static (f, v) => f.ValueEditors = v);
        }
    }
}
